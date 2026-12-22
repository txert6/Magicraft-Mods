using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Configuration;
using HarmonyLib;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EnchantingCoinDrop
{
    /// <summary>单个档位的一组可调参数。</summary>
    internal sealed class TierConfig
    {
        internal int Tier;
        internal ConfigEntry<float> HpScale;
        internal ConfigEntry<float> Damage;
        internal ConfigEntry<int> MonsterCount;
        // v3.10.6: 金币收益倍率已移除(见 ExtraDifficulty.DropText 注释), 字段保留为空只为兼容旧配置不报错。
        internal ConfigEntry<float> Drop;
        internal ConfigEntry<float> MoveSpeed;
        internal ConfigEntry<float> Heal;
        internal ConfigEntry<float> ShopPrice;
        internal ConfigEntry<float> MaxHp;
        internal ConfigEntry<int> StartCurses;
        internal ConfigEntry<int> CursesPerChapter;
        internal ConfigEntry<int> CursesPerRoom;
        internal ConfigEntry<int> MaxCurses;

        internal string Section { get { return "Difficulty" + (Tier + 3); } }
        internal string Name { get { return "噩梦" + (Tier + 3); } }
    }

    /// <summary>
    /// 噩梦4 / 噩梦5 / 噩梦6 / 噩梦MAX —— 在原版 6 档难度之后追加。
    ///
    /// 设计约束: DifficultyType 是游戏编译期枚举, Mod 无法在运行时扩展,
    /// 所以这里走"底层映射"方案:
    ///   - selectedDifficulty 仍然写 Nightmare3, 原版那 30 多处难度分支(隐藏Boss/
    ///     掉落满档/反作弊)全部自动继承, 零改动、零风险;
    ///   - 追加档位由本类的 Tier 字段表示, 噩梦MAX 以噩梦6配置为基准。
    ///
    /// 三档的递进(v3.10.12 数值):
    ///   噩梦4: 血量+10~20% 受伤×1.25 怪物×4 移速+8% 治疗-10% 生命-10% 商店+30% 开局1诅咒
    ///   噩梦5: 在 4 的基础上 血量+14~27% 怪物×6 每章再 +1 诅咒
    ///   噩梦6: 在 5 的基础上 血量+17~34% 受伤×1.45 每过 1 个房间再 +1 诅咒(总数封顶 12)
    ///
    /// 收益侧: 普通小怪靠"数量翻倍"自然获得收益, 不再额外乘金币;
    /// 精英/Boss 数量没变, 所以单独给它们掉落补偿(DropMultiplier)。
    /// </summary>
    internal static class ExtraDifficulty
    {
        /// <summary>当前选中的档位。0=原版噩梦3, 1=噩梦4, 2=噩梦5, 3=噩梦6, 4=噩梦MAX。</summary>
        internal static int Tier;

        private const string PrefKey = "yun.magicraft.extradifficulty";
        internal const int TierOff = 0;
        private const int TierNightmare6 = 3;
        internal const int TierMax = 4;
        internal const int NightmareMaxEnemyMultiplier = 3;
        private const int DefaultFirstEliteLevel = 6;

        /// <summary>下标 = Tier, [0] 不用。</summary>
        private static readonly TierConfig[] _cfg = new TierConfig[TierNightmare6 + 1];

        internal static ConfigEntry<bool> AlwaysShow;
        internal static ConfigEntry<bool> CurseCapEnabled;
        internal static ConfigEntry<int> CurseHardMax;

        /// <summary>
        /// 药水吃掉落倍率的强度。只改"复制比例", 不新增实体、不改掉落池:
        ///   1   = 与资源同倍率(默认, 噩梦6 宝箱药水 ×2.0)
        ///   0.5 = 只吃一半增益(噩梦6 时 ×1.5)
        ///   0   = 完全不复制药水(等同 v3.10.8 行为)
        /// </summary>
        internal static ConfigEntry<float> PotionScale;

        private static ConfigEntry<int> _configVersion;

        /// <summary>
        /// 第 1~5 章"额外"血量倍数(叠在原版噩梦3 之上)。
        /// 原版噩梦3 = 1.20/1.40/1.60/1.80/2.00,
        /// 本表 × 之 = 1.32/1.59/1.86/2.13/2.40, 即按原版曲线(斜率每档+0.07)同宽外推。
        /// 噩梦5/6 用 HpScale 再放大这段增量。
        /// </summary>
        private static readonly float[] HpExtraByChapter = { 1.100f, 1.136f, 1.163f, 1.183f, 1.200f };

        // ---- 三档默认值(下标 = Tier) ----
        private static readonly float[] DefHpScale = { 0f, 1.00f, 1.35f, 1.70f };
        private static readonly float[] DefDamage = { 0f, 1.25f, 1.35f, 1.45f };
        private static readonly int[] DefMonster = { 0, 4, 6, 6 };
        private static readonly float[] DefMove = { 0f, 1.08f, 1.12f, 1.16f };
        private static readonly float[] DefHeal = { 0f, 0.90f, 0.80f, 0.70f };
        private static readonly float[] DefShop = { 0f, 1.30f, 1.40f, 1.50f };
        private static readonly float[] DefMaxHp = { 0f, 0.90f, 0.85f, 0.80f };
        private static readonly float[] DefDrop = { 0f, 1.50f, 1.75f, 2.00f };
        private static readonly int[] DefStartCurse = { 0, 1, 1, 1 };
        private static readonly int[] DefPerChapter = { 0, 0, 1, 1 };
        private static readonly int[] DefPerRoom = { 0, 0, 0, 1 };
        private static readonly int[] DefMaxCurse = { 0, 12, 12, 12 };

        internal static void BindConfig(ConfigFile config)
        {
            for (int t = 1; t <= TierNightmare6; t++)
            {
                TierConfig c = new TierConfig();
                c.Tier = t;
                string sec = c.Section;
                string nm = c.Name;

                c.HpScale = config.Bind(sec, "HpScale", DefHpScale[t],
                    new ConfigDescription(
                        nm + " 的额外血量强度(1=设计值,0=不加血量,1.5=设计值的1.5倍)。",
                        new AcceptableValueRange<float>(0f, 3f)));
                c.Damage = config.Bind(sec, "DamageMultiplier", DefDamage[t],
                    new ConfigDescription(
                        nm + " 中玩家受到伤害的倍率(原版全难度都是 1.0)。建议不超过 2.0。",
                        new AcceptableValueRange<float>(1f, 3f)));
                c.MonsterCount = config.Bind(sec, "MonsterCount", DefMonster[t],
                    new ConfigDescription(
                        nm + " 每个刷怪点生成的数量(1=原版,2=双倍,3~6=再追加;精英/Boss 不翻倍)。上限 6。",
                        new AcceptableValueRange<int>(1, 6)));
                c.MoveSpeed = config.Bind(sec, "MoveSpeedMultiplier", DefMove[t],
                    new ConfigDescription(
                        nm + " 敌人移动速度倍率(1=原版)。",
                        new AcceptableValueRange<float>(1f, 1.5f)));
                c.Heal = config.Bind(sec, "HealMultiplier", DefHeal[t],
                    new ConfigDescription(
                        nm + " 玩家受到的治疗量倍率(药水/泉水/队友回血,1=原版)。",
                        new AcceptableValueRange<float>(0.1f, 1f)));
                c.ShopPrice = config.Bind(sec, "ShopPriceMultiplier", DefShop[t],
                    new ConfigDescription(
                        nm + " 商店售价倍率(1=原版;显示价与实际扣费同步变化)。",
                        new AcceptableValueRange<float>(1f, 3f)));
                c.MaxHp = config.Bind(sec, "MaxHpMultiplier", DefMaxHp[t],
                    new ConfigDescription(
                        nm + " 玩家最大生命倍率(1=原版,0.9=少 10%)。",
                        new AcceptableValueRange<float>(0.3f, 1f)));
                c.Drop = config.Bind(sec, "DropMultiplier", DefDrop[t],
                    new ConfigDescription(
                        nm + " 精英/Boss/宝箱/终点房 的资源掉落倍率(这些数量没变, 单独补偿)。",
                        new AcceptableValueRange<float>(1f, 3f)));
                c.StartCurses = config.Bind(sec, "StartCurses", DefStartCurse[t],
                    new ConfigDescription(
                        nm + " 开局额外附加的诅咒数量。",
                        new AcceptableValueRange<int>(0, 6)));
                c.CursesPerChapter = config.Bind(sec, "CursesPerChapter", DefPerChapter[t],
                    new ConfigDescription(
                        nm + " 每进入新章节追加的诅咒数量(第1章算开局, 不重复计)。",
                        new AcceptableValueRange<int>(0, 3)));
                c.CursesPerRoom = config.Bind(sec, "CursesPerRoom", DefPerRoom[t],
                    new ConfigDescription(
                        nm + " 每 N 个房间追加 1 个诅咒(0=关;1=每房间)。",
                        new AcceptableValueRange<int>(0, 5)));
                c.MaxCurses = config.Bind(sec, "MaxCurses", DefMaxCurse[t],
                    new ConfigDescription(
                        nm + " 这一局由 Mod 追加的诅咒总数上限(防止后期不可玩)。",
                        new AcceptableValueRange<int>(0, 30)));

                _cfg[t] = c;
            }

            AlwaysShow = config.Bind("Difficulty4", "AlwaysShow", false,
                "调试用: true=不管有没有通关噩梦3 都显示追加档位的按钮(方便先试手感)。正式游玩建议改回 false。");

            PotionScale = config.Bind("Loot", "PotionScale", 0.3f,
                new ConfigDescription(
                    "药水吃「精英/Boss/宝箱/终点掉落倍率(DropMultiplier)」的强度。"
                    + "0.3=默认(v3.10.11: 一局药水约压到 2~3 瓶); "
                    + "1=与资源同倍率(噩梦4/5/6 药水 ×1.5/1.75/2.0); "
                    + "0=完全不复制药水(等同 v3.10.8)。"
                    + "只改复制比例, 不新增实体、不改掉落池、不影响药水池抽取概率。",
                    new AcceptableValueRange<float>(0f, 3f)));

            CurseCapEnabled = config.Bind("General", "CurseCapEnabled", true,
                "诅咒上限开关。true=按各档的 MaxCurses 封顶(推荐); "
                + "false=不封顶, 完全按\"开局/每章/每房间\"的规则一直发, "
                + "只受 CurseHardMax 这个安全阀限制(防止后期彻底不可玩)。");

            CurseHardMax = config.Bind("General", "CurseHardMax", 40,
                new ConfigDescription(
                    "关闭 CurseCapEnabled 后仍然生效的安全硬顶(整局由 Mod 追加的诅咒总数)。"
                    + "别设得太高: 原版 15 个诅咒会解 Steam 成就, 本 Mod 已内置拦截, 但诅咒过多会让后期极难。",
                    new AcceptableValueRange<int>(12, 60)));

            _configVersion = config.Bind("General", "ConfigVersion", 0,
                "内部用: 配置迁移版本, 请勿修改。");

            // v3.10.6: 金币收益倍率整体移除 —— 它挂在 PlayerMgr.ChangeCoin(钱包), 而注魔硬币
            // 的消耗走 ChangeCoin(负数) 不被缩放、回收走 ChangeCoin(正数) 被放大, 一打一捡
            // 净赚 15%~45%, 和淘金者套装叠起来就是指数爆炸(B1)。经济收益改由掉落倍率承担。
            if (_configVersion.Value < 3)
            {
                for (int t = 1; t <= TierNightmare6; t++)
                {
                    if (_cfg[t].Drop != null && Mathf.Abs(_cfg[t].Drop.Value - 1.5f) < 0.001f)
                    {
                        _cfg[t].Drop.Value = DefDrop[t];
                    }
                }
                _configVersion.Value = 3;
                try
                {
                    config.Save();
                }
                catch (Exception)
                {
                }
            }
        }

        internal static void Load()
        {
            try
            {
                Tier = PlayerPrefs.GetInt(PrefKey, TierOff);
                if (Tier < TierOff || Tier > TierMax)
                {
                    Tier = TierOff;
                }
            }
            catch (Exception)
            {
                Tier = TierOff;
            }
        }

        internal static void Save()
        {
            try
            {
                PlayerPrefs.SetInt(PrefKey, Tier);
                PlayerPrefs.Save();
            }
            catch (Exception)
            {
            }
        }

        internal static void ResetRunState()
        {
            ExtraCurse.ResetRun();
            RoomLoot.ResetRun();
        }

        /// <summary>
        /// 逐个类打补丁并单独 try/catch: 任何一块因为游戏更新失效,
        /// 都只丢该块功能(比如只掉伤害倍率), 不会让整个 Mod 起不来。
        /// </summary>
        internal static void PatchAll(Harmony harmony)
        {
            bool rankProtected = TryPatch(harmony, typeof(ExtraDifficultyRankPatch), "排行榜拦截");
            if (!rankProtected)
            {
                Tier = TierOff;
                EnchantingCoinPlugin.Log.LogWarning("追加难度已停用：当前无法拦截主线排行榜上传。");
            }

            TryPatch(harmony, typeof(ExtraDifficultyHpPatch), "怪物血量");
            TryPatch(harmony, typeof(ExtraDifficultyDamagePatch), "玩家受伤");
            TryPatch(harmony, typeof(ExtraDifficultyMonsterPatch), "怪物数量");
            TryPatch(harmony, typeof(NightmareMaxEnemyHpPatch), "噩梦MAX 实体怪物血量");
            TryPatch(harmony, typeof(NightmareMaxHybridHpPatch), "噩梦MAX 混合怪物血量");
            TryPatch(harmony, typeof(NightmareMaxHybridCountPatch), "噩梦MAX 混合怪物数量");
            TryPatch(harmony, typeof(NightmareMaxGrassPatch), "噩梦MAX 初始房草丛遗物");
            TryPatch(harmony, typeof(NightmareMaxMiniBossPatch), "噩梦MAX 小首领血色遗物房");
            TryPatch(harmony, typeof(ExtraDifficultyDropPatch), "掉落物");
            TryPatch(harmony, typeof(ExtraDifficultyShopPatch), "商店价格");
            TryPatch(harmony, typeof(ExtraDifficultyMaxHpPatch), "玩家最大生命");
            TryPatch(harmony, typeof(ExtraDifficultyHealPatch), "治疗量");
            TryPatch(harmony, typeof(ExtraDifficultyCursePatch), "诅咒");
            TryPatch(harmony, typeof(ExtraDifficultyAchievementPatch), "诅咒成就拦截");
            TryPatch(harmony, typeof(RoomLootPatch), "房间杂物掉落");
            TryPatch(harmony, typeof(RoomLootT0Patch), "房间杂物掉落(主题0改物品)");
            TryPatch(harmony, typeof(RoomLootBreakPatch), "房间杂物彩蛋(打碎时)");
            TryPatch(harmony, typeof(RoomLootDotsPatch), "房间杂物掉落(DOTS)");
            TryPatch(harmony, typeof(EggSoundPatch), "杂物彩蛋音效");
            TryPatch(harmony, typeof(GameClearPatch), "通关检测(彩蛋运势)");
            if (rankProtected)
            {
                TryPatch(harmony, typeof(ExtraDifficultyUiPatch), "难度界面按钮");
                TryPatch(harmony, typeof(NightmareMaxMapPatch), "噩梦MAX 卷轴地图与开战过场");
            }
        }

        private static bool TryPatch(Harmony harmony, Type type, string label)
        {
            try
            {
                harmony.PatchAll(type);
                EnchantingCoinPlugin.Log.LogInfo("追加难度补丁已应用: " + label);
                return true;
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning(
                    string.Format("追加难度的「{0}」补丁未应用(游戏版本可能已变), 该功能保持原版: {1}", label, e.Message));
                return false;
            }
        }

        internal static TierConfig Cur
        {
            get { return (Tier >= 1 && Tier <= TierMax) ? _cfg[Math.Min(Tier, TierNightmare6)] : null; }
        }

        internal static bool IsEnabled { get { return Cur != null; } }

        internal static string TierName
        {
            get { return IsEnabled ? TierLabel(Tier) : "原版噩梦3"; }
        }

        internal static string TierLabel(int tier)
        {
            return tier == TierMax ? "噩梦MAX" : "噩梦" + (tier + 3);
        }

        /// <summary>是否处于"追加档位这一局"(不看场景,供排行榜拦截等结算期判断使用)。</summary>
        internal static bool IsModRun
        {
            get
            {
                if (!IsEnabled)
                {
                    return false;
                }
                try
                {
                    if (GameMgr.InEndlessMode)
                    {
                        return false;
                    }
                    WorldData wd = DataMgr.selectedWorldData;
                    return wd != null && wd.selectedDifficulty == DifficultyType.Nightmare3;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>数值补丁是否生效: 必须是追加档位, 且在战斗场景(排除营地训练场与难度选择界面)。</summary>
        internal static bool Active
        {
            get
            {
                if (!IsModRun)
                {
                    return false;
                }
                try
                {
                    return SceneManager.GetActiveScene().name == "Battle";
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        internal static bool IsNightmareMax { get { return Tier == TierMax && Active; } }

        internal static bool UseMaxEnemyStats => EnemyMultiplier > 1 && Active;

        private static int EnemyMultiplier
        {
            get
            {
                if (Tier != TierMax)
                    return 1;

                var run = DataMgr.selectedWorldData?.battleData11;
                if (run?.currentStage == 1 && run.currentRewardType != LevelRewardType.Elite &&
                    run.currentRewardType != LevelRewardType.Boss)
                {
                    // 游戏在 stageLevelsCount[0] 层安排第一章小首领。读现有进度即可恢复难度。
                    int[] stageLengths = BattleMgr.Inst?.stageLevelsCount;
                    int eliteLevel = stageLengths != null && stageLengths.Length > 0 && stageLengths[0] > 0
                        ? stageLengths[0] : DefaultFirstEliteLevel;
                    if (run.currentLevel < eliteLevel)
                        return 1;
                }
                return NightmareMaxEnemyMultiplier;
            }
        }

        private static float HpFactor(int chapterIndex, float scale)
        {
            return (1f + (HpExtraByChapter[chapterIndex] - 1f) * Mathf.Max(0f, scale)) * EnemyMultiplier;
        }

        /// <summary>叠加在原版噩梦3血量之上的额外倍数(按章节)。</summary>
        internal static float HpMul
        {
            get
            {
                TierConfig c = Cur;
                if (c == null)
                {
                    return 1f;
                }
                try
                {
                    WorldData wd = DataMgr.selectedWorldData;
                    if (wd == null || wd.battleData11 == null)
                    {
                        return EnemyMultiplier;
                    }
                    int chapter = Mathf.Clamp((wd.battleData11.currentStage + 1) / 2, 1, 5);
                    return HpFactor(chapter - 1, c.HpScale.Value);
                }
                catch (Exception)
                {
                    return EnemyMultiplier;
                }
            }
        }

        internal static float DamageMul { get { TierConfig c = Cur; return (c != null) ? c.Damage.Value : 1f; } }
        internal static float DropMul { get { TierConfig c = Cur; return (c != null) ? c.Drop.Value : 1f; } }
        internal static float MoveMul { get { TierConfig c = Cur; return (c != null) ? c.MoveSpeed.Value : 1f; } }
        internal static float HealMul { get { TierConfig c = Cur; return (c != null) ? c.Heal.Value : 1f; } }
        internal static float ShopMul { get { TierConfig c = Cur; return (c != null) ? c.ShopPrice.Value : 1f; } }
        internal static float MaxHpMul { get { TierConfig c = Cur; return (c != null) ? c.MaxHp.Value : 1f; } }

        internal static int BaseMonsterCount
        {
            get { return Cur == null ? 1 : Mathf.Clamp(Cur.MonsterCount.Value, 1, 6); }
        }

        internal static int MonsterMul { get { return BaseMonsterCount * EnemyMultiplier; } }

        internal static int ExtraMonsterCount(bool isDoubleEnemy)
        {
            int originalCount = isDoubleEnemy ? 2 : 1;
            int nightmareCount = Math.Max(BaseMonsterCount, originalCount);
            return nightmareCount * EnemyMultiplier - originalCount;
        }
        internal static int StartCurses { get { TierConfig c = Cur; return (c != null) ? Mathf.Max(0, c.StartCurses.Value) : 0; } }
        internal static int CursePerChapter { get { TierConfig c = Cur; return (c != null) ? Mathf.Max(0, c.CursesPerChapter.Value) : 0; } }
        internal static int CursePerRoom { get { TierConfig c = Cur; return (c != null) ? Mathf.Max(0, c.CursesPerRoom.Value) : 0; } }
        /// <summary>
        /// 本局由 Mod 追加的诅咒上限。
        /// CurseCapEnabled=false 时改用 CurseHardMax 这个安全硬顶(不封顶会一路发到不可玩)。
        /// </summary>
        internal static int MaxCurses
        {
            get
            {
                TierConfig c = Cur;
                if (c == null)
                {
                    return 0;
                }
                if (CurseCapEnabled != null && !CurseCapEnabled.Value)
                {
                    return (CurseHardMax != null) ? Mathf.Max(15, CurseHardMax.Value) : 40;
                }
                return Mathf.Max(0, c.MaxCurses.Value);
            }
        }

        internal static bool CurseCapped
        {
            get { return CurseCapEnabled == null || CurseCapEnabled.Value; }
        }

        /// <summary>界面上显示用的血量提升百分比文本(取首末章)。</summary>
        internal static string HpRangeText()
        {
            TierConfig c = Cur;
            float scale = (c != null) ? c.HpScale.Value : 0f;
            int low = Mathf.RoundToInt((HpFactor(0, scale) - 1f) * 100f);
            int high = Mathf.RoundToInt((HpFactor(4, scale) - 1f) * 100f);
            if (low <= 0 && high <= 0)
            {
                return "怪物血量 无额外提升";
            }
            return (low == high)
                ? string.Format("怪物血量 +{0}%", high)
                : string.Format("怪物血量 +{0}%~+{1}%", low, high);
        }

        internal static string MonsterText()
        {
            int mul = MonsterMul;
            return (mul < 2) ? "怪物数量 与原版相同" : string.Format("怪物数量 ×{0}(精英/Boss 除外)", mul);
        }

        /// <summary>
        /// 收益行。v3.10.6 起只描述掉落倍率 —— 金币收益倍率已移除:
        /// 它挂在 ChangeCoin(钱包)上, 会放大注魔硬币的"回收"却不缩放"消耗",
        /// 形成一打一捡净赚的循环(B1 金币指数级 → 卡死闪退)。
        /// </summary>
        internal static string DropText()
        {
            string coin = DecorCoinText();
            // 面板行数有限(原版描述框只装得下十来行), 杂物金币和宝箱倍率必须挤在一行,
            // 所以倍率用 "×1.5" 而不是 "+50%" —— 同样信息少占 2 个字符宽。
            string loot = (DropMul <= 1.0001f) ? "宝箱原版" : string.Format("宝箱×{0:0.0#}", DropMul);
            if (coin == null)
            {
                return "收益 " + loot;
            }
            return "收益 " + coin + " · " + loot;
        }

        /// <summary>
        /// 杂物金币收益。口径是"砸掉一个杂物平均能得几枚" = 单次面额 × 掉落率,
        /// 已经把 [Loot] DecorCoinBoost 和 NightmareDropRate 都算进去了, 玩家看到的
        /// 就是他实际能拿到的量(旧版漏乘 boost, 显示值虚高 3 倍多)。
        /// 范围取第1-2章 ~ 第9-10章两端的期望值。
        /// </summary>
        internal static string DecorCoinText()
        {
            try
            {
                if (RoomLoot.DecorCoinEnable == null || !RoomLoot.DecorCoinEnable.Value)
                {
                    return null;
                }
                int rate = RoomLoot.NightmareDropPercent();
                float lo = RoomLoot.DecorCoinExpect(0);
                float hi = RoomLoot.DecorCoinExpect(4);
                string coin = (hi - lo < 0.05f)
                    ? string.Format("平均{0:0.0}枚", hi)
                    : string.Format("平均{0:0.0}~{1:0.0}枚", lo, hi);
                return (rate > 0)
                    ? string.Format("杂物{0}%·{1}", rate, coin)
                    : string.Format("杂物{0}", coin);
            }
            catch (Exception)
            {
                return null;
            }
        }

        internal static string CurseText()
        {
            string s = "";
            if (StartCurses > 0)
            {
                s = "开局+" + StartCurses;
            }
            if (CursePerChapter > 0)
            {
                s += (s.Length > 0 ? " / " : "") + "每章+" + CursePerChapter;
            }
            if (CursePerRoom > 0)
            {
                s += (s.Length > 0 ? " / " : "")
                    + ((CursePerRoom == 1) ? "每房间+1" : ("每" + CursePerRoom + "房间+1"));
            }
            if (s.Length == 0)
            {
                return "诅咒 与原版相同";
            }
            return CurseCapped
                ? string.Format("诅咒 {0}(上限 {1})", s, MaxCurses)
                : string.Format("诅咒 {0}(不限)", s);
        }

        /// <summary>难度界面描述行(空行自动跳过)。</summary>
        internal static List<string> DescLines()
        {
            if (Tier == TierMax)
            {
                return new List<string>
                {
                    "第一章小首领前沿用噩梦6",
                    "从小首领房起，普通怪数量和敌人血量 ×" + NightmareMaxEnemyMultiplier,
                    "开局打草掉 3 个随机史诗遗物（排除重启之钥）",
                    "击败小首领可进入血色遗物房"
                };
            }
            List<string> lines = new List<string>();
            lines.Add(HpRangeText());
            lines.Add(string.Format("玩家受到伤害 +{0}%", Mathf.RoundToInt((DamageMul - 1f) * 100f)));
            lines.Add(MonsterText());
            if (MoveMul > 1.0001f)
            {
                lines.Add(string.Format("敌人移速 +{0}%", Mathf.RoundToInt((MoveMul - 1f) * 100f)));
            }
            if (HealMul < 0.9999f)
            {
                lines.Add(string.Format("玩家治疗 -{0}%", Mathf.RoundToInt((1f - HealMul) * 100f)));
            }
            if (MaxHpMul < 0.9999f)
            {
                lines.Add(string.Format("玩家最大生命 -{0}%", Mathf.RoundToInt((1f - MaxHpMul) * 100f)));
            }
            if (ShopMul > 1.0001f)
            {
                lines.Add(string.Format("商店价格 +{0}%", Mathf.RoundToInt((ShopMul - 1f) * 100f)));
            }
            lines.Add(CurseText());
            lines.Add(DropText());
            return lines;
        }

        internal static string SettingsSummary()
        {
            if (!IsEnabled)
            {
                return "未选择";
            }
            return string.Format(
                "{0}: 血+{1}~{2}% 受伤x{3:0.##} 怪x{4} 移速x{5:0.##} 治疗x{6:0.##} 商店x{7:0.##} 生命x{8:0.##} {9}",
                TierName,
                Mathf.RoundToInt((HpFactor(0, Cur.HpScale.Value) - 1f) * 100f),
                Mathf.RoundToInt((HpFactor(4, Cur.HpScale.Value) - 1f) * 100f),
                DamageMul, MonsterMul, MoveMul, HealMul, ShopMul, MaxHpMul, CurseText());
        }
    }

    // ================= 诅咒 =================

    /// <summary>
    /// 追加档位的诅咒注入。
    ///   噩梦4: 开局 1 个
    ///   噩梦5: 每章再 +1(第1章算开局, 不重复)
    ///   噩梦6: 每过 N 个房间再 +1
    /// 全部受 MaxCurses 上限约束, 并且避开"双倍敌人"(本 Mod 已经常驻双倍)与
    /// 两个"再抽一个随机诅咒"的套娃项。
    ///
    /// 注入时机刻意延后一帧: CurseAdd 里有些诅咒会 Instantiate 到 LevelMgr.tsf_PlayerThings,
    /// 章节加载途中该节点可能还没建好。房间结束时世界已完全就绪, 协程会立刻放行。
    /// </summary>
    internal static class ExtraCurse
    {
        private static int _lastChapter;
        private static int _granted;
        private static int _roomCounter;
        private static int _pending;
        private static bool _running;

        private static readonly string[] _bannedAbility = { "DoubleEnemy", "RandomCurseCommon", "RandomCurseRare" };

        internal static int Granted { get { return _granted; } }

        internal static void ResetRun()
        {
            _lastChapter = 0;
            _granted = 0;
            _roomCounter = 0;
            _pending = 0;
            // 换场景时插件会 StopAllCoroutines(), 旧的发放协程已经没了;
            // 这里必须把运行标记一起清掉, 否则后续 Grant 会以为"还在跑"而永远不再启动。
            _running = false;
        }

        /// <summary>每次关卡(房间)创建时调用, 用"章节号变化"判断换章。</summary>
        internal static void OnLevelCreated()
        {
            if (!ExtraDifficulty.Active)
            {
                return;
            }
            int stage;
            try
            {
                stage = BattleMgr.Inst.CurrentStage;
            }
            catch (Exception)
            {
                return;
            }
            // 原版 CurrentStage 是 1~10: 每 2 个 stage 组成一章(和血量曲线的取法一致)
            int chapter = Mathf.Clamp((stage + 1) / 2, 1, 5);
            if (chapter == _lastChapter)
            {
                return;
            }
            bool first = (_lastChapter == 0);
            _lastChapter = chapter;
            int n = first ? ExtraDifficulty.StartCurses : ExtraDifficulty.CursePerChapter;
            if (n > 0)
            {
                Grant(n, first ? "开局" : ("第" + chapter + "章"));
            }
        }

        /// <summary>每个房间清空时调用。</summary>
        internal static void OnRoomFinished()
        {
            if (!ExtraDifficulty.Active)
            {
                return;
            }
            int per = ExtraDifficulty.CursePerRoom;
            if (per <= 0)
            {
                return;
            }
            _roomCounter++;
            if (_roomCounter < per)
            {
                return;
            }
            _roomCounter = 0;
            Grant(1, "房间");
        }

        private static void Grant(int n, string reason)
        {
            int cap = ExtraDifficulty.MaxCurses;
            int room = cap - _granted - _pending;
            if (room <= 0)
            {
                return;
            }
            if (n > room)
            {
                n = room;
            }
            _pending += n;
            EnchantingCoinPlugin.Log.LogInfo(string.Format(
                "{0}: 追加 {1} 个诅咒(本局 {2}/{3})", reason, n, _granted + _pending, cap));
            if (!_running)
            {
                EnchantingCoinPlugin.RunCoroutine(ApplyIE());
            }
        }

        private static bool Ready()
        {
            try
            {
                return PlayerMgr.Inst != null && PlayerMgr.Inst.BaData != null
                    && PlayerMgr.Inst.ItemCtrller != null
                    && LevelMgr.Inst != null && LevelMgr.Inst.CurrentRoomCtrller != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static IEnumerator ApplyIE()
        {
            _running = true;
            float deadline = Time.time + 15f;
            while (Time.time < deadline && !Ready())
            {
                yield return null;
            }
            while (_pending > 0)
            {
                if (!Ready())
                {
                    break;
                }
                int id = PickCurseId();
                if (id <= 0)
                {
                    EnchantingCoinPlugin.Log.LogWarning("诅咒池已空, 本次追加中止");
                    break;
                }
                try
                {
                    PlayerMgr.Inst.ItemCtrller.CurseAdd(id, true, false);
                    _granted++;
                }
                catch (Exception e)
                {
                    EnchantingCoinPlugin.Log.LogWarning("追加诅咒失败: " + e.Message);
                    break;
                }
                _pending--;
                yield return null;
            }
            _pending = 0;
            try
            {
                UIPlayerDataMgr.Inst.CurseUpdate();
            }
            catch (Exception)
            {
            }
            _running = false;
        }

        private static int PickCurseId()
        {
            for (int i = 0; i < 12; i++)
            {
                int id = 0;
                try
                {
                    id = AddOrRemoveCurseFreeCommand.GetRandomCurseIdFromPool(ItemDropType.Common);
                }
                catch (Exception)
                {
                    id = 0;
                }
                if (id == 0 || id == 999)
                {
                    break;
                }
                if (IsBanned(id))
                {
                    // 把抽到但不想要的放回池子, 避免浪费
                    try
                    {
                        PlayerMgr.Inst.BaData.BackCurseToPool(id, 1);
                    }
                    catch (Exception)
                    {
                    }
                    continue;
                }
                if (CurseConfig.dic.ContainsKey(id))
                {
                    return id;
                }
            }

            // 兜底: 池子抽空后直接从全表里挑
            List<int> pool = new List<int>();
            foreach (KeyValuePair<int, CurseConfig> kv in CurseConfig.dic)
            {
                if (kv.Value != null && kv.Value.dropType == ItemDropType.Common && !IsBanned(kv.Key))
                {
                    pool.Add(kv.Key);
                }
            }
            if (pool.Count == 0)
            {
                return 0;
            }
            return pool[UnityEngine.Random.Range(0, pool.Count)];
        }

        private static bool IsBanned(int id)
        {
            CurseConfig cfg;
            if (!CurseConfig.dic.TryGetValue(id, out cfg) || cfg == null)
            {
                return true;
            }
            string ability = cfg.abilityType.ToString();
            for (int i = 0; i < _bannedAbility.Length; i++)
            {
                if (ability == _bannedAbility[i])
                {
                    return true;
                }
            }
            return false;
        }
    }

    // ================= 数值层 =================

    /// <summary>怪物血量 + 移速: 挂在 UnitProperty.EveryInitialize 之后。</summary>
    [HarmonyPatch]
    internal static class ExtraDifficultyHpPatch
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(UnitProperty), "EveryInitialize")]
        internal static void Postfix(UnitProperty __instance)
        {
            if (!ExtraDifficulty.Active)
            {
                return;
            }
            try
            {
                UnitConfig cfg = __instance.unitCfg;
                if (cfg.unitType != UnitType.Monster && cfg.unitType != UnitType.Elite && cfg.unitType != UnitType.Boss)
                {
                    return;
                }
                // unitCfg 来自 NativeHashMap 的值拷贝, 每次初始化都从原始配置重读,
                // 所以这里的乘法是幂等的, 不会随对象池复用越叠越高。
                float hp = ExtraDifficulty.HpMul;
                if (hp > 1.0001f)
                {
                    cfg.maxHP *= (double)hp;
                    cfg.currentHP = cfg.maxHP;
                }
                float move = ExtraDifficulty.MoveMul;
                if (move > 1.0001f)
                {
                    cfg.moveSpeed *= move;
                }
                __instance.unitCfg = cfg;
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("追加难度血量/移速补丁异常: " + e.Message);
            }
        }
    }

    /// <summary>
    /// 玩家受伤: 原版两条结算路径都要覆盖。
    /// 走"临时注入易伤诅咒"的通道 —— 两个入口都读 PlayerItemController.curseCfg_Vulnerability,
    /// 伪造它的 int1.result 就等于全局"玩家受到伤害 +X%", 不改任何伤害数值本身。
    /// </summary>
    [HarmonyPatch]
    internal static class ExtraDifficultyDamagePatch
    {
        internal struct VulnState
        {
            internal CurseConfig Original;
            internal bool Replaced;
        }

        private static CurseConfig _shim;
        private static CurseConfig _shimSource;
        private static int _shimBasePercent = int.MinValue;
        private static int _shimExtraPercent = int.MinValue;

        /// <summary>
        /// 路径一: DOTS 伤害预处理器。OnUpdate 是托管方法(内部才构造并 Schedule job),
        /// 构造 job 时把 float 值拷进 struct, 所以 Prefix 换、Postfix 还原是安全的。
        /// </summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(TakeDamageInfoPreProcessSystem), "OnUpdate")]
        internal static void DotsPrefix(out VulnState __state)
        {
            __state = default(VulnState);
            if (!ExtraDifficulty.Active)
            {
                return;
            }
            try
            {
                if (!PlayerMgr.Inst || !PlayerMgr.Inst.ItemCtrller)
                {
                    return;
                }
                PlayerItemController ic = PlayerMgr.Inst.ItemCtrller;
                __state.Original = ic.curseCfg_Vulnerability;
                __state.Replaced = true;
                ic.curseCfg_Vulnerability = GetShim(__state.Original);
            }
            catch (Exception e)
            {
                __state.Replaced = false;
                EnchantingCoinPlugin.Log.LogWarning("追加难度伤害(DOTS)注入异常: " + e.Message);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(TakeDamageInfoPreProcessSystem), "OnUpdate")]
        internal static void DotsPostfix(VulnState __state)
        {
            if (!__state.Replaced)
            {
                return;
            }
            try
            {
                if (PlayerMgr.Inst && PlayerMgr.Inst.ItemCtrller)
                {
                    PlayerMgr.Inst.ItemCtrller.curseCfg_Vulnerability = __state.Original;
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// 路径二: 托管伤害结算(UnitProperty.FinalTakeDamage 的 Player 分支)。
        /// DOTS 与托管是两条互斥路径, 不会叠加。
        /// </summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(UnitProperty), "FinalTakeDamage")]
        internal static void ManagedPrefix(UnitProperty __instance, TakeDamageInfo info)
        {
            if (info == null || !ExtraDifficulty.Active)
            {
                return;
            }
            try
            {
                if (__instance.unitCfg.unitType != UnitType.Player)
                {
                    return;
                }
                // 和原版易伤诅咒遵守同一个豁免标记(无敌帧/固定伤害等不该被放大)
                if (!info.considerRelicOrCurseDamageRatioChange)
                {
                    return;
                }
                float mul = ExtraDifficulty.DamageMul;
                if (mul <= 1.0001f)
                {
                    return;
                }
                info.damage *= (double)mul;
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("追加难度伤害(托管)注入异常: " + e.Message);
            }
        }

        private static CurseConfig GetShim(CurseConfig original)
        {
            int extra = Mathf.RoundToInt((ExtraDifficulty.DamageMul - 1f) * 100f);
            int basePercent = (original != null) ? original.int1.result : 0;

            if (_shim == null || _shimSource != original
                || _shimExtraPercent != extra || _shimBasePercent != basePercent)
            {
                _shimSource = original;
                _shimExtraPercent = extra;
                _shimBasePercent = basePercent;

                _shim = (original != null) ? original.Copy() : new CurseConfig();
                _shim.int1 = new ItemAbilityInt(0, 0) { result = basePercent + extra };
            }
            return _shim;
        }
    }

    // v3.10.6: ExtraDifficultyCoinPatch(PlayerMgr.ChangeCoin 金币倍率)已整体删除。
    // 原因见 B1: 注魔硬币消耗走 ChangeCoin(负数)不被缩放、回收走 ChangeCoin(正数)被放大,
    // 一打一捡净赚 15%~45%, 与淘金者套装叠加后金币指数爆炸 → 捡钱堆卡死闪退。

    /// <summary>治疗量: 只削玩家自己的回血, 不碰"怪物回血"诅咒。</summary>
    [HarmonyPatch]
    internal static class ExtraDifficultyHealPatch
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(UnitProperty), "HPRecovery")]
        internal static void Prefix(UnitProperty __instance, ref BigDouble hp)
        {
            if (hp <= 0d || !ExtraDifficulty.Active)
            {
                return;
            }
            try
            {
                if (__instance.unitCfg.unitType != UnitType.Player)
                {
                    return;
                }
                float mul = ExtraDifficulty.HealMul;
                if (mul >= 0.9999f)
                {
                    return;
                }
                hp *= (double)mul;
            }
            catch (Exception)
            {
            }
        }
    }

    /// <summary>玩家最大生命: BattleData.Initialize 是每次开局/刷新的唯一构建点, 每次都是新拷贝。</summary>
    [HarmonyPatch]
    internal static class ExtraDifficultyMaxHpPatch
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(BattleData), "Initialize")]
        internal static void Postfix(BattleData __instance)
        {
            if (!ExtraDifficulty.IsModRun)
            {
                return;
            }
            try
            {
                float mul = ExtraDifficulty.MaxHpMul;
                if (mul >= 0.9999f)
                {
                    return;
                }
                UnitConfig cfg = __instance.playerCfg;
                cfg.maxHP = BigDouble.Max(10d, cfg.maxHP * (double)mul);
                cfg.currentHP = cfg.maxHP;
                __instance.playerCfg = cfg;
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("追加难度最大生命补丁异常: " + e.Message);
            }
        }
    }

    /// <summary>
    /// 商店价格: Item.GetPrice 是全游戏唯一的价格出口 ——
    /// 显示价(ItemMono)、可买判定(IsAffordable/UIInteractiveObjMgr)、实际扣费(ItemSystem)全走它,
    /// 所以三处天然一致。卖价走 UISell.GetPrice, 不受影响。
    /// </summary>
    [HarmonyPatch]
    internal static class ExtraDifficultyShopPatch
    {
        private static bool _warned;

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Item), "GetPrice")]
        internal static void Postfix(ref int __result)
        {
            if (__result <= 0 || !ExtraDifficulty.Active)
            {
                return;
            }
            try
            {
                float mul = ExtraDifficulty.ShopMul;
                if (mul <= 1.0001f)
                {
                    return;
                }
                __result = Mathf.Max(1, Mathf.RoundToInt(__result * mul));
            }
            catch (Exception e)
            {
                if (!_warned)
                {
                    _warned = true;
                    EnchantingCoinPlugin.Log.LogWarning("追加难度商店价格补丁异常: " + e.Message);
                }
            }
        }
    }

    // ================= 怪物数量 =================

    /// <summary>
    /// 普通怪物数量倍率。
    ///
    /// 原版只有"1 只"与"2 只"两种情况:
    ///   MonsterBorn.Initialize 的第 5 个参数 isDoubleEnemy 决定 num=1 还是 num=2,
    ///   而 CreateMonster 里 num==2 时用 ±0.2 站位, num 为其他值时全部重叠在原点。
    /// 所以这里分两层:
    ///   1) Prefix 把 isDoubleEnemy 置 true —— 复用原版完整的双倍分支(站位/掉落/清怪计数);
    ///   2) Postfix 只为纯实体普通怪补足目标数量。混合单位单独走原生生成逻辑。
    /// </summary>
    [HarmonyPatch]
    internal static class ExtraDifficultyMonsterPatch
    {
        private static FieldInfo _fObjData;
        private static FieldInfo _fDrops;
        private static FieldInfo _fRoom;
        private static bool _warned;

        [HarmonyPrefix]
        [HarmonyPatch(typeof(MonsterBorn), "Initialize")]
        internal static void Prefix(ref bool __4)
        {
            if (__4)
            {
                // 原版双倍敌人诅咒已命中, 保持原样
                return;
            }
            if (ExtraDifficulty.BaseMonsterCount < 2 || !ExtraDifficulty.Active)
            {
                return;
            }
            __4 = true;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(MonsterBorn), "CreateMonster")]
        internal static void CreatePostfix(MonsterBorn __instance, bool ___curse_IsDoubleEnemy)
        {
            int extra = ExtraDifficulty.ExtraMonsterCount(___curse_IsDoubleEnemy);
            if (extra <= 0 || !ExtraDifficulty.Active)
            {
                return;
            }
            try
            {
                if (_fObjData == null)
                {
                    _fObjData = AccessTools.Field(typeof(MonsterBorn), "objData");
                    _fDrops = AccessTools.Field(typeof(MonsterBorn), "dropItemInfos");
                    _fRoom = AccessTools.Field(typeof(MonsterBorn), "roomCtrller");
                }
                RoomObjData objData = (_fObjData != null) ? (_fObjData.GetValue(__instance) as RoomObjData) : null;
                if (objData == null)
                {
                    return;
                }
                UnitConfig baseCfg = UnitConfig.map[objData.id];
                if (baseCfg.unitType != UnitType.Monster || baseCfg.isHybirdUnit)
                {
                    return;
                }
                List<ItemInfo> drops = (_fDrops != null) ? (_fDrops.GetValue(__instance) as List<ItemInfo>) : null;
                RoomController room = (_fRoom != null) ? (_fRoom.GetValue(__instance) as RoomController) : null;
                if (room == null)
                {
                    try
                    {
                        room = LevelMgr.Inst.CurrentRoomCtrller;
                    }
                    catch (Exception)
                    {
                    }
                }

                Vector3 center = __instance.transform.position;
                for (int i = 0; i < extra; i++)
                {
                    Vector3 pos = center + new Vector3(OffsetFor(i, extra), 0f, 0f);
                    SpawnCopy(objData, pos, drops, room);
                }
            }
            catch (Exception e)
            {
                if (!_warned)
                {
                    _warned = true;
                    EnchantingCoinPlugin.Log.LogWarning("追加怪物时出现异常: " + e);
                }
            }
        }

        /// <summary>追加个体的站位: 1 只补中间, 其余左右对称铺开(原版两只固定在 ±0.2)。</summary>
        private static float OffsetFor(int i, int extra)
        {
            if (extra % 2 == 1)
            {
                if (i == 0)
                {
                    return 0f;
                }
                i--;
            }
            int pair = i / 2;
            int pairs = extra / 2;
            // MAX 的大群仍限制在原先刷怪点的范围内，避免刷进墙或相邻房间。
            float offset = pairs > 2 ? Mathf.Lerp(0.35f, 1f, (float)pair / (pairs - 1)) : 0.6f + 0.4f * pair;
            return (i % 2 == 0) ? -offset : offset;
        }

        private static void SpawnCopy(RoomObjData objData, Vector3 pos, List<ItemInfo> drops, RoomController room)
        {
            EntityManager em = World.DefaultGameObjectInjectionWorld.EntityManager;
            Entity e = QuickCreateSystem.Inst.CreateUnit(objData.id, pos);
            if (drops != null)
            {
                UnitProperty_Dots d = em.GetComponentData<UnitProperty_Dots>(e);
                d.deadDropItemInfos = DTool.ListToBlobArray(drops);
                em.SetComponentData(e, d);
            }
            if (em.HasComponent<IRoomObjExtraData_Dots>(e))
            {
                IRoomObjExtraData_Dots x = em.GetComponentData<IRoomObjExtraData_Dots>(e);
                x.data1 = objData.extraData1;
                x.data2 = objData.extraData2;
                x.data3 = objData.extraData3;
                em.SetComponentData(e, x);
            }
            if (room != null && em.HasComponent<IRoomCtrller_Dots>(e))
            {
                IRoomCtrller_Dots r = em.GetComponentData<IRoomCtrller_Dots>(e);
                r.belongRoom.Value = room;
                em.SetComponentData(e, r);
            }
        }
    }

    // ================= 掉落物 =================

    /// <summary>
    /// 掉落物数量倍率。只放大"资源类掉落"(水晶/血/核心/金币/钥匙/药水),
    /// 三个出口都在 OutputMgr_Dots 里, 且都只被"怪物死亡/宝箱/最终房间奖励"调用:
    ///   GetEliteOrBossItemInfos —— 精英与 Boss 死亡掉落(数量没翻倍, 靠这里补偿)
    ///   GetSO4Chest            —— 宝箱内容
    ///   GetExtraDrop           —— 最终房间的资源补给
    /// 普通小怪的掉落不在这里(它们随数量翻倍自然翻倍), 所以不会三重叠加。
    /// 法杖/法术/遗物这三类走 LevelReward 通道, 这里完全不碰, 不会打乱 Build 节奏。
    /// </summary>
    [HarmonyPatch]
    internal static class ExtraDifficultyDropPatch
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(OutputMgr_Dots), "GetEliteOrBossItemInfos")]
        internal static void EliteBossPostfix(ref BlobAssetReference<BlobArray<ItemInfo>> __result)
        {
            try
            {
                float mul = ExtraDifficulty.Active ? ExtraDifficulty.DropMul : 1f;
                // 原 Blob 由本方法内部 new 出来、调用方用完即弃, 这里另建一份替换即可,
                // 不 Dispose 旧的那份(和原版一样交给进程回收, 每局只有几十次、几百字节)
                __result = ScaleBlob(__result, mul);
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("追加难度掉落物(精英/Boss)异常: " + e.Message);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(OutputMgr_Dots), "GetSO4Chest")]
        internal static void ChestPostfix(ChestType chestType, ref BlobAssetReference<BlobArray<ItemInfo>> __result)
        {
            try
            {
                // v3.10.5 修复「诅咒宝箱诅咒翻倍」: 诅咒宝箱(ChestType.Curse)与普通宝箱共用
                // GetSO4Chest 出货, 宝箱升级倍率把内容物复制时连"带诅咒语义的条目"也翻了倍,
                // 玩家实测"拿诅咒宝箱会多出一堆随机诅咒"。诅咒箱本身就是惩罚, 不吃收益补偿,
                // 这里整个排除(反编译核对: 原版诅咒箱 = 同一张掉落表 + 单独一次 CurseAdd)。
                if (chestType == ChestType.Curse)
                {
                    return;
                }
                float mul = ExtraDifficulty.Active ? ExtraDifficulty.DropMul : 1f;
                __result = ScaleBlob(__result, mul);
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("追加难度掉落物(宝箱)异常: " + e.Message);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(OutputMgr_Dots), "GetExtraDrop")]
        internal static void ExtraDropPostfix(ref List<ItemInfo> __result)
        {
            try
            {
                if (!ExtraDifficulty.Active)
                {
                    return;
                }
                ScaleList(__result, ExtraDifficulty.DropMul);
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("追加难度掉落物(最终房间)异常: " + e.Message);
            }
        }

        /// <summary>
        /// 参与掉落倍率复制的条目: 资源 + 药水 (v3.10.9 起加入药水)。
        /// 药水是"要玩家主动喝"的道具, 多一瓶不会自动生效; 原版同一个宝箱本来就可能
        /// 掉两瓶同 id 药水(GetSO4Chest 的循环里抽两次), 引擎支持同一格堆叠。
        /// 药水池 GetPotionFromPool 是"随机抽 id"而非"抽干", 复制不会导致池空。
        /// 遗物 / 法术 / 诅咒仍然排除: 遗物会扣这一局的名额, 法术会打乱 Build 节奏,
        /// 诅咒多一条就是实打实的负面。
        /// </summary>
        private static bool Scalable(ItemInfo info)
        {
            return info.type == ItemType.Resource || info.type == ItemType.Potion;
        }

        /// <summary>药水的最终倍率 = 1 + (资源倍率-1) × PotionScale。0 = 完全不复制。</summary>
        private static float PotionMul(float mul)
        {
            float s = (ExtraDifficulty.PotionScale != null) ? ExtraDifficulty.PotionScale.Value : 1f;
            s = Mathf.Clamp(s, 0f, 3f);
            return 1f + (mul - 1f) * s;
        }

        /// <summary>某类型还要复制几份(mul<=1 或 count=0 时为 0)。</summary>
        private static int ExtraCount(int count, float mul)
        {
            if (count <= 0 || mul <= 1.0001f)
            {
                return 0;
            }
            int extra = Mathf.RoundToInt(count * (mul - 1f));
            return (extra > 0) ? extra : 0;
        }

        /// <summary>从 src 里按类型轮转挑条目塞进 dst, 共 n 份。dst 必须是独立列表。</summary>
        private static void FillCopies(List<ItemInfo> src, List<ItemInfo> dst, ItemType type, int n)
        {
            if (n <= 0 || src == null || src.Count == 0)
            {
                return;
            }
            int filled = 0;
            while (filled < n)
            {
                bool any = false;
                for (int i = 0; i < src.Count && filled < n; i++)
                {
                    if (src[i].type == type)
                    {
                        dst.Add(src[i]);
                        filled++;
                        any = true;
                    }
                }
                if (!any)
                {
                    return;
                }
            }
        }

        /// <summary>
        /// 把 List 里的条目原地复制若干份, 保持原有随机分布。
        /// 资源直接吃 mul; 药水吃 PotionMul(mul) —— 可单独下调(v3.10.10)。
        /// 法术/遗物/诅咒不动。
        /// </summary>
        private static void ScaleList(List<ItemInfo> list, float mul)
        {
            if (list == null || list.Count == 0 || mul <= 1.0001f)
            {
                return;
            }
            int resN = 0;
            int potN = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].type == ItemType.Resource)
                {
                    resN++;
                }
                else if (list[i].type == ItemType.Potion)
                {
                    potN++;
                }
            }
            int extraRes = ExtraCount(resN, mul);
            int extraPot = ExtraCount(potN, PotionMul(mul));
            if (extraRes <= 0 && extraPot <= 0)
            {
                return;
            }
            List<ItemInfo> copies = new List<ItemInfo>(extraRes + extraPot);
            FillCopies(list, copies, ItemType.Resource, extraRes);
            FillCopies(list, copies, ItemType.Potion, extraPot);
            if (copies.Count > 0)
            {
                list.AddRange(copies);
            }
        }

        private static BlobAssetReference<BlobArray<ItemInfo>> ScaleBlob(
            BlobAssetReference<BlobArray<ItemInfo>> blob, float mul)
        {
            if (!blob.IsCreated || mul <= 1.0001f)
            {
                return blob;
            }
            int origin = blob.Value.Length;
            if (origin <= 0)
            {
                return blob;
            }
            // v3.10.9: 资源 + 药水参与倍率复制, 遗物/法术/诅咒不动
            // v3.10.10: 药水改走独立强度(PotionScale), 可单独下调
            List<ItemInfo> list = new List<ItemInfo>(origin);
            int resN = 0;
            int potN = 0;
            for (int i = 0; i < origin; i++)
            {
                ItemInfo info = blob.Value[i];
                list.Add(info);
                if (info.type == ItemType.Resource)
                {
                    resN++;
                }
                else if (info.type == ItemType.Potion)
                {
                    potN++;
                }
            }
            int extraRes = ExtraCount(resN, mul);
            int extraPot = ExtraCount(potN, PotionMul(mul));
            if (extraRes <= 0 && extraPot <= 0)
            {
                return blob;
            }
            List<ItemInfo> copies = new List<ItemInfo>(extraRes + extraPot);
            FillCopies(list, copies, ItemType.Resource, extraRes);
            FillCopies(list, copies, ItemType.Potion, extraPot);
            if (copies.Count == 0)
            {
                return blob;
            }
            list.AddRange(copies);
            return DTool.ListToBlobArray(list);
        }
    }

    // ================= 诅咒注入时机 =================

    [HarmonyPatch]
    internal static class ExtraDifficultyCursePatch
    {
        /// <summary>CreateLevelIE 是所有关卡创建的单一入口(两个 CreateLevel 重载都落到它)。</summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(LevelMgr), "CreateLevelIE")]
        internal static void LevelCreated()
        {
            try
            {
                ExtraCurse.OnLevelCreated();
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("章节诅咒判定异常: " + e.Message);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(RoomController), "OnRoomFinish")]
        internal static void RoomFinished()
        {
            try
            {
                ExtraCurse.OnRoomFinished();
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("房间诅咒判定异常: " + e.Message);
            }
        }
    }

    // ================= 排行榜 =================

    /// <summary>
    /// 追加档位底层是"噩梦3", 若不拦截会被当成噩梦3 的成绩上传, 污染正常玩家的榜单。
    ///
    /// 主线结算协程调用统一提交入口，无尽榜有独立入口。
    /// </summary>
    [HarmonyPatch]
    internal static class ExtraDifficultyRankPatch
    {
        [HarmonyTargetMethod]
        private static MethodBase FindMainlineUpload()
        {
            var finishBuild = AccessTools.Method(typeof(UIBattleMgr), "IePopoutCurrentFinishBuild",
                new[] { typeof(Action) });
            var moveNext = finishBuild == null ? null : AccessTools.EnumeratorMoveNext(finishBuild);
            if (moveNext == null)
                throw new MissingMethodException("找不到主线结算协程");

            // 提交类型名会随版本改动，从主线结算的调用中按稳定参数识别。
            MethodInfo upload = null;
            foreach (var instruction in PatchProcessor.ReadMethodBody(moveNext))
            {
                if (instruction.Key != OpCodes.Call || !(instruction.Value is MethodInfo method) ||
                    method.Name != "Upload" || !method.IsStatic || method.ReturnType != typeof(void))
                    continue;

                var parameters = method.GetParameters();
                if (parameters.Length != 5 || parameters[0].ParameterType != typeof(int) ||
                    parameters[1].ParameterType != typeof(FinishGameBuild) ||
                    parameters[2].ParameterType != typeof(DifficultyType) ||
                    parameters[4].ParameterType != typeof(string))
                    continue;

                if (upload != null && !upload.Equals(method))
                    throw new AmbiguousMatchException("主线结算存在多个提交入口");
                upload = method;
            }
            if (upload == null)
                throw new MissingMethodException("找不到主线排行榜提交入口");

            EnchantingCoinPlugin.Log.LogInfo("主线排行榜提交入口已识别 " + upload.DeclaringType.FullName + "." + upload.Name);
            return upload;
        }

        /// <summary>阻止追加难度成绩提交到主线榜单。</summary>
        [HarmonyPrefix]
        internal static bool UploadAllPrefix()
        {
            if (!ExtraDifficulty.IsModRun)
            {
                return true;
            }
            EnchantingCoinPlugin.Log.LogInfo(ExtraDifficulty.TierName
                + " 通关: 已跳过全部排行榜上传(Steam 榜单 + 自建主榜), 不污染噩梦3 榜单");
            return false;
        }
    }

    /// <summary>
    /// 关闭诅咒上限后诅咒数量会超过 15 个, 原版 CurseAdd 到 15 就会解 Steam 成就
    /// (Get15Curse)。本 Mod 追加出来的诅咒不该算进原版成就, 这里只在"追加档位这一局"
    /// 且上限确实被关掉时拦一下; 原版难度和开着上限的局完全不受影响。
    /// </summary>
    [HarmonyPatch]
    internal static class ExtraDifficultyAchievementPatch
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(SteamAchievementMgr), "UnlockAndUpload")]
        internal static bool Prefix(SteamAchievementType achievementType)
        {
            if (achievementType != SteamAchievementType.Get15Curse)
            {
                return true;
            }
            if (!ExtraDifficulty.IsModRun || ExtraDifficulty.CurseCapped)
            {
                return true;
            }
            EnchantingCoinPlugin.Log.LogInfo("追加档位: 诅咒上限已关闭, 跳过 15 诅咒成就上报");
            return false;
        }
    }

    // ================= 难度界面 =================

    /// <summary>
    /// 克隆出追加难度按钮, 挂在 overrideSorting=30000 的独立置顶层
    /// Canvas 上, 布局钉在原版难度轮盘视口的上方(卷轴地图下缘空白处, 不遮任何文字)。
    /// 兜底入口: F8 热键循环切换档位, 方向键微调按钮位置(存 ui_overlay_pos.txt)。
    /// </summary>
    [HarmonyPatch]
    internal static class ExtraDifficultyUiPatch
    {
        private const int N3Index = 5;

        private static readonly RectTransform[] _btn = new RectTransform[ExtraDifficulty.TierMax + 1];
        private static Canvas _topCanvas;
        private static UIChapterThrough _ownerUi;
        private static UIChapterThrough _lastUi;
        private static Text _hint;
        private static Vector2 _offset;      // 按钮位置微调(世界单位), 持久化
        private static bool _posLoaded;
        private static bool _warned;
        private static string _origN3Text;   // 原生轮盘"噩梦3"的原始文字(还原用)
        private static int _prevIndex = -1;  // 上一次箭头操作时的选中索引(防止"从噩梦2 ▶ 到噩梦3"被误判)
        private static readonly FieldInfo _fTextN3 = AccessTools.Field(typeof(UIChapterThrough), "text_Nightmare3");

        internal static void ResetCache()
        {
            // v3.10.6 (B3): 以前只把引用置 null, 不销毁克隆体。
            // 按钮挂在独立置顶 Canvas(ModTierTopCanvas)上, 只要它跟着跨场景存活的 UI 根节点,
            // 换场景后按钮仍然留在屏幕上; 而 _btn 已经清空 -> TickHotkeys 第一行 return,
            // 永远走不到"隐藏按钮"那段 -> 变成看不见但能点的残留热区(误点 = 被拉回选难度界面)。
            // 正确做法: 先真的销毁, 再清引用。Destroy 对已被场景卸载的对象是安全的。
            for (int i = 0; i < _btn.Length; i++)
            {
                if (_btn[i] != null)
                {
                    UnityEngine.Object.Destroy(_btn[i].gameObject);
                }
                _btn[i] = null;
            }
            for (int i = 0; i < _btnLabel.Length; i++)
            {
                _btnLabel[i] = null;
            }
            if (_hint != null)
            {
                UnityEngine.Object.Destroy(_hint.gameObject);
            }
            if (_topCanvas != null)
            {
                UnityEngine.Object.Destroy(_topCanvas.gameObject);
            }
            _topCanvas = null;
            _ownerUi = null;
            _lastUi = null;
            _hint = null;
            _posLoaded = false;
            _prevIndex = -1;
        }

        /// <summary>难度界面打开时(ShowAndSelect)构建/刷新按钮。</summary>
        [HarmonyPostfix]
        [HarmonyPatch(typeof(UIChapterThrough), "ShowAndSelect")]
        internal static void ShowPostfix(UIChapterThrough __instance)
        {
            try
            {
                _lastUi = __instance;
                LoadPosFile();
                EnsureButtons(__instance);
            }
            catch (Exception e)
            {
                if (!_warned)
                {
                    _warned = true;
                    EnchantingCoinPlugin.Log.LogWarning("追加难度按钮创建失败(界面保持原版): " + e);
                }
            }
        }

        /// <summary>难度界面每帧校正克隆按钮位置(钉在固定视口上, 抗原版滑动/动画)。</summary>
        [HarmonyPostfix]
        [HarmonyPatch(typeof(UIChapterThrough), "Update")]
        internal static void UpdatePostfix(UIChapterThrough __instance)
        {
            if (_btn[1] == null)
            {
                return;
            }
            FollowLayout(__instance);
        }

        private static void EnsureButtons(UIChapterThrough ui)
        {
            if (ui == null || ui.rtsf_BtnNightmare3 == null)
            {
                return;
            }
            Canvas rootCanvas = ui.GetComponentInParent<Canvas>();
            if (rootCanvas == null)
            {
                return;
            }

            // ===== 独立置顶层 Canvas(静态缓存复用, 不重复创建) =====
            // 失败链复盘: 滚动容器(视口裁剪, 看不见) -> 静止层(被描述面板盖住)
            // -> 根 Canvas(仍被自带子 Canvas 的面板压住)。overrideSorting=30000 的
            // 独立子 Canvas 在同一根 Canvas 内没有东西能压住 —— 这是一锤定音层。
            if (_topCanvas == null)
            {
                GameObject topObj = new GameObject("ModTierTopCanvas",
                    typeof(Canvas), typeof(UnityEngine.UI.GraphicRaycaster));
                topObj.transform.SetParent(rootCanvas.transform, false);
                _topCanvas = topObj.GetComponent<Canvas>();
                _topCanvas.overrideSorting = true;
                _topCanvas.sortingOrder = 30000;
                RectTransform trt = topObj.GetComponent<RectTransform>();
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;
            }
            Transform host = _topCanvas.transform;

            // 原生轮盘"噩梦3"原始文字(选中追加档位时会被替换, 关闭时还原)。
            // 只在轮盘确实停在噩梦3 且当前没挂追加档位时保存 —— 否则打开界面时
            // 停在噩梦2, "噩梦2"会被当成原始值, 退档时把文字错写回"噩梦2"。
            if (_origN3Text == null)
            {
                Text t3 = (_fTextN3 != null) ? _fTextN3.GetValue(ui) as Text : null;
                if (t3 != null && !string.IsNullOrEmpty(t3.text)
                    && SelectedIndex(ui) == N3Index
                    && ExtraDifficulty.Tier == ExtraDifficulty.TierOff)
                {
                    _origN3Text = t3.text;
                }
            }
            // 界面刚打开: 重置箭头追踪基准, 上次会话残留的 prev 索引不能算数
            _prevIndex = SelectedIndex(ui);

            // UI 实例换了(场景重建) -> 旧克隆的点击闭包还指着旧实例, 必须重建
            if (_ownerUi != null && _ownerUi != ui && _btn[1] != null)
            {
                for (int t = 1; t <= ExtraDifficulty.TierMax; t++)
                {
                    if (_btn[t] != null)
                    {
                        UnityEngine.Object.Destroy(_btn[t].gameObject);
                        _btn[t] = null;
                    }
                }
                _hint = null;
            }
            _ownerUi = ui;

            bool created = false;
            for (int t = 1; t <= ExtraDifficulty.TierMax; t++)
            {
                if (_btn[t] != null && _btn[t].parent == host)
                {
                    continue;
                }
                if (_btn[t] != null)
                {
                    UnityEngine.Object.Destroy(_btn[t].gameObject);
                }
                GameObject clone = UnityEngine.Object.Instantiate(ui.rtsf_BtnNightmare3.gameObject, host);
                clone.name = t == ExtraDifficulty.TierMax ? "rtsf_BtnNightmareMax_Mod" : "rtsf_BtnNightmare" + (t + 3) + "_Mod";
                clone.SetActive(true); // 轮盘 UI 里非当前档的原版按钮可能是隐藏的, 克隆体必须强制显示
                RectTransform rt = clone.GetComponent<RectTransform>();

                Text label = clone.GetComponentInChildren<Text>(true);
                if (label != null)
                {
                    label.text = ExtraDifficulty.TierLabel(t);
                    if (t == ExtraDifficulty.TierMax)
                    {
                        label.resizeTextMinSize = Mathf.Min(label.resizeTextMinSize, label.fontSize);
                        label.resizeTextMaxSize = label.fontSize;
                        label.resizeTextForBestFit = true;
                    }
                }

                int captured = t;
                Button btn = clone.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(delegate { OnClickTier(ui, captured); });
                    btn.enabled = true;
                    btn.interactable = true;
                }
                else if (!_warned)
                {
                    _warned = true;
                    EnchantingCoinPlugin.Log.LogWarning("追加难度按钮上没找到 Button 组件, 无法点击");
                }
                // 原版轮盘按钮是箭头切换的, Graphic 的 raycastTarget 多半被关了
                // (诊断日志显示顶层命中"无命中"证实了这点) —— 不打开鼠标永远点不中。
                // 另外: 克隆源(非当前档的按钮)可能整体处于隐藏态, 连累克隆体的子物体,
                // 必须把克隆体的整条层级全部强制激活, 否则按钮创建成功也渲染不出来。
                clone.transform.SetAsLastSibling();
                // v3.10.5 修复「透明按钮」: 之前只激活直接子级, 但文字/底图常藏在更深层级
                // (克隆源是"非当前档"的隐藏按钮, 整条链都是隐藏态), 结果按钮能点却什么都
                // 渲染不出来 —— 玩家看到的就是三个全程透明的热区。必须整条层级全部激活。
                foreach (Transform ct in clone.GetComponentsInChildren<Transform>(true))
                {
                    ct.gameObject.SetActive(true);
                }
                // 再兜一层底: 克隆体根节点自己铺一块半透明黑底, 保证"看得到"。
                // 原版按钮的底图在克隆源里可能就是空 sprite/零透明度, 依赖它等于赌运气。
                UnityEngine.UI.Image bg = clone.GetComponent<UnityEngine.UI.Image>();
                if (bg == null)
                {
                    bg = clone.gameObject.AddComponent<UnityEngine.UI.Image>();
                }
                bg.sprite = null;
                bg.color = new Color(0f, 0f, 0f, 0.62f);
                bg.raycastTarget = true;
                bg.enabled = true;
                foreach (UnityEngine.UI.Graphic g in clone.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                {
                    g.raycastTarget = true;
                    g.enabled = true;
                }
                _btn[t] = rt;
                created = true;
            }

            // F8 提示(挂在最后一个按钮右侧, 跟随移动)
            if (_hint == null && _btn[ExtraDifficulty.TierMax] != null)
            {
                GameObject go = new GameObject("ModTierHint", typeof(RectTransform), typeof(Text));
                go.transform.SetParent(_btn[ExtraDifficulty.TierMax], false);
                Text ht = go.GetComponent<Text>();
                Text src = ui.rtsf_BtnNightmare3.GetComponentInChildren<Text>(true);
                ht.font = (src != null && src.font != null) ? src.font
                    : Resources.GetBuiltinResource<Font>("Arial.ttf");
                ht.fontSize = 20;
                ht.color = new Color(1f, 0.85f, 0.35f);
                ht.alignment = TextAnchor.MiddleLeft;
                ht.horizontalOverflow = HorizontalWrapMode.Overflow;
                ht.text = "F8=切换 方向键=挪按钮";
                RectTransform hrt = go.GetComponent<RectTransform>();
                hrt.anchorMin = new Vector2(1f, 0.5f);
                hrt.anchorMax = new Vector2(1f, 0.5f);
                hrt.pivot = new Vector2(0f, 0.5f);
                hrt.anchoredPosition = new Vector2(10f, 0f);
                hrt.sizeDelta = new Vector2(300f, 30f);
                _hint = ht;
            }

            HookOriginalN3(ui);
            RefreshVisibility(ui);
            FollowLayout(ui);
            Diagnose(ui);

            if (created)
            {
                RectTransform vp = ViewportOf(ui);
                EnchantingCoinPlugin.Log.LogInfo(string.Format(
                    "追加难度按钮已创建(置顶Canvas sortingOrder={0}), 视口='{1}'",
                    _topCanvas.sortingOrder, vp != null ? vp.name : "null"));
            }

            // ShowAndSelect 里的 UpdateSelectedDifficulty 在按钮建好之前就跑完了,
            // 这里补刷一次, 让选中框/描述/原生轮盘文字立刻反映上次选的档位。
            if (ExtraDifficulty.Tier != ExtraDifficulty.TierOff)
            {
                ForceRefresh(ui);
            }
        }

        /// <summary>
        /// 布局: 不再跟随原版按钮的当前位置(轮盘 UI 里原版按钮会滑出视口),
        /// 钉在固定的视口(rtsf_Buttons 的父级)上方 —— 卷轴地图下缘的空白纸面,
        /// 不遮任何文字。方向键可微调, 位置自动保存到 ui_overlay_pos.txt。
        /// </summary>
        private static void FollowLayout(UIChapterThrough ui)
        {
            if (ui == null || ui.rtsf_BtnNightmare3 == null || _topCanvas == null)
            {
                return;
            }
            RectTransform vp = ViewportOf(ui);
            Vector3[] c = _corners;
            if (vp != null)
            {
                vp.GetWorldCorners(c);
            }
            else
            {
                ui.rtsf_BtnNightmare3.GetWorldCorners(c);
            }
            // c[0]=左下 c[1]=左上 c[2]=右上 c[3]=右下 (世界坐标, y 向上)
            float w = c[3].x - c[0].x;
            float h = c[1].y - c[0].y;
            if (w <= 0f || h <= 0f)
            {
                return;
            }
            float btnLocalH = ui.rtsf_BtnNightmare3.rect.height;
            float ovScaleY = Mathf.Max(0.0001f, _topCanvas.transform.lossyScale.y);
            float s = (btnLocalH > 0.01f) ? h / (btnLocalH * ovScaleY) : 1f;
            float gap = h * 0.15f;
            RectTransform overlay = _topCanvas.transform as RectTransform;
            if (overlay != null)
            {
                overlay.GetWorldCorners(_overlayCorners);
                float available = _overlayCorners[2].x - c[1].x;
                float rowWidth = ExtraDifficulty.TierMax * w + (ExtraDifficulty.TierMax - 1) * gap;
                if (available > gap && rowWidth > available)
                {
                    float widthScale = available / rowWidth;
                    w *= widthScale;
                    gap *= widthScale;
                    s *= widthScale;
                }
            }
            float rowY = c[1].y + h * 1.9f + _offset.y;
            for (int t = 1; t <= ExtraDifficulty.TierMax; t++)
            {
                if (_btn[t] == null)
                {
                    continue;
                }
                float x = c[1].x + _offset.x + (t - 1) * (w + gap) + w * 0.5f;
                _btn[t].position = new Vector3(x, rowY, c[1].z);
                _btn[t].localScale = new Vector3(s, s, 1f);
                Text lbl = _btnLabel[t];
                if (lbl == null)
                {
                    lbl = _btn[t].GetComponentInChildren<Text>();
                    _btnLabel[t] = lbl;
                }
                if (lbl != null)
                {
                    // 选中高亮: 当前档位金黄, 其余白色
                    lbl.color = (ExtraDifficulty.Tier == t) ? Color.yellow : Color.white;
                }
            }
        }

        private static RectTransform ViewportOf(UIChapterThrough ui)
        {
            if (ui.rtsf_Buttons != null && ui.rtsf_Buttons.parent != null)
            {
                return ui.rtsf_Buttons.parent as RectTransform;
            }
            return null;
        }

        private static readonly Vector3[] _corners = new Vector3[4]; // GetWorldCorners 复用, 避免每帧分配
        private static readonly Vector3[] _overlayCorners = new Vector3[4];
        private static readonly Text[] _btnLabel = new Text[ExtraDifficulty.TierMax + 1];

        /// <summary>置顶层命中诊断: 按钮1中心点上最顶层的 UI 是谁, 被挡时一眼定位。</summary>
        private static void Diagnose(UIChapterThrough ui)
        {
            try
            {
                if (_btn[1] == null)
                {
                    return;
                }
                UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
                if (es == null)
                {
                    EnchantingCoinPlugin.Log.LogInfo("追加难度诊断: EventSystem 未就绪");
                    return;
                }
                Canvas rc = ui.GetComponentInParent<Canvas>();
                Camera cam = (rc != null && rc.renderMode != RenderMode.ScreenSpaceOverlay) ? rc.worldCamera : null;
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, _btn[1].position);
                UnityEngine.EventSystems.PointerEventData ped =
                    new UnityEngine.EventSystems.PointerEventData(es);
                ped.position = sp;
                List<UnityEngine.EventSystems.RaycastResult> hits =
                    new List<UnityEngine.EventSystems.RaycastResult>();
                es.RaycastAll(ped, hits);
                string top = hits.Count > 0 ? hits[0].gameObject.name : "(无命中)";
                EnchantingCoinPlugin.Log.LogInfo(string.Format(
                    "追加难度诊断: 按钮1屏幕点{0} 顶层命中='{1}'{2}", sp, top,
                    hits.Count > 0 && hits[0].gameObject.name.Contains("_Mod") ? " -> 可点击" : " -> 被挡"));
            }
            catch (Exception)
            {
            }
        }

        // ================= 原生轮盘集成 =================
        // 左右箭头(含手柄/键盘输入)把难度切到噩梦3 后继续切, 就进入追加档位;
        // 原生轮盘的"噩梦3"文字会被替换成追加档位。这是除了悬浮按钮和 F8 之外的第三条入口。

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UIChapterThrough), "_RightPerform")]
        internal static void RightPerformPostfix(UIChapterThrough __instance)
        {
            CarouselShift(__instance, 1);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UIChapterThrough), "_LeftPerform")]
        internal static void LeftPerformPostfix(UIChapterThrough __instance)
        {
            CarouselShift(__instance, -1);
        }

        /// <summary>UpdateSelectedDifficulty 是所有选中态刷新的收口, 原生文字覆盖放这里最稳。</summary>
        [HarmonyPostfix]
        [HarmonyPatch(typeof(UIChapterThrough), "UpdateSelectedDifficulty")]
        internal static void SelectedRefreshPostfix(UIChapterThrough __instance)
        {
            ApplyCarouselText(__instance);
        }

        private static void CarouselShift(UIChapterThrough ui, int dir)
        {
            try
            {
                if (ui == null || !ui.gameObject.activeInHierarchy)
                {
                    return;
                }
                // Postfix 在原版移动完之后才跑, 此时 SelectedIndex 已经是 5 ——
                // 必须记"上一次是不是也在噩梦3", 否则从噩梦2 按 ▶ 选噩梦3 的那一下
                // 会被误判成"在噩梦3 上继续切", 直接跳进噩梦4。
                int cur = SelectedIndex(ui);
                bool wasN3 = (_prevIndex == N3Index);
                _prevIndex = cur;
                if (cur != N3Index || !wasN3)
                {
                    return; // 只有"从噩梦3 切到噩梦3"的箭头操作才进追加档位
                }
                int tier = ExtraDifficulty.Tier + dir;
                if (tier < 0 || tier > ExtraDifficulty.TierMax)
                {
                    return; // 越界保持原状
                }
                SetTier(ui, tier);
            }
            catch (Exception)
            {
            }
        }

        private static int SelectedIndex(UIChapterThrough ui)
        {
            try
            {
                FieldInfo f = AccessTools.Field(typeof(UIChapterThrough), "selectedDifficulty");
                if (f == null)
                {
                    return -1;
                }
                object v = f.GetValue(ui);
                return (int)v; // DifficultyType 枚举底层是 int
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private static void ApplyCarouselText(UIChapterThrough ui)
        {
            try
            {
                Text t3 = (_fTextN3 != null) ? _fTextN3.GetValue(ui) as Text : null;
                if (t3 == null)
                {
                    return;
                }
                int tier = ExtraDifficulty.Tier;
                if (tier > 0 && tier <= ExtraDifficulty.TierMax)
                {
                    t3.text = ExtraDifficulty.TierLabel(tier);
                }
                else if (t3.text.EndsWith("噩梦4") || t3.text.EndsWith("噩梦5")
                    || t3.text.EndsWith("噩梦6") || t3.text.EndsWith("噩梦MAX"))
                {
                    // 只在当前显示确实是我们的假文字时才还原 —— _origN3Text 可能
                    // 还没采集到(打开界面时停在别的档位), 此时退回噩梦3 写标准值。
                    t3.text = string.IsNullOrEmpty(_origN3Text) ? "噩梦3" : _origN3Text;
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>F8 循环切换追加难度, 方向键微调按钮位置(自动保存)。</summary>
        private static bool _hiddenForClosedUi;

        internal static void TickHotkeys()
        {
            if (_btn[1] == null)
            {
                return;
            }
            // v3.10.5 修复「游戏中误点透明按钮跳回选难度界面」:
            // 克隆按钮挂在独立置顶层 Canvas 上, 不随原版难度 UI 一起隐藏 —— 选完难度
            // 进了游戏, 三个热区仍全程留在屏幕上, 误点就会走确认开战流程把人拉走。
            // 每帧兜底: 难度 UI 不在活动层级时把按钮整体藏起来(下次 ShowAndSelect 会经
            // RefreshVisibility 重新显示); F8 热键也因此自然失效(按钮隐藏时直接 return)。
            UIChapterThrough ui = _lastUi;
            bool uiAlive = (ui != null && ui.gameObject.activeInHierarchy);
            if (!uiAlive)
            {
                if (!_hiddenForClosedUi)
                {
                    _hiddenForClosedUi = true;
                    for (int t = 1; t <= ExtraDifficulty.TierMax; t++)
                    {
                        if (_btn[t] != null)
                        {
                            _btn[t].gameObject.SetActive(false);
                        }
                    }
                }
                return;
            }
            _hiddenForClosedUi = false;
            if (!_btn[1].gameObject.activeInHierarchy)
            {
                return;
            }
            if (Input.GetKeyDown(KeyCode.F8))
            {
                SetTier(ui, (ExtraDifficulty.Tier + 1) % (ExtraDifficulty.TierMax + 1));
            }
            float dx = 0f, dy = 0f;
            if (Input.GetKeyDown(KeyCode.LeftArrow)) dx -= 8f;
            if (Input.GetKeyDown(KeyCode.RightArrow)) dx += 8f;
            if (Input.GetKeyDown(KeyCode.UpArrow)) dy += 8f;
            if (Input.GetKeyDown(KeyCode.DownArrow)) dy -= 8f;
            if (dx != 0f || dy != 0f)
            {
                _offset += new Vector2(dx, dy);
                SavePosFile();
                FollowLayout(ui);
            }
        }

        private static void SetTier(UIChapterThrough ui, int tier)
        {
            try
            {
                ExtraDifficulty.Tier = tier;
                ExtraDifficulty.Save();
                if (tier != ExtraDifficulty.TierOff)
                {
                    SelectNightmare3(ui);
                }
                ForceRefresh(ui);
                ApplyCarouselText(ui);
                FollowLayout(ui);
                EnchantingCoinPlugin.Log.LogInfo("追加难度切换为: " +
                    ((tier == ExtraDifficulty.TierOff) ? "关" : ExtraDifficulty.TierName));
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("追加难度切换异常: " + e.Message);
            }
        }

        private static string PosFilePath
        {
            get { return System.IO.Path.Combine(BepInEx.Paths.PluginPath, "EnchantingCoinDrop", "ui_overlay_pos.txt"); }
        }

        private static void LoadPosFile()
        {
            if (_posLoaded)
            {
                return;
            }
            _posLoaded = true;
            try
            {
                string txt = System.IO.File.ReadAllText(PosFilePath).Trim();
                string[] p = txt.Split(new[] { ' ', ',', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                float x, y;
                if (p.Length >= 2 && float.TryParse(p[0], out x) && float.TryParse(p[1], out y))
                {
                    _offset = new Vector2(x, y);
                    EnchantingCoinPlugin.Log.LogInfo("追加难度按钮位置微调已加载: " + _offset);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void SavePosFile()
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(PosFilePath);
                if (!string.IsNullOrEmpty(dir))
                {
                    System.IO.Directory.CreateDirectory(dir);
                }
                System.IO.File.WriteAllText(PosFilePath, _offset.x.ToString("0.0") + " " + _offset.y.ToString("0.0"));
            }
            catch (Exception)
            {
            }
        }

        /// <summary>接管原版噩梦3按钮: 当前在追加档位时点它 = 退回原版噩梦3, 而不是直接开战。</summary>
        private static void HookOriginalN3(UIChapterThrough ui)
        {
            if (ui.rtsf_BtnNightmare3 == null)
            {
                return;
            }
            Button btn = ui.rtsf_BtnNightmare3.GetComponent<Button>();
            if (btn == null)
            {
                return;
            }
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(delegate
            {
                if (ExtraDifficulty.Tier != ExtraDifficulty.TierOff)
                {
                    ExtraDifficulty.Tier = ExtraDifficulty.TierOff;
                    ExtraDifficulty.Save();
                    SelectNightmare3(ui);
                }
                else
                {
                    ui._DifficultyClick(N3Index);
                }
            });
        }

        /// <summary>调用原版 private 的 _SelectDifficulty(5): 只切换选中, 不触发开战。</summary>
        private static void SelectNightmare3(UIChapterThrough ui)
        {
            try
            {
                MethodInfo m = AccessTools.Method(typeof(UIChapterThrough), "_SelectDifficulty", new Type[] { typeof(int) });
                if (m != null)
                {
                    m.Invoke(ui, new object[] { N3Index });
                    return;
                }
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("调用 _SelectDifficulty 失败: " + e.Message);
            }
            ui._DifficultyClick(N3Index);
        }

        private static void OnClickTier(UIChapterThrough ui, int tier)
        {
            try
            {
                // v3.10.5: 难度界面没开着时(游戏进行中误触残留热区/兜底失败)一律忽略,
                // 不再走 _DifficultyClick 确认开战流程 —— 那正是"点右下角被传走"的入口。
                if (ui == null || !ui.gameObject.activeInHierarchy
                    || _btn[tier] == null || !_btn[tier].gameObject.activeInHierarchy)
                {
                    return;
                }
                if (ExtraDifficulty.Tier == tier)
                {
                    // 已在该档, 再点一次 = 确认开战(走原版确认流程)
                    ui._DifficultyClick(N3Index);
                    return;
                }
                ExtraDifficulty.Tier = tier;
                ExtraDifficulty.Save();
                SelectNightmare3(ui);
                ForceRefresh(ui);
                EnchantingCoinPlugin.Log.LogInfo("已选择 " + ExtraDifficulty.TierName + " — " + ExtraDifficulty.SettingsSummary());
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("追加难度按钮点击异常: " + e.Message);
            }
        }

        private static void ForceRefresh(UIChapterThrough ui)
        {
            try
            {
                MethodInfo refresh = AccessTools.Method(typeof(UIChapterThrough), "UpdateSelectedDifficulty");
                if (refresh != null)
                {
                    refresh.Invoke(ui, null);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void RefreshVisibility(UIChapterThrough ui)
        {
            bool unlocked = false;
            string reason = "判定异常";
            try
            {
                if (ExtraDifficulty.AlwaysShow != null && ExtraDifficulty.AlwaysShow.Value)
                {
                    unlocked = true;
                    reason = "调试常显开关开着";
                }
                else
                {
                    WorldData wd = DataMgr.selectedWorldData;
                    if (wd == null)
                    {
                        reason = "存档未选中";
                    }
                    else if (wd.finishedDifficulty == null)
                    {
                        reason = "存档无通关记录";
                    }
                    else
                    {
                        // 原版解锁判断是"按通关数量"而不是"按枚举"(UIChapterThrough:
                        // (int)selectedDifficulty < finishedDifficulty.Count, 噩梦3=5)。
                        // 旧存档的通关列表里可能不含 Nightmare3 这个枚举值(枚举变动/存档迁移),
                        // 但原版照样放行 —— 这里必须跟随原版语义, 否则毕业存档反而看不到追加档位。
                        int count = wd.finishedDifficulty.Count;
                        bool hasN3 = wd.finishedDifficulty.Contains(DifficultyType.Nightmare3);
                        unlocked = hasN3 || count > N3Index;
                        reason = "存档通关档位数=" + count + ", 含噩梦3=" + hasN3;
                    }
                }
            }
            catch (Exception e)
            {
                reason = "判定异常: " + e.Message;
            }
            EnchantingCoinPlugin.Log.LogInfo(
                "追加难度按钮: " + reason + " → " + (unlocked ? "显示噩梦4/5/6/MAX" : "隐藏"));
            for (int t = 1; t <= ExtraDifficulty.TierMax; t++)
            {
                if (_btn[t] != null)
                {
                    _btn[t].gameObject.SetActive(unlocked);
                }
            }

            // 存档里可能残留"上次选了追加档位", 但当前档位根本没通关噩梦3 -> 按钮不可见, 标记必须一起清掉
            if (!unlocked && ExtraDifficulty.Tier != ExtraDifficulty.TierOff)
            {
                ExtraDifficulty.Tier = ExtraDifficulty.TierOff;
                ExtraDifficulty.Save();
            }
        }

        /// <summary>
        /// 选到噩梦3 以外的任何一档, 都表示"这次不玩追加档位", 必须清掉标记,
        /// 否则从噩梦2 往回按到噩梦3 时会莫名其妙又变回追加档位。
        /// </summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(UIChapterThrough), "_SelectDifficulty")]
        internal static void SelectPrefix(int difficulty)
        {
            ClearTierIfNotN3(difficulty);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(UIChapterThrough), "_DifficultyClick")]
        internal static void ClickPrefix(int difficulty)
        {
            ClearTierIfNotN3(difficulty);
        }

        private static void ClearTierIfNotN3(int difficulty)
        {
            if (difficulty == N3Index || ExtraDifficulty.Tier == ExtraDifficulty.TierOff)
            {
                return;
            }
            ExtraDifficulty.Tier = ExtraDifficulty.TierOff;
            ExtraDifficulty.Save();
        }

        /// <summary>我们上次追加进描述文本的行(两个文本各一份), 追加新行前先整批移除, 防残留/防重复。</summary>
        private static readonly List<string> _lastAddedP = new List<string>();
        private static readonly List<string> _lastAddedN = new List<string>();

        private static string RemoveOurLines(string text, List<string> ours)
        {
            if (string.IsNullOrEmpty(text) || ours.Count == 0)
            {
                return text ?? "";
            }
            string[] parts = text.Split('\n');
            List<string> kept = new List<string>(parts.Length);
            for (int i = 0; i < parts.Length; i++)
            {
                bool hit = false;
                for (int j = 0; j < ours.Count; j++)
                {
                    if (parts[i] == ours[j])
                    {
                        hit = true;
                        break;
                    }
                }
                if (!hit)
                {
                    kept.Add(parts[i]);
                }
            }
            return string.Join("\n", kept.ToArray());
        }

        /// <summary>选中框跟着对应按钮走, 并重写描述文本里的 Mod 收益说明块。</summary>
        [HarmonyPostfix]
        [HarmonyPatch(typeof(UIChapterThrough), "UpdateSelectedDifficulty")]
        internal static void UpdateSelectedPostfix(UIChapterThrough __instance)
        {
            // 描述块维护: 每次都先移除上次的 Mod 行再写入本次的 —— 档位切换时
            // 旧档位的数值行不会残留, 重复调用也不会滚雪球。
            // (原版描述上半段永远显示噩梦3: 原版 UI 只认 6 档, 选中值停在噩梦3,
            //  这段动不了; Mod 的实际差异全在下面这个醒目的追加块里。)
            try
            {
                string pre = TextMgr.str_DescPrefixSquareSpace;
                int tierNow = ExtraDifficulty.Tier;
                bool modRun = (tierNow >= 1 && tierNow <= ExtraDifficulty.TierMax);

                if (__instance.text_DifficultyDesc_P != null)
                {
                    string body = RemoveOurLines(__instance.text_DifficultyDesc_P.text, _lastAddedP);
                    _lastAddedP.Clear();
                    if (modRun && _btn[tierNow] != null)
                    {
                        _lastAddedP.Add(pre + "━━ Mod追加难度 · " + ExtraDifficulty.TierName + " ━━");
                        List<string> lines = ExtraDifficulty.DescLines();
                        for (int i = 0; i < lines.Count; i++)
                        {
                            _lastAddedP.Add(pre + lines[i]);
                        }
                        _lastAddedP.Add(pre + "以上均为本档实际生效值(可在配置微调)");
                        for (int i = 0; i < _lastAddedP.Count; i++)
                        {
                            body += "\n" + _lastAddedP[i];
                        }
                    }
                    __instance.text_DifficultyDesc_P.text = body;
                }
                if (__instance.text_DifficultyDesc_N != null)
                {
                    string body = RemoveOurLines(__instance.text_DifficultyDesc_N.text, _lastAddedN);
                    _lastAddedN.Clear();
                    if (modRun && _btn[tierNow] != null)
                    {
                        _lastAddedN.Add(pre + "本档由 Mod 追加, 不计入排行榜");
                        _lastAddedN.Add(pre + "收益补偿: 杂物金币/宝箱/精英掉落已按档位上调");
                        for (int i = 0; i < _lastAddedN.Count; i++)
                        {
                            body += "\n" + _lastAddedN[i];
                        }
                    }
                    __instance.text_DifficultyDesc_N.text = body;
                }
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("追加难度描述文本异常: " + e.Message);
            }

            int tier = ExtraDifficulty.Tier;
            if (tier == ExtraDifficulty.TierOff || tier > ExtraDifficulty.TierMax || _btn[tier] == null)
            {
                return;
            }
            try
            {
                __instance.rtsf_DifficultySelected.position = _btn[tier].position;
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("追加难度描述文本异常: " + e.Message);
            }
        }
    }
}
