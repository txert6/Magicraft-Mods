using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using HarmonyLib;

[assembly: AssemblyVersion("1.0.0.0")]

namespace MagicraftMods.UniqueRelicStacks
{
    [BepInPlugin(Id, "Unique Relic Stacks", "1.0.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "jasper.magicraft.uniquerelicstacks";
        private Harmony patches;

        private void Awake()
        {
            if (!Config.Bind("General", "Enabled", true,
                "允许独特遗物重复拾取和叠加。更改后重启游戏。").Value)
            {
                Logger.LogInfo("Unique Relic Stacks disabled.");
                return;
            }
            patches = new Harmony(Id);
            try
            {
                StackPatches.Install(patches);
                Logger.LogInfo("Unique Relic Stacks ready (4/4). Pickup, receipt and run restore only.");
            }
            catch (Exception error)
            {
                patches.UnpatchSelf();
                patches = null;
                Logger.LogError("Cannot install all four hooks. Vanilla limits retained. " + error);
            }
        }
    }

    // Local call replacements keep the original limit in drop pools and upgrade lotteries.
    public static class StackPatches
    {
        private delegate int NativeLimit(RelicConfig item, bool endless, WorldData world);
        private static NativeLimit nativeLimit;
        private static MethodInfo maxMethod, remainingMethod;

        private static MethodInfo Find(Type type, string name, params Type[] args)
        {
            var method = AccessTools.Method(type, name, args.Length == 0 ? null : args);
            if (method == null) throw new MissingMethodException(type.FullName, name);
            return method;
        }

        internal static void Install(Harmony harmony)
        {
            maxMethod = Find(typeof(RelicConfig), "GetMaxCount", typeof(bool), typeof(WorldData));
            remainingMethod = Find(typeof(BattleData), "GetRemainingRelicLevels", typeof(int), typeof(bool));
            nativeLimit = (NativeLimit)Delegate.CreateDelegate(typeof(NativeLimit), maxMethod);
            var replacements = new HarmonyMethod(Find(typeof(StackPatches), nameof(ReplaceLimit)));
            var targets = new[] {
                Find(typeof(BattleData), "ResolveReservedRelicDrop", typeof(ItemInfo)),
                Find(typeof(PlayerItemController), "GetRelicFlyPreProcess", typeof(int), typeof(bool)),
                Find(typeof(PlayerItemController), "RelicAdd", typeof(int), typeof(bool), typeof(bool), typeof(bool)),
                Find(typeof(PlayerMgr), "RestoreArchivedState")
            };
            foreach (var method in targets) harmony.Patch(method, transpiler: replacements);
        }

        private static IEnumerable<CodeInstruction> ReplaceLimit(
            IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            bool pickup = original.Name == "ResolveReservedRelicDrop" || original.Name == "GetRelicFlyPreProcess";
            var from = pickup ? remainingMethod : maxMethod;
            var to = Find(typeof(StackPatches), pickup ? nameof(PickupRemaining) : nameof(ReceiptLimit));
            var code = new List<CodeInstruction>(instructions);
            int changes = 0;
            foreach (var op in code)
            {
                if ((op.opcode == OpCodes.Call || op.opcode == OpCodes.Callvirt) && from.Equals(op.operand))
                {
                    // Retain branch labels and exception blocks on the original instruction.
                    op.opcode = OpCodes.Call;
                    op.operand = to;
                    changes++;
                }
            }
            if (changes != 1)
                throw new InvalidOperationException(original.Name + " has " + changes + " limit checks, expected one.");
            return code;
        }

        private static bool CanStack(RelicConfig item)
        {
            return item != null && item.Rarity == ItemDropType.Special &&
                   item.abilityType != RelicAbilityType.RandomLevelUp &&
                   item.abilityType != RelicAbilityType.RestartKey;
        }

        public static int ReceiptLimit(RelicConfig item, bool endless, WorldData world)
        {
            return CanStack(item) ? int.MaxValue : nativeLimit(item, endless, world);
        }

        public static int PickupRemaining(BattleData battle, int id, bool includeFlying)
        {
            RelicConfig item;
            if (!RelicConfig.dic.TryGetValue(id, out item) || !CanStack(item))
                return battle.GetRemainingRelicLevels(id, includeFlying);
            // Only available capacity changes. Vanilla still takes min(capacity, actual drop count).
            long available = int.MaxValue;
            foreach (var owned in battle.relicCfgs)
            {
                if (owned == null || owned.id != id) continue;
                available -= Math.Max(0, owned.level);
                break;
            }
            if (includeFlying && UIPlayerDataMgr.Inst != null &&
                PlayerMgr.Inst != null && PlayerMgr.Inst.BaData == battle)
                available -= Math.Max(0, UIPlayerDataMgr.Inst.GetFlyingRelicCountById(id));
            return (int)Math.Max(0L, available);
        }
    }
}
