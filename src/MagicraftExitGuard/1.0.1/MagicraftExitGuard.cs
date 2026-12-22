using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using BepInEx;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;

namespace MagicraftExit
{
    [BepInPlugin("local.magicraft.exitguard", "Magicraft Exit Guard", "1.0.1")]
    [BepInProcess("Magicraft.exe")]
    public sealed class ExitGuard : BaseUnityPlugin
    {
        internal const string GameModule = "83f71cdf-73d7-49a6-b9a2-70719bd26472";

        private void Awake()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer || IntPtr.Size != 8 ||
                typeof(GameMgr).Module.ModuleVersionId != new Guid(GameModule))
            {
                Logger.LogWarning("Unrecognized build, exit workarounds inactive.");
                return;
            }
            try
            {
                if (WindowCleanup.MatchPlayer())
                {
                    Application.quitting += WindowCleanup.OnQuit;
                    Logger.LogInfo("Unity 6000.4.8f1 window cleanup ready.");
                }
                else Logger.LogWarning("Different UnityPlayer, window workaround inactive.");
            }
            catch (Exception e) { Logger.LogWarning("Window check failed. " + e.Message); }
            try
            {
                WorldCleanup.Install();
                Logger.LogInfo("Final ECS world cleanup ready.");
            }
            catch (Exception e) { Logger.LogWarning("ECS workaround inactive. " + e); }
        }
    }

    internal static class WorldCleanup
    {
        static bool quitting;
        [ThreadStatic] static bool shuttingDown;
        [ThreadStatic] static int deferred;
        [ThreadStatic] static int disposing;

        internal static void Install()
        {
            var ecs = typeof(World).Assembly;
            if (ecs.ManifestModule.ModuleVersionId != new Guid("cc3e81bd-bf44-4093-b682-37aaec9edfdd"))
                throw new NotSupportedException("Unity.Entities build mismatch");
            var free = AccessTools.DeclaredMethod(ecs.GetType("Unity.Entities.WorldUnmanagedImpl",true),
                "FreeSlotWithoutOnDestroy", new[] {typeof(ushort), typeof(SystemState).MakePointerType()});
            var shutdown = AccessTools.DeclaredMethod(ecs.GetType("Unity.Entities.DefaultWorldInitialization",true),
                "DomainUnloadOrPlayModeChangeShutdown", Type.EmptyTypes);
            var dispose = AccessTools.DeclaredMethod(typeof(World), nameof(World.Dispose), Type.EmptyTypes);
            if (free == null || shutdown == null || dispose == null) throw new MissingMethodException();
            var harmony = new Harmony("local.magicraft.exitguard.world");
            try
            {
                harmony.Patch(free, transpiler: Hook(nameof(DeferSystemEntities)));
                harmony.Patch(dispose, prefix: Hook(nameof(EnterDispose)), finalizer: Hook(nameof(LeaveDispose)));
                harmony.Patch(shutdown, prefix: Hook(nameof(EnterShutdown)), finalizer: Hook(nameof(LeaveShutdown)));
                Application.quitting += OnQuit;
            }
            catch { harmony.UnpatchSelf(); throw; }
        }

        static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(WorldCleanup), name);
        static void OnQuit() => quitting = true;
        static void EnterShutdown()
        {
            if (!quitting) return;
            deferred = 0;
            shuttingDown = true;
            Debug.Log("EXITGUARD final world cleanup started");
        }
        static void LeaveShutdown(Exception __exception)
        {
            if (!shuttingDown) return;
            shuttingDown = false;
            Debug.Log("EXITGUARD world cleanup ended, deferred=" + deferred +
                ", remaining=" + World.All.Count + ", exception=" + (__exception != null));
        }
        static void EnterDispose() { if (shuttingDown) ++disposing; }
        static void LeaveDispose() { if (shuttingDown) --disposing; }
        static bool UseWorldDisposal()
        {
            if (!shuttingDown || disposing <= 0) return false;
            ++deferred;
            return true;
        }

        // Only at final shutdown, let EntityComponentStore.Dispose free the system entities
        // together with their chunks. Preserve all system callbacks and state deallocation.
        static IEnumerable<CodeInstruction> DeferSystemEntities(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var body = new List<CodeInstruction>(instructions);
            if (body.Count < 13 ||
                body[0].opcode != OpCodes.Ldarg_2 ||
                !(body[1].operand is MethodInfo handle) || handle.Name != "get_SystemHandle" ||
                body[3].opcode != OpCodes.Ldarg_0 ||
                !(body[4].operand is FieldInfo manager) || manager.Name != "m_EntityManager" ||
                !(body[6].operand is FieldInfo entity) || entity.Name != "m_Entity" ||
                body[7].opcode != OpCodes.Conv_U || body[8].opcode != OpCodes.Ldc_I4_1 ||
                body[9].opcode != OpCodes.Call || !(body[9].operand is MethodInfo destroy) ||
                destroy.DeclaringType != typeof(EntityManager) || destroy.Name != "DestroyEntityInternal" ||
                body[10].opcode != OpCodes.Ldarg_2 ||
                !(body[11].operand is FieldInfo ptr) || ptr.Name != "m_SystemPtr")
                throw new NotSupportedException("Different system entity cleanup sequence");
            var releaseState = generator.DefineLabel();
            body[10].labels.Add(releaseState);
            body.InsertRange(0, new[]
            {
                CodeInstruction.Call(typeof(WorldCleanup), nameof(UseWorldDisposal)),
                new CodeInstruction(OpCodes.Brtrue, releaseState)
            });
            return body;
        }
    }

    internal static class WindowCleanup
    {
        // Only the verified Windows x64 Mono build. No DLL edits or global UI Automation changes.
        const string Digest = "7E2CB9CC4DE1A5952569B4A050DED390F789C24F922C9DC2CDC64A51E0A78899";
        const int WindowClosingCallback = 0x107600;
        const int AccessibilityState = 0x217b8c0;
        const int PlayerWindow = 0x22ada28;
        static IntPtr player;

        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern IntPtr GetModuleHandleW(string name);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern uint GetModuleFileNameW(IntPtr module, StringBuilder name, int size);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        delegate void DisconnectProvider();

        internal static bool MatchPlayer()
        {
            var module = GetModuleHandleW("UnityPlayer.dll");
            if (module == IntPtr.Zero) return false;
            var path = new StringBuilder(1024);
            var size = GetModuleFileNameW(module, path, path.Capacity);
            if (size == 0 || size >= path.Capacity) return false;
            using (var file = File.OpenRead(path.ToString()))
            using (var sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "") != Digest) return false;
            player = module;
            return true;
        }

        internal static void OnQuit()
        {
            Application.quitting -= OnQuit;
            if (player == IntPtr.Zero || GetModuleHandleW("UnityPlayer.dll") != player) return;
            // Unity's own window-closing callback releases the UIA provider and clears its
            // active flag. The later module cleanup can then run after the HWND has gone.
            var state = Marshal.ReadIntPtr(player, AccessibilityState);
            if (state == IntPtr.Zero || Marshal.ReadByte(state, 0x28) == 0)
            {
                Debug.Log("EXITGUARD no active window provider");
                return;
            }
            var window = Marshal.ReadIntPtr(player, PlayerWindow);
            if (window == IntPtr.Zero) return;
            var hwnd = Marshal.ReadIntPtr(window, 0xe0);
            if (hwnd == IntPtr.Zero || GetWindowThreadProcessId(hwnd, out _) != GetCurrentThreadId()) return;
            var callback = (DisconnectProvider)Marshal.GetDelegateForFunctionPointer(
                IntPtr.Add(player, WindowClosingCallback), typeof(DisconnectProvider));
            callback();
            Debug.Log("EXITGUARD UIA disconnected, active=" + Marshal.ReadByte(state, 0x28));
        }
    }
}
