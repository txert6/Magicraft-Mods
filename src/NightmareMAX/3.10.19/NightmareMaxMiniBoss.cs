using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace EnchantingCoinDrop
{
    [HarmonyPatch(typeof(BattleMgr), "GetRoomCfgs")]
    internal static class NightmareMaxMiniBossPatch
    {
        [HarmonyPostfix]
        private static void Postfix(BattleMgr __instance, Dictionary<Vector2Int, RoomConfig> __result)
        {
            if (!ExtraDifficulty.IsNightmareMax || __result == null || __result.Count != 1 ||
                !__result.TryGetValue(Vector2Int.zero, out RoomConfig elite) || elite.type != RoomType.Elite)
                return;

            try
            {
                int id = AltarRoomId(__instance.CurrentStage);
                if (id == 0)
                    return;

                RoomConfig altar = RoomConfig.GetConfig(id);
                if (altar.type != RoomType.BloodRelic || altar.accessLeft == Vector2Data.Up1000 ||
                    !TrySetRightAccess(ref elite))
                {
                    EnchantingCoinPlugin.Log.LogWarning($"噩梦MAX 小首领房 {elite.id} 无可用通道，保留原房间");
                    return;
                }

                // 仅修改本层的配置副本，原小首领房保留通关出口，侧门由清场逻辑开启。
                __result.Add(Vector2Int.right, altar);
                __result[Vector2Int.zero] = elite;
                EnchantingCoinPlugin.Log.LogInfo($"噩梦MAX 小首领房 {elite.id} 右侧连接血色遗物房 {id}");
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("噩梦MAX 血色遗物房生成异常: " + e.Message);
            }
        }

        internal static int AltarRoomId(int stage)
        {
            // 1005 是剧情房。第五章沿用带血色祭坛的 1004。
            return stage >= 1 && stage <= 10 ? 1000 + Math.Min(4, (stage + 1) / 2) : 0;
        }

        internal static bool TrySetRightAccess(ref RoomConfig room)
        {
            if (room.accessRight != Vector2Data.Up1000)
                return true;
            if (room.themeType == RoomThemeType.Theme12_Chapter5_2 && room.theme8Width > 0)
            {
                // 岛屿房的通道坐标由游戏按房间宽度计算。
                room.accessRight = Vector2Data.Zero;
                return true;
            }
            if (room.allTileList == null || room.allTileList.Count == 0 || room.allTileList[0] == null)
                return false;

            var floor = room.allTileList[0];
            float edge = float.MinValue;
            foreach (var tile in floor)
                edge = Math.Max(edge, tile.x);

            float nearest = float.MaxValue;
            foreach (var tile in floor)
            {
                float distance = Math.Abs(tile.y + 0.5f);
                if (tile.x != edge || distance >= nearest || !room.CheckDoorIsCorrect(tile, FourDir.Right))
                    continue;
                nearest = distance;
                room.accessRight = tile;
            }
            return nearest < float.MaxValue;
        }
    }
}
