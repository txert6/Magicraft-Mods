using System;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;

namespace EnchantingCoinDrop
{
    // Both grass variants call the base death callback before being pooled.
    [HarmonyPatch(typeof(UnitBase), nameof(UnitBase.AfterDead))]
    internal static class NightmareMaxGrassPatch
    {
        // Chapter 1, floor 0, with the spell-ban panel and both grass variants.
        private const int OpeningRoomId = 1011;
        private const int FlowerGrassId = 30101;
        private const int MagicGrassId = 30102;
        private const int RelicCount = 3;
        private const string CompletedRunKey = "yun.magicraft.maxgrass.";

        private static BattleData _run;
        private static uint _seed;
        private static readonly int[] DroppedRelicIds = new int[RelicCount];
        private static int _droppedCount;

        [HarmonyPostfix]
        private static void Postfix(UnitBase __instance, ref TakeDamageInfo_Dots info)
        {
            if (__instance == null || __instance.myPpt == null)
                return;

            int unitId = __instance.myPpt.unitCfg.id;
            if (unitId != FlowerGrassId && unitId != MagicGrassId)
                return;

            // Direct cleanup deaths have a synthetic damage record with no hit.
            if (!ExtraDifficulty.IsNightmareMax || (info.damage <= 0d && info.realDamage <= 0d && info.spell.Entity == Entity.Null))
                return;

            try
            {
                var level = LevelMgr.Inst;
                BattleData run = DataMgr.selectedWorldData?.battleData11;
                var create = QuickCreateSystem.Inst;
                if (level == null || create == null || run == null || run.currentStage != 1 || run.currentLevel != 0)
                    return;

                Vector2Int room = level.CurrentRoomMapPos;
                if (level.RoomCfgs == null || !level.RoomCfgs.TryGetValue(room, out RoomConfig config)
                    || config.id != OpeningRoomId)
                    return;

                if (!ReferenceEquals(_run, run) || _seed != run.endlessSeed)
                {
                    _run = run;
                    _seed = run.endlessSeed;
                    // Initialize generates a new nonzero seed for every run, including mainline.
                    int savedSeed = PlayerPrefs.GetInt(CompletedRunKey + DataMgr.currentSelectWorldIndex, 0);
                    _droppedCount = run.endlessSeed != 0 && savedSeed == run.endlessSeed ? RelicCount : 0;
                    Array.Clear(DroppedRelicIds, 0, RelicCount);
                }
                if (_droppedCount >= RelicCount)
                    return;

                Vector3[] points = Tool2D.GetCircleDancePoints(__instance.transform.position, RelicCount, 0.55f);
                while (_droppedCount < RelicCount)
                {
                    Vector3 point = Tool2D.GetNavMeshPointIngoreZ(points[_droppedCount]);
                    ItemInfo relic = RollRelic(run);
                    if (relic.id <= 0)
                        return;
                    Entity drop = Entity.Null;
                    try
                    {
                        drop = create.CreateItem(room, relic, point);
                    }
                    finally
                    {
                        if (drop == Entity.Null)
                            run.BackRelicToPool(relic.id, relic.relicCount);
                    }
                    if (drop == Entity.Null)
                        return;

                    DroppedRelicIds[_droppedCount++] = relic.id;
                    EnchantingCoinPlugin.Log.LogInfo($"噩梦MAX：草丛掉落遗物 {_droppedCount}/{RelicCount}（ID {relic.id}）");
                }
                if (run.endlessSeed != 0)
                {
                    PlayerPrefs.SetInt(CompletedRunKey + DataMgr.currentSelectWorldIndex, (int)run.endlessSeed);
                    PlayerPrefs.Save();
                }
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("噩梦MAX 草丛遗物掉落异常: " + e.Message);
            }
        }

        private static ItemInfo RollRelic(BattleData run)
        {
            const int rarityCount = (int)ItemDropType.Epic - (int)ItemDropType.Common + 1;
            int firstTier = UnityEngine.Random.Range(0, rarityCount);
            ItemInfo relic = default;
            for (int i = 0; i < rarityCount; i++)
            {
                var tier = (ItemDropType)((int)ItemDropType.Common + (firstTier + i) % rarityCount);
                relic = run.GetRelicDropFromPool(tier, 1, DroppedRelicIds);
                if (!IDMgr.IsFallbackRelic(relic.id))
                    return relic;
            }
            // All rarities exhausted: use the game's own 997–999 fallback.
            return relic;
        }
    }
}
