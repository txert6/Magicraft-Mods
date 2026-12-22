using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace EnchantingCoinDrop
{
    /// <summary>
    /// 房间结算奖励"双份"(v3.10.7)。
    ///
    /// 三个补丁全部走游戏自己的机制, 不新造奖励流程:
    ///   1) 遗物: UILevelReward.GetMaxRelicPickCount() 由 1 抬到 2。
    ///      游戏原生就支持"多选遗物"(有遗物能给 +1 选取数), UI 标题会自动显示
    ///      "还可选 N 个", 选满才关, 所以这条路是原版走熟的路。
    ///   2) 金币房: OutputMgr_Dots.GetLevelReward(Coin) 生成 10 堆金币, 这里翻成 20 堆。
    ///      纯数据翻倍, 不碰任何实体/UI。
    ///   3) 血量上限房: 同房间再生成一个同类奖励球(点两次, 每次走原版的
    ///      ChangeHPMax + 回血), 位置只偏移一点点, 偏移失败就原位叠放。
    ///
    /// 没做的(有意):
    ///   法术 —— 原版默认就是 2 选 2(等于已经全拿), 要双份得把选项和选取同时翻倍,
    ///           会把法术池消耗翻倍、强度飙升, 收益不值得风险。
    ///   法杖 —— 原版没有多选机制, 只能再造球, 改动面最大。
    ///   Boss/章节奖励 —— 在协程里异步生成, 不在同一个调用栈, 容易踩空。
    /// </summary>
    internal static class RoomRewardBoost
    {
        internal static ConfigEntry<bool> DoubleRelic;
        internal static ConfigEntry<bool> DoubleCoin;
        internal static ConfigEntry<bool> DoubleMaxHp;
        internal static ConfigEntry<float> MaxHpOffset;

        private static int _logCount;

        internal static void BindConfig(ConfigFile config)
        {
            DoubleRelic = config.Bind("Reward", "DoubleRelicPick", true,
                "房间结算的遗物奖励从\"3选1\"变成\"3选2\"。走游戏原生的多选机制(有遗物能给+1选取数),"
                + "UI 标题会自动显示还能选几个。关 = 原版只选 1 个。");

            DoubleCoin = config.Bind("Reward", "DoubleCoinRoom", true,
                "金币房的掉落堆数翻倍(原版 10 堆 → 20 堆)。只改数量, 不改面额分布。");

            DoubleMaxHp = config.Bind("Reward", "DoubleMaxHpRoom", true,
                "血量上限房(生命上限+回血)在同一个房间再生成一个奖励球, 点两次拿两份。"
                + "两个球都会登记为\"未领取奖励\", 两个都点完门才开。");

            MaxHpOffset = config.Bind("Reward", "SecondRewardOffset", 0.45f,
                new ConfigDescription(
                    "血量上限房第二个奖励球相对第一个的横向偏移(格)。0 = 完全叠在原位(最稳但看着像一个球)。",
                    new AcceptableValueRange<float>(0f, 2f)));
        }

        internal static void PatchAll(Harmony harmony)
        {
            TryPatch(harmony, typeof(RewardRelicPickPatch), "遗物奖励双选");
            TryPatch(harmony, typeof(RewardCoinRoomPatch), "金币房堆数翻倍");
            TryPatch(harmony, typeof(RewardMaxHpRoomPatch), "血量上限房双份");
        }

        private static void TryPatch(Harmony harmony, Type type, string label)
        {
            try
            {
                harmony.PatchAll(type);
                EnchantingCoinPlugin.Log.LogInfo("结算奖励补丁已应用: " + label);
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning(
                    string.Format("结算奖励的「{0}」补丁未应用(游戏版本可能已变), 该功能保持原版: {1}",
                        label, e.Message));
            }
        }

        internal static void LogApplied()
        {
            if (_logCount < 3)
            {
                _logCount++;
                EnchantingCoinPlugin.Log.LogInfo("血量上限房已翻倍: 同房间再生成一个奖励球(点两次各拿一份)");
            }
        }
    }

    // ---------------- 1) 遗物 3 选 2 ----------------

    [HarmonyPatch]
    internal static class RewardRelicPickPatch
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(UILevelReward), "GetMaxRelicPickCount")]
        internal static void Postfix(ref int __result)
        {
            try
            {
                if (RoomRewardBoost.DoubleRelic == null || !RoomRewardBoost.DoubleRelic.Value || __result >= 2)
                {
                    return;
                }
                int options = 3;
                try
                {
                    options = OutputMgr.GetRelicOptionCount();
                }
                catch (Exception)
                {
                }
                __result = Mathf.Clamp(2, 1, Mathf.Max(1, options));
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("遗物双选判定异常(按原版单选): " + e.Message);
            }
        }
    }

    // ---------------- 2) 金币房堆数翻倍 ----------------

    [HarmonyPatch]
    internal static class RewardCoinRoomPatch
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(OutputMgr_Dots), "GetLevelReward")]
        internal static void Postfix(LevelRewardType type, ref List<ItemInfo> __result)
        {
            try
            {
                if (RoomRewardBoost.DoubleCoin == null || !RoomRewardBoost.DoubleCoin.Value)
                {
                    return;
                }
                if (type != LevelRewardType.Coin || __result == null || __result.Count == 0)
                {
                    return;
                }
                int n = __result.Count;
                for (int i = 0; i < n; i++)
                {
                    __result.Add(__result[i]);
                }
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("金币房翻倍异常(按原版数量): " + e.Message);
            }
        }
    }

    // ---------------- 3) 血量上限房双份 ----------------

    [HarmonyPatch]
    internal static class RewardMaxHpRoomPatch
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(RoomController), "OnRoomFinish")]
        internal static void Prefix(RoomController __instance, out int __state)
        {
            __state = -1;
            try
            {
                if (__instance != null && __instance.levelRewardEttList != null)
                {
                    __state = __instance.levelRewardEttList.Count;
                }
            }
            catch (Exception)
            {
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(RoomController), "OnRoomFinish")]
        internal static void Postfix(RoomController __instance, int __state, Vector3 finishDropPoint)
        {
            if (RoomRewardBoost.DoubleMaxHp == null || !RoomRewardBoost.DoubleMaxHp.Value)
            {
                return;
            }
            if (__instance == null || __state < 0)
            {
                return;
            }
            try
            {
                LevelMgr lm = LevelMgr.Inst;
                if (lm == null || lm.CurrentRewardType != LevelRewardType.MaxHP)
                {
                    return;
                }
                List<Entity> list = __instance.levelRewardEttList;
                // 普通房间(没有奖励球)打完也会进这里, 数量没变就说明这一间没生成奖励
                if (list == null || list.Count <= __state)
                {
                    return;
                }
                Entity src = list[list.Count - 1];
                World world = World.DefaultGameObjectInjectionWorld;
                if (world == null || !world.IsCreated)
                {
                    return;
                }
                EntityManager em = world.EntityManager;
                if (!em.Exists(src) || !em.HasComponent<LevelReward>(src))
                {
                    return;
                }
                if (em.GetComponentData<LevelReward>(src).rewardType != LevelRewardType.MaxHP)
                {
                    return;
                }

                // 用原版同一个取点函数算位置(确定性, 和第一个球同源), 再横向挪一点
                Vector3 pos = __instance.GetDoorToWalkablePoint(finishDropPoint);
                float off = (RoomRewardBoost.MaxHpOffset != null)
                    ? Mathf.Max(0f, RoomRewardBoost.MaxHpOffset.Value)
                    : 0.45f;

                Entity copy = Entity.Null;
                if (off > 0.01f)
                {
                    try
                    {
                        copy = QuickCreateSystem.Inst.CreateLevelReward(
                            LevelRewardType.MaxHP, new List<ItemInfo>(),
                            new float3(pos.x + off, pos.y, pos.z));
                    }
                    catch (Exception)
                    {
                        copy = Entity.Null;
                    }
                }
                if (copy == Entity.Null)
                {
                    // 偏移版没造出来就原位叠放: 原位一定可达, 不会把玩家卡在门里
                    copy = QuickCreateSystem.Inst.CreateLevelReward(
                        LevelRewardType.MaxHP, new List<ItemInfo>(),
                        new float3(pos.x, pos.y, pos.z));
                }
                __instance.LevelRewardRegister(copy);
                RoomRewardBoost.LogApplied();
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("血量上限双份未生效(原奖励不受影响): " + e.Message);
            }
        }
    }
}
