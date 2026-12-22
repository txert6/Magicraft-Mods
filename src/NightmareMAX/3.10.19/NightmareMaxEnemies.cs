using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;

namespace EnchantingCoinDrop
{
    [HarmonyPatch(typeof(UnitProperty_Dots), nameof(UnitProperty_Dots.Initialize))]
    internal static class NightmareMaxEnemyHpPatch
    {
        [HarmonyPrefix]
        private static void Prefix(ref UnitProperty_Dots __instance, out bool __state)
        {
            __state = !__instance.isInitialed && ExtraDifficulty.UseMaxEnemyStats;
        }

        [HarmonyPostfix]
        private static void Postfix(ref UnitProperty_Dots __instance, bool __state)
        {
            if (!__state || !__instance.isInitialed || __instance.unitCfg.isHybirdUnit)
            {
                return;
            }

            if (!IsEnemy(__instance.unitCfg.unitType))
            {
                return;
            }

            TripleHealth(ref __instance.unitCfg);
        }

        internal static bool IsEnemy(UnitType type)
        {
            return type == UnitType.Monster || type == UnitType.Elite || type == UnitType.Boss;
        }

        internal static void TripleHealth(ref UnitConfig config)
        {
            config.maxHP *= (double)ExtraDifficulty.NightmareMaxEnemyMultiplier;
            config.currentHP = config.maxHP;
        }
    }

    [HarmonyPatch(typeof(UnitProperty), "EveryInitialize")]
    internal static class NightmareMaxHybridHpPatch
    {
        [HarmonyPostfix]
        private static void Postfix(UnitProperty __instance)
        {
            if (!ExtraDifficulty.UseMaxEnemyStats || !__instance.unitCfg.isHybirdUnit ||
                !NightmareMaxEnemyHpPatch.IsEnemy(__instance.unitCfg.unitType))
            {
                return;
            }

            World world = World.DefaultGameObjectInjectionWorld;
            Entity entity = __instance.myEntity;
            if (world == null || !world.IsCreated || entity == Entity.Null)
            {
                return;
            }

            EntityManager manager = world.EntityManager;
            if (!manager.Exists(entity) || !manager.HasComponent<UnitProperty_Dots>(entity))
            {
                return;
            }

            // 游戏在托管单位的数值补丁执行前复制一份战斗属性给实体。
            UnitProperty_Dots property = manager.GetComponentData<UnitProperty_Dots>(entity);
            NightmareMaxEnemyHpPatch.TripleHealth(ref property.unitCfg);
            manager.SetComponentData(entity, property);
        }
    }

    [HarmonyPatch(typeof(MonsterBorn), "CreateMonster")]
    internal static class NightmareMaxHybridCountPatch
    {
        // 混合怪使用对象池，在游戏原有的循环中生成，保留出生事件、掉落和房间登记。
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var hybridField = AccessTools.Field(typeof(UnitConfig), nameof(UnitConfig.isHybirdUnit));
            var positionGetter = AccessTools.PropertyGetter(typeof(Transform), nameof(Transform.position));
            int branch = code.FindIndex(instruction => instruction.LoadsField(hybridField));
            int position = code.FindIndex(instruction => instruction.Calls(positionGetter));

            // 1.2.73 中局部变量 0 是出生数量，1 是混合怪循环下标。
            if (branch < 0 || position <= branch + 4 ||
                (code[branch + 1].opcode != OpCodes.Brfalse && code[branch + 1].opcode != OpCodes.Brfalse_S) ||
                code[branch + 2].opcode != OpCodes.Ldc_I4_0 || code[branch + 3].opcode != OpCodes.Stloc_1 ||
                !code.Exists(instruction => instruction.opcode == OpCodes.Stloc_0))
            {
                throw new InvalidOperationException("无法识别混合怪的生成循环");
            }

            code.InsertRange(position + 1, new[]
            {
                new CodeInstruction(OpCodes.Ldloc_1),
                new CodeInstruction(OpCodes.Ldloc_0),
                CodeInstruction.Call(typeof(NightmareMaxHybridCountPatch), nameof(Spread))
            });
            code.InsertRange(branch + 2, new[]
            {
                new CodeInstruction(OpCodes.Ldloc_0),
                new CodeInstruction(OpCodes.Ldarg_0),
                CodeInstruction.LoadField(typeof(MonsterBorn), "objData"),
                CodeInstruction.Call(typeof(NightmareMaxHybridCountPatch), nameof(SpawnCount)),
                new CodeInstruction(OpCodes.Stloc_0)
            });
            return code;
        }

        private static int SpawnCount(int count, RoomObjData objData)
        {
            if (!ExtraDifficulty.UseMaxEnemyStats || UnitConfig.map[objData.id].unitType != UnitType.Monster)
            {
                return count;
            }
            return count * ExtraDifficulty.NightmareMaxEnemyMultiplier;
        }

        private static Vector3 Spread(Vector3 position, int index, int count)
        {
            // 原版对双倍敌人有独立的偏移分支。MAX 三只或六只时沿同一轴均匀排开。
            if (count > 2)
            {
                position.x += (index - (count - 1) * 0.5f) * 0.4f;
            }
            return position;
        }
    }
}
