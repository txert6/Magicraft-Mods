using System;
using System.Collections.Generic;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;

namespace EnchantingCoinDrop
{
    /// <summary>
    /// 各功能的游戏内补丁(开关 = 原版研究状态,由鲸鱼娘研究条目控制):
    /// 研究值提升(浆果/重铸器/钥匙串)、贪婪种子常驻(充满自动重置)、食腐舌簇三选一。
    /// 贪婪种子与选项/重选类功能的"开局自带"在插件的场景加载流程里发放。
    /// </summary>
    public static class CampBoostPatches
    {
        // ---------- 研究值提升:浆果概率 / 重铸器次数 / 钥匙数量(多级取族内最大) ----------

        [HarmonyPatch(typeof(WorldData), nameof(WorldData.GetResearchValueConsiderActive))]
        [HarmonyPostfix]
        public static void ResearchValuePostfix(ResearchAbilityType type, ref int __result)
        {
            try
            {
                if (type == ResearchAbilityType.WildBerry && WhaleMod.FeatureOn(WhaleMod.RIdBerry))
                {
                    __result = Math.Max(__result, WhaleMod.FamilyValue(9004, 30));
                }
                else if (type == ResearchAbilityType.ProcessReroll && WhaleMod.FeatureOn(WhaleMod.RIdReroll1))
                {
                    __result = Math.Max(__result, WhaleMod.FamilyValue(9005, 30));
                }
                else if (type == ResearchAbilityType.KeyChain && WhaleMod.FeatureOn(WhaleMod.RIdKeychain1))
                {
                    __result = Math.Max(__result, WhaleMod.FamilyValue(9006, 4));
                }
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("ResearchValue patch error: " + e.Message);
            }
        }

        // ---------- 贪婪种子(relic 49): 开局赠送一颗, 结算后回收进遗物池 ----------

        /// <summary>
        /// v3.10.6 (B2) 重做。旧版是"充满后自动重置计时, 于是永远在充能" —— 有两个副作用:
        ///   1) 原版充能期间会吞掉全部治疗量(recoveryHP 直接归零), 常驻之后所有治疗都变成
        ///      "每 100 点换 70 最大生命", 上限越高回血占比越低, 玩家看到的就是"血回不满";
        ///   2) 充满时原版会递归调 UnitRecoveryHP, 旧补丁在同一帧把计时清零 -> 递归深度变成
        ///      "治疗量 / 100"。6 万血配大额金币回血就是上千层递归 + 上千个飘字, 卡死甚至栈溢出。
        /// 现在改成一次性: 充满 -> 拿满 +70 最大生命 -> 从玩家身上移除 -> 放回遗物池,
        /// 之后还能从遗物池再抽到, 但不会再无限叠加。
        /// </summary>
        [HarmonyPatch(typeof(Relic_GreedSeed), nameof(Relic_GreedSeed.HideSelf))]
        [HarmonyPostfix]
        public static void GreedSeedConsume(Relic_GreedSeed __instance)
        {
            try
            {
                if (!WhaleMod.FeatureOn(WhaleMod.RIdGreedSeed) || __instance == null || __instance.RelicCfg == null)
                {
                    return;
                }
                // HideSelf 只在"充能满"时调用, 这里再核一次, 防止别处误调把没充满的种子收走
                if (__instance.RelicCfg.intTimer < __instance.RelicCfg.int1.result)
                {
                    return;
                }
                PlayerMgr pm = PlayerMgr.Inst;
                if (pm == null || pm.BaData == null || pm.ItemCtrller == null)
                {
                    return;
                }
                if (!HoldsGreedSeed(pm))
                {
                    return; // 已回收过(计时停在满值, HideSelf 可能被重复调用)
                }
                try
                {
                    pm.ItemCtrller.RelicRemove(49); // 从玩家身上移除(内部 DestroySelf + 清引用)
                }
                finally
                {
                    // 就算移除过程里 UI 刷新抛异常, 也要保证种子回到池里, 否则这一局就再也抽不到了
                    try
                    {
                        pm.BaData.BackRelicToPool(49, 1);
                    }
                    catch (Exception)
                    {
                    }
                }
                EnchantingCoinPlugin.Log.LogInfo("贪婪种子已结算(+70 最大生命), 已从玩家身上移除并放回遗物池");
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("GreedSeed consume error: " + e.Message);
            }
        }

        /// <summary>玩家身上是否还挂着贪婪种子。</summary>
        internal static bool HoldsGreedSeed(PlayerMgr pm)
        {
            List<RelicConfig> list = pm.BaData.relicCfgs;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].id == 49)
                {
                    return true;
                }
            }
            return false;
        }

        // ---------- 食腐舌簇三选一 ----------

        internal static int tongueFlagFrame = -1;
        private static bool insideTonguePick;

        /// <summary>舌簇取法术的调用特征:level=1 + Special + exceptID=10201(全游戏唯一)。</summary>
        [HarmonyPatch(typeof(BattleData), nameof(BattleData.GetSpellFromPool))]
        [HarmonyPostfix]
        public static void TongueFlagPostfix(int level, ItemDropType dropType, int exceptID)
        {
            if (!insideTonguePick && level == 1 && dropType == ItemDropType.Special
                && exceptID == 10201 && WhaleMod.FeatureOn(WhaleMod.RIdTongue))
            {
                tongueFlagFrame = Time.frameCount;
            }
        }

        [HarmonyPatch(typeof(PlayerItemController), nameof(PlayerItemController.RewardDropFly), new Type[]
        {
            typeof(int), typeof(SpecialObj217.rewardType), typeof(Vector3), typeof(Vector3),
            typeof(Vector3?), typeof(bool), typeof(Action), typeof(bool), typeof(bool), typeof(RoomController)
        })]
        [HarmonyPrefix]
        public static bool TongueThreePickPrefix(SpecialObj217.rewardType rewardType, Vector3 worldPoint)
        {
            if (rewardType != SpecialObj217.rewardType.SpellSpecial
                || tongueFlagFrame != Time.frameCount
                || !WhaleMod.FeatureOn(WhaleMod.RIdTongue))
            {
                return true;
            }
            tongueFlagFrame = -1;
            try
            {
                if (PlayerMgr.Inst == null || PlayerMgr.Inst.BaData == null
                    || QuickCreateSystem.Inst == null || LevelMgr.Inst == null
                    || LevelMgr.Inst.CurrentRoomCtrller == null)
                {
                    return true;
                }

                insideTonguePick = true;
                List<ItemInfo> options;
                try
                {
                    options = new List<ItemInfo>();
                    List<int> picked = new List<int>();
                    for (int attempt = 0; attempt < 60 && picked.Count < 3; attempt++)
                    {
                        int id = PlayerMgr.Inst.BaData.GetSpellFromPool(1, ItemDropType.Special, 10201);
                        if (!picked.Contains(id))
                        {
                            picked.Add(id);
                        }
                    }
                    for (int i = 0; i < picked.Count; i++)
                    {
                        options.Add(new ItemInfo(ItemType.Spell, picked[i]));
                    }
                }
                finally
                {
                    insideTonguePick = false;
                }
                if (options.Count == 0)
                {
                    return true;
                }

                Entity ett = QuickCreateSystem.Inst.CreateLevelReward(LevelRewardType.Spell, options, worldPoint);
                LevelMgr.Inst.CurrentRoomCtrller.LevelRewardRegister(ett);
                GameUISingletonMono<UILevelReward>.ShowInit(ett);
                Time.timeScale = 0f;
                PlayerMgr.Inst.PlayerCtrller.StopMotion();
                EnchantingCoinPlugin.Log.LogInfo("食腐舌簇三选一已生成(" + options.Count + " 个选项)");
                return false;
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("Tongue patch error: " + e.Message);
                return true;
            }
        }
    }
}
