using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EnchantingCoinDrop
{
    /// <summary>
    /// Magicraft 鲸鱼娘Mod:
    /// 营地老头旁边出现鲸鱼娘 NPC(开源素材),靠近触发原版对话并打开原版研究界面,
    /// 七个Mod功能作为研究条目出售,货币为混沌核心,解锁后可自由停用/启用:
    /// 注魔硬币稳定出 / 合成两合一 / 贪婪种子无限叠加 / 野生浆果增强 /
    /// 重铸器下一级 / 钥匙串下一级 / 食腐舌簇三选一
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class EnchantingCoinPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "yun.magicraft.enchantingcoindrop";
        public const string PluginName = "EnchantingCoinDrop";
        public const string PluginVersion = "3.10.20";

        internal static ManualLogSource Log;

        /// <summary>插件实例本身, 用来跑"延迟一帧再发诅咒"之类的协程。</summary>
        internal static EnchantingCoinPlugin Instance;

        internal static void RunCoroutine(IEnumerator e)
        {
            if (Instance != null && e != null)
            {
                Instance.StartCoroutine(e);
            }
        }

        internal static ConfigEntry<int> RewardChancePercent;
        internal static ConfigEntry<int> PoolChancePercent;
        internal static ConfigEntry<bool> SkipIfOwned;
        internal static ConfigEntry<int> SpellId;
        internal static ConfigEntry<int> CompoundMaterialCount;
        internal static ConfigEntry<float> WhaleOffsetX;
        internal static ConfigEntry<float> WhaleOffsetY;
        internal static ConfigEntry<float> WhaleScale;
        internal static ConfigEntry<float> ResearchCostMultiplier;

        /// <summary>鲸鱼娘研究条目的实际混沌核心价格(倍率后)。</summary>
        internal static int EffectiveCost(int baseCost)
        {
            float m = (ResearchCostMultiplier != null) ? ResearchCostMultiplier.Value : 1f;
            if (m <= 0f)
            {
                return 0;
            }
            return Mathf.CeilToInt(baseCost * m);
        }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            SpellId = Config.Bind("Drop", "SpellId", 10201,
                "要提升掉落的法术ID(10201=注魔硬币)。一般不用改。");
            RewardChancePercent = Config.Bind("Drop", "RewardChancePercent", 100,
                new ConfigDescription(
                    "关卡法术奖励中出现注魔硬币的概率(0-100)。100=每个法术奖励都带一个注魔硬币选项(稳定出)。",
                    new AcceptableValueRange<int>(0, 100)));
            PoolChancePercent = Config.Bind("Drop", "PoolChancePercent", 0,
                new ConfigDescription(
                    "其他法术来源(宝箱/精英房/转盘/重随等)抽到普通法术时替换为注魔硬币的概率(0-100)。默认0=关闭。",
                    new AcceptableValueRange<int>(0, 100)));
            SkipIfOwned = Config.Bind("Drop", "SkipIfOwned", true,
                "本局已拥有注魔硬币(背包或法杖上)时不再刷出。");
            CompoundMaterialCount = Config.Bind("Compound", "MaterialCount", 2,
                new ConfigDescription(
                    "合成台升级法术所需的相同法术数量(研究\"合成两合一\"解锁后生效)。原版=3,2=两合一,1=有就升。",
                    new AcceptableValueRange<int>(1, 5)));
            WhaleOffsetX = Config.Bind("Whale", "OffsetX", 0f,
                "鲸鱼娘相对训练场中心的水平偏移(正=右)。改完重启游戏。");
            WhaleOffsetY = Config.Bind("Whale", "OffsetY", 0f,
                "鲸鱼娘相对训练场中心的垂直偏移(正=上)。改完重启游戏。");
            WhaleScale = Config.Bind("Whale", "Scale", 2.25f,
                "鲸鱼娘体型缩放(1=默认)。改完重启游戏。");
            ResearchCostMultiplier = Config.Bind("Research", "CostMultiplier", 1f,
                new ConfigDescription(
                    "鲸鱼娘研究条目的混沌核心价格倍率。1=原价,0=全部免费,0.5=半价。改完重启游戏。",
                    new AcceptableValueRange<float>(0f, 10f)));

            ExtraDifficulty.BindConfig(Config);
            RoomLoot.BindConfig(Config);
            RoomRewardBoost.BindConfig(Config);
            ExtraDifficulty.Load();

            ResearchInjection.Prepare();

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(Patches));
            _harmony.PatchAll(typeof(CompoundPatches));
            try
            {
                // 新版游戏在同一次交换中扣料并放置产物。
                if (AccessTools.Method(typeof(PlayerMgr), "TryExchangeSpellMaterials") == null)
                    _harmony.PatchAll(typeof(CompoundSafetyPatch));
            }
            catch (Exception e)
            {
                Log.LogWarning("合成保护补丁未应用(合成功能不受影响): " + e.Message);
            }
            _harmony.PatchAll(typeof(CampBoostPatches));
            _harmony.PatchAll(typeof(ResearchInjection));
            try
            {
                _harmony.PatchAll(typeof(ReaperCompoundPatch));
            }
            catch (Exception e)
            {
                // 只影响死神的进门自动合成(保持原版三合一),其余功能不受牵连
                Log.LogWarning("死神自动合成补丁未应用(游戏版本可能已变): " + e.Message);
            }

            ExtraDifficulty.PatchAll(_harmony);
            RoomRewardBoost.PatchAll(_harmony);
            RoomLoot.SelfCheck();

            SceneManager.sceneLoaded += OnSceneLoaded;

            Log.LogInfo(string.Format(
                "{0} v{1}（游戏 1.2.74 本地适配版）已加载。训练场鲸鱼娘可按 E 对话。法术ID={2} 合成材料数={3} 追加难度={4}",
                PluginName, PluginVersion, SpellId.Value, CompoundMaterialCount.Value,
                ExtraDifficulty.SettingsSummary()));
        }

        private void Update()
        {
            NightmareMaxMapPatch.Tick();
            try
            {
                WhaleGirl.TickSpawn();
            }
            catch (Exception e)
            {
                Log.LogWarning("Update error: " + e.Message);
            }
            try
            {
                // 难度界面打开时: F8 循环切换追加档位, 方向键微调按钮位置
                ExtraDifficultyUiPatch.TickHotkeys();
            }
            catch (Exception)
            {
            }
        }

        // ---------- 开局自带遗物(贪婪种子常驻 / 选项与重选增强) ----------

        private static readonly int[] GrantRelicIds = { 49, 901, 24, 902, 38 };

        // v3.10.6 (B2): 贪婪种子每局只送一颗。结算后补丁会把它从玩家身上移除并放回遗物池,
        // 后面两次"补发"不能再塞回去, 否则就变成变相常驻了。
        // 用时间窗而不是布尔值: 开局三次补发(1.2s/4.2s/10.2s)要给初始化冲掉的情况留余地,
        // 但正常结算(远晚于 15 秒)之后绝不再补。
        private static float _greedSeedGrantAt;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // 鲸鱼娘的"是否在营地"标记: sceneLoaded 事件里更新一次,
            // 替代 TickSpawn 每帧查询场景名(那个查询每帧分配字符串, 是 GC 掉帧源)
            WhaleGirl.OnSceneChanged(scene.name);
            // 难度界面的按钮是克隆出来的, 换场景后原实例已销毁, 清掉缓存避免指向野对象
            ExtraDifficultyUiPatch.ResetCache();
            // 进一次战斗场景 = 开一局, 诅咒计数与"上次章节"必须归零
            ExtraDifficulty.ResetRunState();

            if (scene.name == "Camp" || scene.name == "MainMenu" || scene.name == "Entry" || scene.name == "Init")
            {
                return;
            }
            _greedSeedGrantAt = 0f; // 新的一局, 允许再送一颗
            StopAllCoroutines();
            StartCoroutine(GrantRelicsIE());
        }

        private IEnumerator GrantRelicsIE()
        {
            // 等玩家数据与房间都就绪(战斗初始化完成,避免发到即将被重置的旧实例上)
            float deadline = Time.time + 30f;
            while (Time.time < deadline
                && (PlayerMgr.Inst == null || PlayerMgr.Inst.BaData == null || PlayerMgr.Inst.ItemCtrller == null
                    || LevelMgr.Inst == null || LevelMgr.Inst.CurrentRoomCtrller == null))
            {
                yield return null;
            }
            if (PlayerMgr.Inst == null || PlayerMgr.Inst.BaData == null || PlayerMgr.Inst.ItemCtrller == null)
            {
                yield break;
            }
            if (SceneManager.GetActiveScene().name == "Camp")
            {
                yield break;
            }

            // 每局打一行, 用来回答"噩梦5/6 规则是不是失效了"这类反馈(玩家发日志就能定性)
            Log.LogInfo(string.Format("本局难度: {0} | 追加档位生效={1} | 场景={2}",
                ExtraDifficulty.TierName, ExtraDifficulty.Active, SceneManager.GetActiveScene().name));

            yield return new WaitForSeconds(1.2f);
            GrantAll();
            yield return new WaitForSeconds(3f);
            GrantAll(); // 补发,防止初始化流程晚到把数据重置
            yield return new WaitForSeconds(6f);
            GrantAll();
        }

        private void GrantAll()
        {
            for (int i = 0; i < GrantRelicIds.Length; i++)
            {
                GrantTopUp(GrantRelicIds[i]);
            }
            // 贪婪种子充能强制从零开始
            List<RelicConfig> relicCfgs = PlayerMgr.Inst.BaData.relicCfgs;
            for (int i = 0; i < relicCfgs.Count; i++)
            {
                if (relicCfgs[i] != null && relicCfgs[i].id == 49)
                {
                    relicCfgs[i].intTimer = 0;
                    break;
                }
            }
        }

        /// <summary>把指定遗物补到当前研究所需的等级(已达到则跳过,可重复调用)。</summary>
        private void GrantTopUp(int relicId)
        {
            try
            {
                int target = WhaleMod.GetGrantLevel(relicId);
                if (target <= 0)
                {
                    return;
                }
                if (relicId == 49 && _greedSeedGrantAt > 0f && Time.time - _greedSeedGrantAt > 15f)
                {
                    return; // 本局已送过一颗; 用掉后会被回收进池, 不能靠"身上没有"来判断
                }
                int current = 0;
                List<RelicConfig> relicCfgs = PlayerMgr.Inst.BaData.relicCfgs;
                for (int i = 0; i < relicCfgs.Count; i++)
                {
                    if (relicCfgs[i] != null && relicCfgs[i].id == relicId)
                    {
                        current = relicCfgs[i].level;
                        break;
                    }
                }
                for (int i = current; i < target; i++)
                {
                    PlayerMgr.Inst.ItemCtrller.RelicAdd(relicId, addGallery: false, fromLoadSave: true);
                }
                if (target > current)
                {
                    Log.LogInfo("鲸鱼娘开局祝福:遗物 " + relicId + " 已带到等级 " + target);
                    if (relicId == 49)
                    {
                        // 只有"真的发出去"才记账: 后续补发时身上已有 -> target==current, 不重复计时
                        _greedSeedGrantAt = Time.time;
                        // 送出去的那颗从池子里拿掉, 免得同一局又自然掉一颗(用掉后会由补丁放回池)
                        try
                        {
                            PlayerMgr.Inst.BaData.TryRemoveRelicFromPool(49);
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.LogWarning("开局遗物发放失败 " + relicId + ": " + e.Message);
            }
        }
    }

    [HarmonyPatch]
    public static class Patches
    {
        // 注魔硬币整个家族只有 10201 一张卡,没有升级变体
        private const int FamilyMin = 10201;
        private const int FamilyMax = 10209;

        private static int CoinId => EnchantingCoinPlugin.SpellId != null ? EnchantingCoinPlugin.SpellId.Value : FamilyMin;

        /// <summary>关卡法术奖励(Spell/精英/无尽)生成后,按概率把一个法术选项换成注魔硬币。</summary>
        [HarmonyPatch(typeof(OutputMgr_Dots), nameof(OutputMgr_Dots.GetLevelReward))]
        [HarmonyPostfix]
        public static void LevelRewardPostfix(LevelRewardType type, ref System.Collections.Generic.List<ItemInfo> __result)
        {
            try
            {
                if (!WhaleMod.FeatureOn(WhaleMod.RIdCoin))
                {
                    return;
                }
                if (type != LevelRewardType.Spell && type != LevelRewardType.Elite && type != LevelRewardType.EndlessSpell)
                {
                    return;
                }
                var list = __result;
                if (list == null || list.Count == 0)
                {
                    return;
                }

                // 只替换法术类型的选项;首个教学奖励(固定 30131/30071)不动
                var spellIndexes = new System.Collections.Generic.List<int>();
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].type != ItemType.Spell)
                    {
                        continue;
                    }
                    if (list[i].id == 30131 || list[i].id == 30071)
                    {
                        return;
                    }
                    if (IsCoin(list[i].id))
                    {
                        return; // 选项里已经有注魔硬币
                    }
                    spellIndexes.Add(i);
                }
                if (spellIndexes.Count == 0)
                {
                    return;
                }
                if (EnchantingCoinPlugin.SkipIfOwned.Value && PlayerOwnsCoin())
                {
                    return;
                }
                if (UnityEngine.Random.Range(0, 100) >= EnchantingCoinPlugin.RewardChancePercent.Value)
                {
                    return;
                }

                int index = spellIndexes[UnityEngine.Random.Range(0, spellIndexes.Count)];
                list[index] = new ItemInfo(ItemType.Spell, CoinId);
                EnchantingCoinPlugin.Log.LogInfo(string.Format(
                    "法术奖励已注入注魔硬币(选项 {0}/{1})", index + 1, list.Count));
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("LevelReward patch error: " + e.Message);
            }
        }

        /// <summary>宝箱/精英房/转盘/重随等走 GetSpellFromPool 的普通法术抽取,按小概率替换。</summary>
        [HarmonyPatch(typeof(BattleData), nameof(BattleData.GetSpellFromPool))]
        [HarmonyPostfix]
        public static void SpellPoolPostfix(int level, ItemDropType dropType, int exceptID, ref int __result)
        {
            try
            {
                if (!WhaleMod.FeatureOn(WhaleMod.RIdCoin))
                {
                    return;
                }
                if (dropType != ItemDropType.Common || level != 1)
                {
                    return;
                }
                if (__result == CoinId || exceptID == CoinId)
                {
                    return;
                }
                if (EnchantingCoinPlugin.SkipIfOwned.Value && PlayerOwnsCoin())
                {
                    return;
                }
                if (UnityEngine.Random.Range(0, 100) >= EnchantingCoinPlugin.PoolChancePercent.Value)
                {
                    return;
                }

                __result = CoinId;
                EnchantingCoinPlugin.Log.LogInfo("法术池抽取已替换为注魔硬币");
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("SpellPool patch error: " + e.Message);
            }
        }

        private static bool IsCoin(int id)
        {
            return id >= FamilyMin && id <= FamilyMax;
        }

        private static bool PlayerOwnsCoin()
        {
            PlayerMgr player = PlayerMgr.Inst;
            if (player == null)
            {
                return false;
            }

            BattleData ba = player.BaData;
            if (ba != null && ba.bagSpellDatas != null)
            {
                var e = ba.bagSpellDatas.GetEnumerator();
                while (e.MoveNext())
                {
                    SlotData slot = e.Current;
                    if (slot != null && IsCoin(slot.id))
                    {
                        return true;
                    }
                }
            }

            if (player.Wands != null)
            {
                foreach (Wand wand in player.Wands)
                {
                    WandConfig cfg = (wand != null) ? wand.WandCfg : null;
                    if (cfg == null)
                    {
                        continue;
                    }
                    if (HasCoin(cfg.normalSlots) || HasCoin(cfg.postSlots))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool HasCoin(SlotData[] slots)
        {
            if (slots == null)
            {
                return false;
            }
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != null && IsCoin(slots[i].id))
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>
    /// 合成数量改 N 合一:合成台(UICompound)的数量常量替换为对 GetCompoundMaterialCount
    /// 的动态调用,研究"合成两合一"启用/停用实时生效。
    /// 死神(遗物 934)进门自动合成是另一份实现,见文件末尾 ReaperCompoundPatch。
    /// </summary>
    public static class CompoundPatches
    {
        internal static readonly System.Reflection.MethodInfo CountGetter =
            typeof(CompoundPatches).GetMethod("GetCompoundMaterialCount", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);

        /// <summary>合成台材料数(研究开关实时生效)。</summary>
        public static int GetCompoundMaterialCount()
        {
            return WhaleMod.FeatureOn(WhaleMod.RIdCompound) ? EnchantingCoinPlugin.CompoundMaterialCount.Value : 3;
        }

        [HarmonyTranspiler]
        [HarmonyPatch(typeof(UICompound), "_Compound")]
        [HarmonyPatch(typeof(UICompound), "UpdateInfo")]
        [HarmonyPatch(typeof(UICompound), "UpdateGeneralMaterialBoardState")]
        public static System.Collections.Generic.IEnumerable<HarmonyLib.CodeInstruction> MaterialCountTranspiler(
            System.Collections.Generic.IEnumerable<HarmonyLib.CodeInstruction> instructions, System.Reflection.MethodBase method)
        {
            if (CountGetter == null)
            {
                EnchantingCoinPlugin.Log.LogWarning("未找到 GetCompoundMaterialCount,合成材料数保持原版");
                return instructions;
            }

            var codes = new System.Collections.Generic.List<HarmonyLib.CodeInstruction>(instructions);
            int replaced = 0;
            var spellLevel = AccessTools.Method(typeof(SpellId), nameof(SpellId.Level), new[] { typeof(int) });
            for (int i = 0; i < codes.Count - 1; i++)
            {
                if (codes[i].opcode != System.Reflection.Emit.OpCodes.Ldc_I4_3)
                {
                    continue;
                }
                var next = codes[i + 1].opcode;
                // 新版成就判定的两个常量表示法术等级，不能随材料数量变化。
                if (method.Name == "_Compound" && i > 0 &&
                    (codes[i - 1].opcode == OpCodes.Ldloc_0 || codes[i - 1].Calls(spellLevel)))
                    continue;
                bool isCountLogic = next == System.Reflection.Emit.OpCodes.Bge || next == System.Reflection.Emit.OpCodes.Bge_S
                    || next == System.Reflection.Emit.OpCodes.Blt || next == System.Reflection.Emit.OpCodes.Blt_S
                    || next == System.Reflection.Emit.OpCodes.Ldarg_0
                    || (i + 2 < codes.Count && codes[i + 1].IsLdloc() && codes[i + 2].opcode == OpCodes.Sub);
                if (!isCountLogic)
                {
                    continue;
                }
                codes[i].opcode = System.Reflection.Emit.OpCodes.Call;
                codes[i].operand = CountGetter;
                replaced++;
            }
            EnchantingCoinPlugin.Log.LogInfo(string.Format(
                "合成材料数补丁已应用:{0} 替换 {1} 处常量为动态取值", method.Name, replaced));
            return codes;
        }
    }

    /// <summary>
    /// 死神在 1.2.74 中按相同法术的数量计算合成次数，再逐组调用游戏的交换方法。
    /// 批次数量和扣料清单共用合成台的材料数量。
    /// </summary>
    public static class ReaperCompoundPatch
    {
        [HarmonyTranspiler]
        [HarmonyPatch(typeof(Relic_Reaper), "CompoundSpell")]
        public static IEnumerable<CodeInstruction> ReaperCompoundTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            var groupSize = new List<int>();
            var materialList = new List<int>();
            for (int i = 1; i + 1 < codes.Count; i++)
            {
                if (codes[i].opcode != OpCodes.Ldc_I4_3)
                    continue;
                if (codes[i + 1].opcode == OpCodes.Div &&
                    codes[i - 1].operand is System.Reflection.MethodInfo count && count.Name == "Count" &&
                    count.DeclaringType == typeof(System.Linq.Enumerable))
                    groupSize.Add(i);
                if (IsThreeMaterialArray(codes, i))
                    materialList.Add(i);
            }
            if (groupSize.Count != 1 || materialList.Count != 1)
            {
                EnchantingCoinPlugin.Log.LogWarning("无法同时确认死神的合成次数和扣料清单，暂用游戏默认数量");
                return codes;
            }

            var countInstruction = codes[groupSize[0]];
            countInstruction.opcode = OpCodes.Call;
            countInstruction.operand = CompoundPatches.CountGetter;
            int start = materialList[0];
            var spellId = codes[start + 4];
            codes[start].opcode = spellId.opcode;
            codes[start].operand = spellId.operand;
            codes[start + 1].opcode = OpCodes.Call;
            codes[start + 1].operand = CompoundPatches.CountGetter;
            codes[start + 2].opcode = OpCodes.Call;
            codes[start + 2].operand = AccessTools.Method(typeof(ReaperCompoundPatch), nameof(BuildMaterialIds));
            for (int i = start + 3; i < start + 14; i++)
            {
                codes[i].opcode = OpCodes.Nop;
                codes[i].operand = null;
            }

            EnchantingCoinPlugin.Log.LogInfo("死神自动合成已同步，合成次数和扣料清单均按研究设置");
            return codes;
        }

        private static bool IsThreeMaterialArray(List<CodeInstruction> codes, int start)
        {
            if (start + 13 >= codes.Count || codes[start + 1].opcode != OpCodes.Newarr ||
                !Equals(codes[start + 1].operand, typeof(int)))
                return false;

            var spellId = codes[start + 4];
            if (spellId.opcode != OpCodes.Ldloc && spellId.opcode != OpCodes.Ldloc_S)
                return false;

            var indices = new[] { OpCodes.Ldc_I4_0, OpCodes.Ldc_I4_1, OpCodes.Ldc_I4_2 };
            for (int i = 0; i < indices.Length; i++)
            {
                int entry = start + 2 + i * 4;
                if (codes[entry].opcode != OpCodes.Dup || codes[entry + 1].opcode != indices[i] ||
                    codes[entry + 2].opcode != spellId.opcode || !Equals(codes[entry + 2].operand, spellId.operand) ||
                    codes[entry + 3].opcode != OpCodes.Stelem_I4)
                    return false;
            }
            return true;
        }

        internal static int[] BuildMaterialIds(int spellId, int count)
        {
            var ids = new int[count];
            for (int i = 0; i < ids.Length; i++)
                ids[i] = spellId;
            return ids;
        }
    }

    /// <summary>
    /// 合成保护(B4)。玩家反馈"合成稀有+时物品消失, 涉及两个原胚"。
    /// 原版 _Compound 的收尾是: 材料先扣 -> 产物优先塞进腾出的格子 -> 塞不下就 SpellPick
    /// (SpellPick 会把背包最后一个挤到地上), 也就是原版永远有去处。
    /// 我们做的只是兜底: 合成结束后如果"材料变少了、产物却没多出来", 说明产物在某个环节
    /// 掉了, 就按原版规则把它放到玩家脚下, 保证不会凭空消失, 同时打一条日志方便定位。
    /// 2合1 本身不动, 不影响正常合成的结果。
    /// </summary>
    [HarmonyPatch]
    public static class CompoundSafetyPatch
    {
        private static int _resultId;
        private static int _beforeMaterial;
        private static int _beforeResult;

        [HarmonyPrefix]
        [HarmonyPatch(typeof(UICompound), "_Compound")]
        public static void Prefix(UICompound __instance)
        {
            _resultId = 0;
            _beforeMaterial = 0;
            _beforeResult = 0;
            try
            {
                UIReroll_Spell sel = __instance.SelectedUIRS;
                if (sel == null)
                {
                    return;
                }
                _resultId = sel.SpellID + 1;
                _beforeMaterial = CountSpell(sel.SpellID);
                _beforeResult = CountSpell(_resultId);
            }
            catch (Exception)
            {
                _resultId = 0;
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UICompound), "_Compound")]
        public static void Postfix()
        {
            try
            {
                if (_resultId <= 1 || PlayerMgr.Inst == null || PlayerMgr.Inst.BaData == null)
                {
                    return;
                }
                int afterMaterial = CountSpell(_resultId - 1);
                int afterResult = CountSpell(_resultId);
                if (afterMaterial < _beforeMaterial && afterResult <= _beforeResult)
                {
                    PlayerMgr.Inst.SpawnSpellToGround(new SlotData(_resultId));
                    EnchantingCoinPlugin.Log.LogWarning(string.Format(
                        "合成保护: 材料 {0} 从 {1} 减到 {2}, 产物 {3} 却没有入手, 已按原版规则掉在玩家脚下",
                        _resultId - 1, _beforeMaterial, afterMaterial, _resultId));
                }
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("合成保护异常: " + e.Message);
            }
        }

        /// <summary>统计某个法术 id 在背包 + 所有法杖槽位里的数量。</summary>
        private static int CountSpell(int id)
        {
            int n = 0;
            if (PlayerMgr.Inst == null || PlayerMgr.Inst.BaData == null)
            {
                return 0;
            }
            List<SlotData> bag = PlayerMgr.Inst.BaData.bagSpellDatas;
            if (bag != null)
            {
                for (int i = 0; i < bag.Count; i++)
                {
                    if (bag[i] != null && bag[i].id == id)
                    {
                        n++;
                    }
                }
            }
            List<Wand> wands = PlayerMgr.Inst.Wands;
            for (int w = 0; w < wands.Count; w++)
            {
                WandConfig cfg = (wands[w] != null) ? wands[w].WandCfg : null;
                if (cfg == null)
                {
                    continue;
                }
                n += CountSlots(cfg.normalSlots, id);
                n += CountSlots(cfg.postSlots, id);
            }
            return n;
        }

        private static int CountSlots(SlotData[] slots, int id)
        {
            if (slots == null)
            {
                return 0;
            }
            int n = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != null && slots[i].id == id)
                {
                    n++;
                }
            }
            return n;
        }
    }
}
