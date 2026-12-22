using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace EnchantingCoinDrop
{
    /// <summary>
    /// 房间里的"杂物"掉落：木箱、野莓丛。
    ///
    /// 原版一共只有 4 个托管出口（全在 OutputMgr，静态方法、无 Burst）：
    ///   GetRewardD1_T0   木箱(主题0)  安全箱研究值 + 15%  → 金币1 / 水晶 / 古血 / 核心
    ///   GetRewardD1_T3   木箱(主题3)  15%                → 金币1（第9章起金币5）
    ///   GetRewardD4_T3   野莓(主题3)  野莓研究值          → 回血5
    ///   GetRewardD1_T10  木箱(主题10) 20%                → 金币1/5
    /// 另有 DOTS 分支（Destructible1_T3Job / Destructible4_T3Job，Burst 编译）
    /// 走 OutputMgr_Dots 自己掷骰，Harmony 改不到，所以补一个"房间加载后重掷"的兜底。
    ///
    /// 概率语义：原版判定的结果不动（研究加成继续生效），没掉时再独立掷一次，
    /// 所以实际掉率 = 原版 + (1-原版)×额外值，比单纯覆盖更不容易把研究收益作废。
    /// </summary>
    internal static class RoomLoot
    {
        internal static ConfigEntry<bool> Enable;
        internal static ConfigEntry<int> WoodExtra;
        internal static ConfigEntry<int> WoodItem;
        internal static ConfigEntry<int> BerryExtra;
        internal static ConfigEntry<int> BerryItem;

        internal static ConfigEntry<bool> EpicEggEnable;
        internal static ConfigEntry<int> EpicEggChance;
        internal static ConfigEntry<int> EpicEggMax;
        internal static ConfigEntry<bool> EpicEggIncludeEmpty;
        internal static ConfigEntry<int> EggFallback;
        internal static ConfigEntry<bool> EggFallbackHiddenToo;
        internal static ConfigEntry<bool> EggLuckEnable;
        internal static ConfigEntry<bool> EggForcePoolEmpty;

        internal static ConfigEntry<bool> EggSoundEnable;
        internal static ConfigEntry<float> EggSoundVolume;
        internal static ConfigEntry<string> EggSoundFile;

        internal static ConfigEntry<bool> DecorCoinEnable;
        internal static ConfigEntry<int> DecorCoinBoost;

        /// <summary>噩梦4/5/6 的杂物最终掉落率(%), 每高一档 +10。0 = 不启用。</summary>
        internal static ConfigEntry<int> NightmareDropRate;

        /// <summary>金币面额: 11=1 枚 12=5 枚 13=50 枚。游戏只有这三档。</summary>
        private const int CoinId1 = 11;
        private const int CoinId5 = 12;
        private const int CoinId50 = 13;

        /// <summary>原版木箱的默认掉落物（金币×1）。改外观判定要用它做基准，不能随便动。</summary>
        internal const int VanillaWoodItem = 11;
        internal const int VanillaBerryItem = 31;

        internal static void BindConfig(ConfigFile config)
        {
            Enable = config.Bind("Loot", "Enable", true,
                "房间里的木箱 / 野莓丛掉落调整总开关。false = 完全按原版(含安全箱、野莓的研究加成)。");

            WoodExtra = config.Bind("Loot", "WoodBoxExtraChance", 15,
                new ConfigDescription(
                    "木箱在\"原版判定之外\"再额外掉一次的概率(百分点)。"
                    + "原版基础是 15%(主题0 是 安全箱研究值+15%), 填 15 表示大约再翻一倍; 0 = 只改掉落物不改概率。",
                    new AcceptableValueRange<int>(0, 100)));

            WoodItem = config.Bind("Loot", "WoodBoxItemId", 11,
                new ConfigDescription(
                    "木箱掉什么(资源ID)。11=金币1 12=金币5 13=金币50 21=钥匙1 22=钥匙2 "
                    + "31=回血5 32=回血10 33=回血30 41=护盾5 42=护盾10 43=护盾30 "
                    + "101/102/103=魔法水晶1/2/3 111/112/113=古血1/2/3 121=混沌核心。0=不掉。",
                    new AcceptableValueRange<int>(0, 133)));

            BerryExtra = config.Bind("Loot", "BerryExtraChance", 20,
                new ConfigDescription(
                    "野莓丛在\"原版判定之外\"再额外结一次果的概率(百分点)。"
                    + "原版基础由 野莓 研究决定(0~100%), 填 20 表示没研究时也有 20% 能摘到。",
                    new AcceptableValueRange<int>(0, 100)));

            // v3.10.7: 树/草/柱子这类装饰物, 原版只掉 1 枚金币(15% 概率)。
            // 这里只把"面额"换大, 掉落概率、掉落物类型、彩蛋逻辑全部不动。
            DecorCoinEnable = config.Bind("Loot", "DecorCoinEnable", true,
                "杂物金币成堆: 树木/杂草/柱子这些装饰物原版只掉 1 枚金币, 开 = 按章节和噩梦档位"
                + "加权换成 5 枚 / 50 枚的金币堆(游戏金币只有 1/5/50 三种面额, 没有中间值)。"
                + "关 = 完全按原版只掉 1 枚。真木箱/野莓丛不受影响。");

            DecorCoinBoost = config.Bind("Loot", "DecorCoinBoost", 30,
                new ConfigDescription(
                    "金币堆强度(百分比), 在\"章节+噩梦档位\"权重表之上再整体缩放。"
                    + "30 = 默认(v3.10.11 起: 掉率拉高后把面额压下来, 让整局收益减半); "
                    + "100 = v3.10.10 及以前的旧默认; 150 = 大堆更常见; 0 = 等同原版 1 枚。",
                    new AcceptableValueRange<int>(0, 300)));

            // v3.10.9: 噩梦4/5/6 的杂物掉率单独抬到 60% 起(原版 15%)。
            // 只影响"打了会不会掉", 不碰掉落物类型; 原版噩梦1/2/3 与普通难度完全不变。
            NightmareDropRate = config.Bind("Loot", "NightmareDropRate", 85,
                new ConfigDescription(
                    "噩梦4/5/6 里杂物(木箱/野莓/树/草)的最终掉落率(%): 填 85 = 噩梦4 有 85% 的杂物"
                    + "会掉东西, 噩梦5 自动 +10, 噩梦6 再 +10(即 85/95/100, 超过 100 按 100 算)。"
                    + "原版是 15%(野莓看研究值), 普通难度与噩梦1/2/3 不受影响。"
                    + "100 = 每个杂物都掉; 0 = 关掉这个加成, 回到 WoodBoxExtraChance 那套。",
                    new AcceptableValueRange<int>(0, 100)));

            BerryItem = config.Bind("Loot", "BerryItemId", 31,
                new ConfigDescription(
                    "野莓丛掉什么(资源ID, 取值同木箱)。默认 31=回血5, 改成 32/33 就是大药。",
                    new AcceptableValueRange<int>(0, 133)));

            EpicEggEnable = config.Bind("Loot", "EpicEggEnable", true,
                "杂物彩蛋开关: 房间里那些木箱 / 野莓丛, 打碎时有几率掉出**史诗遗物**"
                + "(就是遗物房/血祭房那种紫色史诗, 走游戏自己的遗物池, 每局数量有限, 抽完就不再出)。"
                + "彩蛋在\"打碎的那一刻\"判定, 所以玩家没碰的箱子不会白扣遗物。");

            EpicEggChance = config.Bind("Loot", "EpicEggChance", 1,
                new ConfigDescription(
                    "杂物彩蛋概率(百分点)。1 = 打碎一个杂物有 1% 机会开出史诗遗物。"
                    + "开启 EggLuckEnable 时这个值是\"公示概率\", 实际手感由软保底机制调节(见该项说明)。",
                    new AcceptableValueRange<int>(0, 100)));

            EpicEggMax = config.Bind("Loot", "EpicEggMaxPerRun", 2,
                new ConfigDescription(
                    "每局最多出几个彩蛋遗物(0=不限)。默认 2, 防止一局刷出一堆史诗把难度打穿。",
                    new AcceptableValueRange<int>(0, 99)));

            EpicEggIncludeEmpty = config.Bind("Loot", "EpicEggIncludeEmpty", true,
                "彩蛋是否也参与\"原版判空\"的杂物(木箱/野莓丛里本来啥都没有的那种)。"
                + "开 = 打碎任何杂物都有 1% 机会开出史诗; 关 = 只有本来就有货的杂物才可能出史诗。");

            EggFallback = config.Bind("Loot", "EggFallbackItemId", 13,
                new ConfigDescription(
                    "遗物池被抽干后再触发彩蛋时改掉什么。13 = 金币x50(最大的金币堆); "
                    + "999 = 官方隐藏物品《神奇的东西》(正常游玩拿不到, 原版池空时才出现的兜底遗物); "
                    + "其他资源 ID 取值同木箱; 0 = 池空后彩蛋直接放弃。",
                    new AcceptableValueRange<int>(0, 999)));

            EggFallbackHiddenToo = config.Bind("Loot", "EggFallbackHiddenToo", true,
                "池空回退时是否\"外加\"一个官方隐藏物品《神奇的东西》(id 999)。"
                + "开 = 金币堆 + 隐藏物品一起掉(仅打碎杂物的托管路径生效); 关 = 只掉回退物品。"
                + "注意: 每局史诗池 22 个, 默认 EpicEggMaxPerRun 限制下根本抽不空, 此项极少触发。");

            // 测试专用开关: 正常游玩永远别开(会让彩蛋再也出不了真遗物)。
            // 用途: 验证"遗物池被抽干后的回退表现"(金币堆 + 附赠 999 + 音效)是否正常,
            // 不用真去把 22 个史诗抽完。测试配方:
            //   EggForcePoolEmpty = true
            //   EpicEggChance     = 100
            //   EggLuckEnable     = false   (关掉软保底, 公示概率 100% 每发必中)
            //   EpicEggMaxPerRun  = 0       (不限次数)
            // 这样每打碎一个杂物都走一遍"池空回退"完整路径, 测完记得全部改回默认。
            EggForcePoolEmpty = config.Bind("Loot", "EggForcePoolEmpty", false,
                "【测试用】强制把每次彩蛋判定按\"遗物池已抽空\"处理, 直接走回退路径"
                + "(掉 EggFallbackItemId + 附赠《神奇的东西》+ 音效), 不再抽真实遗物。"
                + "想逐个验证回退: 本项 true + EpicEggChance=100 + EggLuckEnable=false, "
                + "每打碎一个杂物都会触发一次。平时务必保持 false, 否则彩蛋出不了真史诗。");

            EggLuckEnable = config.Bind("Loot", "EggLuckEnable", true,
                "彩蛋概率手感调节(软保底)。开 = 实际概率由多层隐藏状态机调节:"
                + "本局第一彩蛋在开局几个杂物内以较高概率落地(未中逐次递增), "
                + "第二彩蛋在中期以慢速保底出现, 残血打杂物有额外的\"救场\"倾向, "
                + "并且每局会暗中抽取不同的\"运势档位\"、结合历史战绩微调整局运气, "
                + "让手感自然、无规律可循。关 = 严格按 EpicEggChance 的公示概率掷骰。"
                + "详细概率模型见源码 RunLuck / EggTier 类注释(只写给改代码的人)。");

            EggSoundEnable = config.Bind("Loot", "EggSoundEnable", true,
                "彩蛋音效开关: 掉出史诗遗物(或池空回退物品)时播放一段\"太古传奇\"风格的圣光钟声。"
                + "想换成暗黑2/3原版音效, 把自己的 wav(16bit PCM) 放到 "
                + "BepInEx/plugins/EnchantingCoinDrop/egg_sound.wav 覆盖即可。");

            EggSoundVolume = config.Bind("Loot", "EggSoundVolume", 1.0f,
                new ConfigDescription(
                    "彩蛋音效音量(0~3, 超过 1 会放大增益, 想震天响就拉满)。",
                    new AcceptableValueRange<float>(0f, 3f)));

            EggSoundFile = config.Bind("Loot", "EggSoundFile", "",
                "音效文件路径。留空 = 用默认的 BepInEx/plugins/EnchantingCoinDrop/egg_sound.wav。"
                + "填绝对路径可用任意位置的 wav(需 16bit PCM); ogg/mp3 不支持。");
        }

        internal static bool On { get { return Enable == null || Enable.Value; } }

        private static float Rate(ConfigEntry<int> entry)
        {
            return (entry != null) ? Mathf.Clamp(entry.Value, 0, 100) / 100f : 0f;
        }

        private static int ItemOf(ConfigEntry<int> entry, int fallback)
        {
            int v = (entry != null) ? entry.Value : fallback;
            return (v < 0) ? fallback : v;
        }

        internal static float WoodRate { get { return Rate(WoodExtra); } }
        internal static float BerryRate { get { return Rate(BerryExtra); } }
        internal static int WoodItemId { get { return ItemOf(WoodItem, VanillaWoodItem); } }
        internal static int BerryItemId { get { return ItemOf(BerryItem, VanillaBerryItem); } }

        internal static bool IsCoin(int id)
        {
            return id == CoinId1 || id == CoinId5 || id == CoinId50;
        }

        /// <summary>噩梦档的最终掉落率目标(%): 噩梦4=NightmareDropRate, 噩梦5/6 各 +10。</summary>
        internal static int NightmareDropPercent()
        {
            // 用 UI 版档位判定: 难度界面不是 Battle 场景, Active 恒 false,
            // 用 Active 会把 60/70/80 显示成"没有加成"。
            int t = DecorTierUi();
            if (t <= 0 || NightmareDropRate == null || NightmareDropRate.Value <= 0)
            {
                return 0;
            }
            return Mathf.Clamp(NightmareDropRate.Value + (t - 1) * 10, 1, 100);
        }

        /// <summary>
        /// 把"最终掉落率"反算成"原版没掉时再掷一次"的概率。
        /// 原版掉率是 baseRate, 额外掷一次 p 之后 最终 = baseRate + (1-baseRate)×p,
        /// 所以 p = (target - baseRate) / (1 - baseRate)。
        /// baseRate 取保守下限(木箱 0.15 / 野莓 0), 所以实际掉率只会比配置值更高, 不会更低。
        /// 返回值 &lt; 0 表示"这次不要覆盖", 调用方回退到原配置(WoodBoxExtraChance / BerryExtraChance)。
        /// </summary>
        internal static float NightmareExtraRate(float baseRate)
        {
            int target = NightmareDropPercent();
            if (target <= 0)
            {
                return -1f;
            }
            float t = target / 100f;
            return Mathf.Clamp01((t - baseRate) / Mathf.Max(0.01f, 1f - baseRate));
        }

        internal static float WoodScanRate
        {
            get
            {
                float r = NightmareExtraRate(0.15f);
                return (r < 0f) ? WoodRate : r;
            }
        }

        internal static float BerryScanRate
        {
            get
            {
                float r = NightmareExtraRate(0f);
                return (r < 0f) ? BerryRate : r;
            }
        }

        private static ItemInfo Make(int id)
        {
            return (id <= 0) ? default(ItemInfo) : new ItemInfo(ItemType.Resource, id);
        }

        // ---------------- 杂物金币成堆 (v3.10.7 / 分档 v3.10.8) ----------------

        /// <summary>
        /// 金币面额权重表 [档位, 章节段] = 掉出该面额的概率。
        ///
        /// 游戏金币只有 1 / 5 / 50 三种面额(ResourceConfig id 11/12/13), 没有 10/20/100,
        /// 所以"给更多金币"只能靠提高 5 枚堆 / 50 枚堆的出现率, 这也是唯一不新增实体的改法。
        ///
        /// 行 = 档位: 0=原版噩梦3及以下(温和), 1=噩梦4, 2=噩梦5, 3=噩梦6
        /// 列 = 章节段: 0=第1-2章, 1=第3-4章, 2=第5-6章, 3=第7-8章, 4=第9-10章
        ///
        /// 单次面额期望 = 1 + 4×p5 + 49×p50, 但这**不是**玩家实际收益 ——
        /// 实际收益还要乘掉落率(噩梦4/5/6 = 85/95/100%, 原版 15%)。
        /// v3.10.11 起 DecorCoinBoost 默认 30, 面额期望 = 1 + (表中值-1)×0.3。
        ///              单次面额(枚)                每个杂物平均(枚)
        ///   噩梦4   2.2 → 3.0 → 3.8 → 4.6 → 5.4    1.3 → 1.8 → 2.3 → 2.8 → 3.3
        ///   噩梦5   3.5 → 4.3 → 5.1 → 5.9 → 7.2    2.5 → 3.0 → 3.6 → 4.2 → 5.0
        ///   噩梦6   4.8 → 5.6 → 6.4 → 7.7 → 8.4    3.9 → 4.5 → 5.1 → 6.2 → 6.7
        /// 对照旧版(15% 掉率): 噩梦6 第9-10章 = 0.15×16.7 ≈ 2.5 枚/杂物,
        /// 现在是 0.80×8.4 ≈ 6.7 枚/杂物 —— 单次面额变小了, 但打得勤, 总量翻倍。
        /// 想整体调轻/调重不用改这张表, 调 [Loot] DecorCoinBoost 百分比即可。
        /// </summary>
        private static readonly float[,] DecorP5 =
        {
            { 0.25f, 0.45f, 0.60f, 0.60f, 0.60f },   // 档位0 原版噩梦3: 面额 2.0 / 3.8 / 5.9 / 5.9 / 5.9
            { 0.18f, 0.26f, 0.33f, 0.41f, 0.49f },   // 档位1 噩梦4:     面额 2.2 / 3.0 / 3.8 / 4.6 / 5.4
            { 0.26f, 0.34f, 0.42f, 0.50f, 0.56f },   // 档位2 噩梦5:     面额 3.5 / 4.3 / 5.1 / 5.9 / 7.2
            { 0.34f, 0.42f, 0.50f, 0.57f, 0.62f }    // 档位3 噩梦6:     面额 4.8 / 5.6 / 6.4 / 7.7 / 8.4
        };

        private static readonly float[,] DecorP50 =
        {
            { 0.00f, 0.02f, 0.05f, 0.05f, 0.05f },
            { 0.01f, 0.02f, 0.03f, 0.04f, 0.05f },
            { 0.03f, 0.04f, 0.05f, 0.06f, 0.08f },
            { 0.05f, 0.06f, 0.07f, 0.09f, 0.10f }
        };

        /// <summary>章节段: 0=第1-2章 … 4=第9-10章(第9章起原版自己就升到 5 枚)。</summary>
        internal static int DecorBand()
        {
            int stage = 1;
            try
            {
                stage = BattleMgr.Inst.CurrentStage;
            }
            catch (Exception)
            {
            }
            if (stage <= 2)
            {
                return 0;
            }
            if (stage <= 4)
            {
                return 1;
            }
            if (stage <= 6)
            {
                return 2;
            }
            if (stage <= 8)
            {
                return 3;
            }
            return 4;
        }

        /// <summary>档位: 0=原版噩梦3及以下, 1~3=噩梦4/5/6。</summary>
        private static int DecorTier()
        {
            try
            {
                return ExtraDifficulty.Active ? Mathf.Clamp(ExtraDifficulty.Tier, 0, 3) : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>
        /// 档位(界面显示用)。这里不能看 Active —— 难度选择界面 / 营地都不是 Battle 场景,
        /// Active 恒为 false, 会把"噩梦6 的期望"显示成原版的。只要求这一局选了追加档位。
        /// </summary>
        private static int DecorTierUi()
        {
            try
            {
                return ExtraDifficulty.IsEnabled ? Mathf.Clamp(ExtraDifficulty.Tier, 0, 3) : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>
        /// 当前档位下"砸掉一个杂物平均能得几枚金币" = 单次面额 × 掉落率。
        /// 难度界面直接显示这个数, 玩家不用自己拿掉率去乘。
        ///
        /// v3.10.12: 修正 —— 上一版忘了乘 DecorCoinBoost, boost=30 时界面按 boost=100
        /// 显示, 比实际虚高 3 倍多(噩梦6 第9-10章 显示 8 枚, 实际只有 3.2 枚)。
        /// </summary>
        internal static float DecorCoinExpect(int band)
        {
            if (DecorCoinEnable == null || !DecorCoinEnable.Value)
            {
                return 1f;
            }
            int t = DecorTierUi();
            int b = Mathf.Clamp(band, 0, 4);
            float face = 1f + 4f * DecorP5[t, b] + 49f * DecorP50[t, b];
            float boost = Mathf.Clamp((DecorCoinBoost != null) ? DecorCoinBoost.Value : 100, 0, 300) / 100f;
            float perDrop = 1f + (face - 1f) * boost;
            int rate = NightmareDropPercent();
            // 档位 0 走原版 15% 掉率(界面只在噩梦档显示, 这里只是兜底)
            float dropRate = (rate > 0) ? (rate / 100f) : 0.15f;
            return perDrop * dropRate;
        }

        /// <summary>
        /// 按"章节 + 噩梦档位"加权抽一个金币面额。
        /// 只影响"本来就是金币"的那 15% 掉落, 不会凭空造掉落, 也不影响箱子/彩蛋。
        /// </summary>
        internal static int DecorCoinId()
        {
            if (DecorCoinEnable == null || !DecorCoinEnable.Value)
            {
                return CoinId1;
            }
            int t = DecorTier();
            int b = DecorBand();
            float p5 = DecorP5[t, b];
            float p50 = DecorP50[t, b];

            float boost = Mathf.Clamp((DecorCoinBoost != null) ? DecorCoinBoost.Value : 100, 0, 300) / 100f;
            p5 = Mathf.Clamp01(p5 * boost);
            p50 = Mathf.Clamp01(p50 * boost);
            if (p5 + p50 > 0.95f)
            {
                p5 = Mathf.Max(0f, 0.95f - p50);
            }

            float r = UnityEngine.Random.value;
            if (r < p50)
            {
                return CoinId50;
            }
            if (r < p50 + p5)
            {
                return CoinId5;
            }
            return CoinId1;
        }

        /// <summary>装饰物的金币掉落换成成堆面额; 其它物品原样返回。</summary>
        internal static ItemInfo ApplyDecorCoin(ItemInfo item, bool decor)
        {
            if (!decor || item.id != VanillaWoodItem)
            {
                return item;
            }
            int id = DecorCoinId();
            return (id == item.id) ? item : new ItemInfo(ItemType.Resource, id);
        }

        // ---------------- 史诗遗物彩蛋 ----------------

        private static int _eggCount;

        /// <summary>
        /// v3.10.5 玩家反馈: 第一关的树木/杂草也被当成了"木箱/莓果丛", 随便打两下就把
        /// 每局 22 个的史诗遗物池抽完了。根因(反编译核对): 游戏里"会掉东西的可破坏物"
        /// 与"纯装饰可破坏物"共用同一批 Destructible1_T0/T3、Destructible4_T3 类,
        /// 树/柱子/枯木/花草/海草全走同一条掉落代码 —— 原版给它们 15% 金币概率是设计如此,
        /// 但"史诗遗物彩蛋"不该跟着上。按单位 id 黑名单排除纯装饰物
        /// (id 与名字核实自 UnitConfig.txt / TextConfig_Unit.txt: 10306=T3树 等)。
        /// </summary>
        private static readonly HashSet<int> EggBannedUnits = new HashSet<int>
        {
            10306, 10307, 10308, 10309,   // T3树 / 树干 / 树干粗 / T16枯树
            10311, 10312,                 // T8柱子 / T9柱子
            10201, 10202, 10209,          // 枯木横 / 枯木竖 / T28路障
            10802,                        // 蜡烛立柱
            11201, 11202,                 // 椅子(横平/竖直)
            11901, 11902,                 // 挺进地牢_桌子(横/竖)
            30704,                        // 挺进地牢_易碎物_板凳
            11501,                        // 血祭房旗帜
            30101, 30102, 30103,          // 易碎物: 花草 / 魔法草 / 枯草
            30601,                        // 易碎物: 血管
            30801, 30802,                 // 易碎物: 海草 / 珊瑚
            800301                        // 营地花草
        };

        /// <summary>
        /// 这个单位能不能出史诗遗物彩蛋(托管打碎路径)。
        /// 读不到单位 id 时放行 —— 宁可多给真箱子机会, 不能误伤彩蛋本体。
        /// </summary>
        internal static bool EggAllowedUnit(UnitBase unit)
        {
            try
            {
                int id = unit.myPpt.unitCfg.id;
                return !EggBannedUnits.Contains(id);
            }
            catch (Exception)
            {
                return true;
            }
        }

        /// <summary>DOTS 重掷路径的同款判定(按实体读 UnitProperty_Dots)。</summary>
        internal static bool EggAllowedUnitId(EntityManager em, Entity e)
        {
            try
            {
                if (!em.HasComponent<UnitProperty_Dots>(e))
                {
                    return true;
                }
                int id = em.GetComponentData<UnitProperty_Dots>(e).unitCfg.id;
                return !EggBannedUnits.Contains(id);
            }
            catch (Exception)
            {
                return true;
            }
        }

        /// <summary>
        /// 启动自检: Harmony 把补丁挂上只说明"目标方法找到了",
        /// 但字段名写错、遗物池入口签名变了这类问题要到运行时才会炸。
        /// 这里在 Mod 加载时就探一遍, 失败直接写进日志, 不用等玩家去打箱子才发现。
        /// </summary>
        internal static void SelfCheck()
        {
            int ok = 0;
            int total = 0;
            total++; try { AccessTools.FieldRefAccess<Destructible1_T0, ItemInfo>("rewardItemInfo"); ok++; } catch (Exception) { }
            total++; try { AccessTools.FieldRefAccess<Destructible1_T3, ItemInfo>("rewardItemInfo"); ok++; } catch (Exception) { }
            total++; try { AccessTools.FieldRefAccess<Destructible4_T3, ItemInfo>("rewardItemInfo"); ok++; } catch (Exception) { }
            total++; try { if (AccessTools.Method(typeof(BattleData), "GetRelicFromPool") != null) ok++; } catch (Exception) { }
            total++; try { if (AccessTools.Method(typeof(OutputMgr), "GetRewardD1_T10") != null) ok++; } catch (Exception) { }
            total++; try { if (AccessTools.Method(typeof(SpecialObj205), "SO205PlayerEntered") != null) ok++; } catch (Exception) { }

            if (ok == total)
            {
                EnchantingCoinPlugin.Log.LogInfo(
                    "杂物彩蛋落点自检: " + ok + "/" + total + " 项通过（字段/遗物池入口/主题10出口/通关触发器）");
            }
            else
            {
                EnchantingCoinPlugin.Log.LogWarning(
                    "杂物彩蛋落点自检: " + ok + "/" + total + " 项通过，游戏更新后可能需要调整落点");
            }
        }

        internal static bool EggOn { get { return EpicEggEnable == null || EpicEggEnable.Value; } }

        /// <summary>本局已掉出的彩蛋数(RunLuck 用来切阶段)。</summary>
        internal static int EggCount { get { return _eggCount; } }

        internal static bool EggIncludeEmpty
        {
            get { return EpicEggIncludeEmpty == null || EpicEggIncludeEmpty.Value; }
        }

        internal static int EggChance
        {
            get { return (EpicEggChance != null) ? Mathf.Clamp(EpicEggChance.Value, 0, 100) : 0; }
        }

        /// <summary>
        /// 杂物彩蛋: 把一个杂物的掉落换成史诗遗物。
        ///
        /// 只在"这个杂物确实会掉落东西"时才判定 —— 也就是 origin.id != 0
        /// (或者 allowEmpty = true 时, 连原版判空的杂物也一起参与)。
        ///
        /// atBreak: 本次判定是否发生在"玩家打碎杂物的那一刻"
        /// (托管 AfterDead / 主题10出口 = true; 进房扫描 = false)。
        /// 只有打碎时刻才允许附赠 999《神奇的东西》—— 进房扫描时箱子还没被碰,
        /// 提前把隐藏物品掉在地上会穿帮。
        ///
        /// 遗物走的是游戏自己的遗物池(BattleData.GetRelicFromPool), 和遗物房 / 血祭房
        /// 完全同一条来源, 所以抽到的东西、扣池、图鉴解锁都是原版行为。
        /// 每局 Epic 池 22 个, EpicEggMaxPerRun 限制下不可能抽空 —— 遗物房/BOSS 房绝对安全。
        /// 池空(仅极限配置下)按 EggFallbackItemId 回退, 开 EggFallbackHiddenToo 时
        /// 额外在玩家脚边掉一个 999《神奇的东西》。
        /// 概率由 RunLuck 提供(软保底手感调节), 见 RunLuck 类注释里的完整概率模型。
        /// </summary>
        internal static bool TryEpicEgg(ref ItemInfo origin, bool allowEmpty, bool atBreak)
        {
            if (origin.id == 0 && !allowEmpty)
            {
                return false;
            }
            if (!EggOn || !On)
            {
                return false;
            }
            int chance = RunLuck.CurrentChance();
            if (chance <= 0)
            {
                return false;
            }
            int max = (EpicEggMax != null) ? Mathf.Max(0, EpicEggMax.Value) : 0;
            if (max > 0 && _eggCount >= max)
            {
                return false;
            }
            if (UnityEngine.Random.Range(0, 100) >= chance)
            {
                return false;
            }
            int id;
            // 测试开关: EggForcePoolEmpty=true 时不碰真实遗物池, 直接按"池空"处理,
            // 让回退路径(金币堆 + 附赠 999 + 音效)可以随时人工复现, 不用真抽完 22 个。
            bool forceEmpty = (EggForcePoolEmpty != null && EggForcePoolEmpty.Value);
            if (forceEmpty)
            {
                id = 0;
                EnchantingCoinPlugin.Log.LogInfo(
                    "杂物彩蛋: 测试模式(EggForcePoolEmpty), 本次判定强制按遗物池已抽空处理");
            }
            else
            {
                try
                {
                    if (PlayerMgr.Inst == null || PlayerMgr.Inst.BaData == null)
                    {
                        return false;
                    }
                    BattleData run = PlayerMgr.Inst.BaData;
                    // 初始房打草还可能单独触发杂物彩蛋，同样排除重启之钥。
                    id = ExtraDifficulty.IsNightmareMax && run.currentStage == 1 && run.currentLevel == 0
                        ? run.GetRelicFromPool(ItemDropType.Epic, new[] { IDMgr.Relic_RestartKey })
                        : run.GetRelicFromPool(ItemDropType.Epic);
                }
                catch (Exception e)
                {
                    EnchantingCoinPlugin.Log.LogWarning("杂物彩蛋抽遗物异常: " + e.Message);
                    return false;
                }
            }
            if (id <= 0 || id == 999)
            {
                // 池空: 每局的史诗遗物被遗物房/血祭房/商店拿光了(999 是原版池空占位)。
                // 按配置回退: 默认 13 = 金币x50(最大的金币堆), 0 = 放弃。
                int fb = ItemOf(EggFallback, 13);
                if (fb <= 0)
                {
                    return false;
                }
                _eggCount++;
                origin = new ItemInfo(ItemType.Resource, fb);
                // 外加一个官方隐藏物品《神奇的东西》(仅打碎时刻, 掉在玩家脚边,
                // 不和金币堆重叠)。此刻音效还没挂 pending, 不会误触发收口。
                if (atBreak && (EggFallbackHiddenToo == null || EggFallbackHiddenToo.Value))
                {
                    DropHiddenGift();
                }
                EnchantingCoinPlugin.Log.LogInfo(string.Format(
                    "杂物彩蛋: 遗物池已抽空, 第 {0} 次改为掉落资源(id={1})", _eggCount, fb));
                EggSound.MarkPending(true, fb);
                RunLuck.OnEggHit();
                return true;
            }
            _eggCount++;
            origin = new ItemInfo(ItemType.Relic, id);
            EnchantingCoinPlugin.Log.LogInfo(string.Format(
                "杂物彩蛋: 第 {0} 个史诗遗物(id={1}) 从杂物里掉了出来", _eggCount, id));
            EggSound.MarkPending(false, 0);
            RunLuck.OnEggHit();
            return true;
        }

        /// <summary>
        /// 池空回退时的附赠: 官方隐藏物品《神奇的东西》(Relic 999)。
        /// 原版遗物房池空时也是把它发给玩家, 走同一条安全路径;
        /// 掉在玩家脚边偏右, 避免和金币堆完全重叠。
        /// </summary>
        private static void DropHiddenGift()
        {
            try
            {
                QuickCreateSystem qcs = QuickCreateSystem.Inst;
                if (qcs == null || PlayerMgr.Inst == null)
                {
                    return;
                }
                Vector2Int room = (LevelMgr.Inst != null) ? LevelMgr.Inst.CurrentRoomMapPos : new Vector2Int(0, 0);
                Vector3 at = PlayerMgr.Inst.PlayerPoint + new Vector3(0.8f, 0.2f, 0f);
                qcs.CreateItem(room, new ItemInfo(ItemType.Relic, 999), at);
                EnchantingCoinPlugin.Log.LogInfo("杂物彩蛋: 附赠官方隐藏物品《神奇的东西》(999)");
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("杂物彩蛋附赠隐藏物品异常: " + e.Message);
            }
        }

        /// <summary>
        /// 原来的 Apply 不带彩蛋(会被 Burst Job 的调用路径碰到, 那里不能碰托管遗物池),
        /// 需要彩蛋的托管路径显式传 allowEgg: true; atBreak 表示这次判定
        /// 是否发生在"打碎时刻"(决定附赠隐藏物品等行为)。
        /// </summary>
        internal static ItemInfo Apply(ItemInfo origin, float extra, int itemId, bool allowEgg, bool atBreak, bool keepNonCoin = false)
        {
            ItemInfo result;
            if (origin.id != 0)
            {
                // v3.10.9: 配置目标是金币时, 原版掉的非金币物品(回血/钥匙/水晶)原样保留,
                // 只替换"本来就是金币"的条目 —— 防止游戏版本给木箱加新掉落时被整锅统一掉。
                // 配置目标不是金币(31/33/0)时仍然统一替换: 那是玩家明确要"木箱掉这个"。
                bool keep = keepNonCoin && IsCoin(itemId) && !IsCoin(origin.id);
                result = (keep || itemId == origin.id) ? origin : Make(itemId);
            }
            else if (extra <= 0f || UnityEngine.Random.value >= extra)
            {
                result = origin;
            }
            else
            {
                result = Make(itemId);
            }
            if (allowEgg)
            {
                TryEpicEgg(ref result, EggIncludeEmpty, atBreak);
            }
            return result;
        }

        /// <summary>
        /// 只决定"掉不掉"，不改物品（木箱 T0 的返回值同时决定箱子外观，
        /// 改成 12/13 会让木箱变成铁箱，所以这一档只允许 0 或 11）。
        /// </summary>
        internal static ItemInfo ApplyChanceOnly(ItemInfo origin, float extra)
        {
            if (origin.id != 0)
            {
                return origin;
            }
            if (extra <= 0f || UnityEngine.Random.value >= extra)
            {
                return origin;
            }
            return new ItemInfo(ItemType.Resource, VanillaWoodItem);
        }

        // ---------------- DOTS 兜底 ----------------

        private static readonly HashSet<Entity> _doneWood = new HashSet<Entity>();
        private static readonly HashSet<Entity> _doneBerry = new HashSet<Entity>();

        internal static void ResetRun()
        {
            _doneWood.Clear();
            _doneBerry.Clear();
            _eggCount = 0;
            EggSound.ResetRun();
            RunLuck.ResetRun();
            EggTier.ResetRun();
        }

        /// <summary>
        /// 换房间时也要清: entity 的 ID 会被复用, 不清会把新房间的箱子误判成"已处理过"。
        /// 同时推进代数, 让上一个房间还在等待的扫描协程自己退出。
        /// </summary>
        internal static void ResetRoom()
        {
            _doneWood.Clear();
            _doneBerry.Clear();
            _gen++;
        }

        private static int _gen;
        private static int _scanLog;

        internal static IEnumerator RescanDotsIE()
        {
            int gen = _gen;
            yield return new WaitForSeconds(1.2f);
            if (gen != _gen)
            {
                yield break;
            }
            try
            {
                RescanOnce();
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("房间杂物掉落(DOTS)重掷异常: " + e.Message);
            }
            yield return new WaitForSeconds(1.8f);
            if (gen != _gen)
            {
                yield break;
            }
            try
            {
                RescanOnce();
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Burst Job 在实体初始化时自己掷过一次骰（Harmony 改不到），
        /// 这里在房间加载完把已初始化的实体找出来，按同样的规则再判一次。
        /// 每局只处理一次（HashSet 去重），不会因为反复扫描把概率叠高。
        /// </summary>
        private static void RescanOnce()
        {
            if (!On)
            {
                return;
            }
            World world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated)
            {
                return;
            }
            EntityManager em = world.EntityManager;
            int w = ScanWood(em);
            int b = ScanBerry(em);
            if (_scanLog < 4)
            {
                _scanLog++;
                EnchantingCoinPlugin.Log.LogInfo(string.Format(
                    "房间杂物(DOTS)重掷: 木箱/装饰改 {0} 个 / 野莓改 {1} 个 | 噩梦档={2} 掉率目标={3}% 额外掷={4:0.##} 金币档位={5}",
                    w, b, DecorTierUi(), NightmareDropPercent(), WoodScanRate, DecorBand()));
            }
        }

        private static int ScanWood(EntityManager em)
        {
            int hit = 0;
            EntityQuery q = em.CreateEntityQuery(ComponentType.ReadWrite<Destructible1_T3_Dots>());
            try
            {
                int n = q.CalculateEntityCount();
                if (n <= 0)
                {
                    return 0;
                }
                NativeArray<Destructible1_T3_Dots> arr =
                    q.ToComponentDataArray<Destructible1_T3_Dots>(Allocator.Temp);
                NativeArray<Entity> ents = q.ToEntityArray(Allocator.Temp);
                bool dirty = false;
                for (int i = 0; i < arr.Length; i++)
                {
                    Destructible1_T3_Dots d = arr[i];
                    if (!d.isInitialized || d.ett_Anima == Entity.Null)
                    {
                        continue;
                    }
                    Entity e = arr[i].ett_Anima;
                    if (_doneWood.Contains(e))
                    {
                        continue;
                    }
                    _doneWood.Add(e);
                    ItemInfo before = d.rewardItemInfo;
                    // v3.10.5: 树/草等纯装饰物不出史诗彩蛋(allowEgg 按单位 id 判定)
                    bool eggOk = EggAllowedUnitId(em, ents[i]);
                    ItemInfo after = Apply(before, WoodScanRate, WoodItemId, eggOk, false, true);
                    // v3.10.7: 装饰物掉的金币换成一堆(按章节 + 噩梦档位加权)
                    after = ApplyDecorCoin(after, !eggOk);
                    if (after.type != before.type || after.id != before.id)
                    {
                        d.rewardItemInfo = after;
                        arr[i] = d;
                        dirty = true;
                        hit++;
                    }
                }
                if (dirty)
                {
                    q.CopyFromComponentDataArray(arr);
                }
                arr.Dispose();
                ents.Dispose();
            }
            finally
            {
                q.Dispose();
            }
            return hit;
        }

        private static int ScanBerry(EntityManager em)
        {
            int hit = 0;
            EntityQuery q = em.CreateEntityQuery(ComponentType.ReadWrite<Destructible4_T3_Dots>());
            try
            {
                int n = q.CalculateEntityCount();
                if (n <= 0)
                {
                    return 0;
                }
                NativeArray<Destructible4_T3_Dots> arr =
                    q.ToComponentDataArray<Destructible4_T3_Dots>(Allocator.Temp);
                NativeArray<Entity> ents = q.ToEntityArray(Allocator.Temp);
                bool dirty = false;
                for (int i = 0; i < arr.Length; i++)
                {
                    Destructible4_T3_Dots d = arr[i];
                    if (!d.isInitialized || d.ett_Fruit == Entity.Null)
                    {
                        continue;
                    }
                    Entity e = arr[i].ett_Fruit;
                    if (_doneBerry.Contains(e))
                    {
                        continue;
                    }
                    _doneBerry.Add(e);
                    ItemInfo before = d.rewardItemInfo;
                    // v3.10.5: 草丛类纯装饰物不出史诗彩蛋(allowEgg 按单位 id 判定)
                    bool eggOk = EggAllowedUnitId(em, ents[i]);
                    ItemInfo after = Apply(before, BerryScanRate, BerryItemId, eggOk, false, false);
                    // v3.10.7: 野莓丛配置成掉金币时同样按"成堆"处理
                    after = ApplyDecorCoin(after, !eggOk);
                    if (after.type != before.type || after.id != before.id)
                    {
                        d.rewardItemInfo = after;
                        arr[i] = d;
                        dirty = true;
                        hit++;
                    }
                }
                if (dirty)
                {
                    q.CopyFromComponentDataArray(arr);
                }
                arr.Dispose();
                ents.Dispose();
            }
            finally
            {
                q.Dispose();
            }
            return hit;
        }
    }

    /// <summary>OutputMgr 的 4 个托管掉落出口。</summary>
    [HarmonyPatch]
    internal static class RoomLootPatch
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(OutputMgr), "GetRewardD1_T0")]
        internal static void WoodT0Postfix(ref ItemInfo __result)
        {
            try
            {
                if (!RoomLoot.On)
                {
                    return;
                }
                // 101/111/121 = 铁箱(安全箱研究给的稀有资源), 外观和内容都不该动
                if (__result.id != 0 && __result.id != RoomLoot.VanillaWoodItem)
                {
                    return;
                }
                if (RoomLoot.WoodItemId <= 0)
                {
                    // 配置成"不掉"时连原版那 15% 一起关掉
                    __result = default(ItemInfo);
                    return;
                }
                __result = RoomLoot.ApplyChanceOnly(__result, RoomLoot.WoodScanRate);
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("房间杂物掉落(主题0木箱)异常: " + e.Message);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(OutputMgr), "GetRewardD1_T3")]
        internal static void WoodT3Postfix(ref ItemInfo __result)
        {
            try
            {
                if (!RoomLoot.On)
                {
                    return;
                }
                __result = RoomLoot.Apply(__result, RoomLoot.WoodScanRate, RoomLoot.WoodItemId, false, false, true);
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("房间杂物掉落(主题3木箱)异常: " + e.Message);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(OutputMgr), "GetRewardD1_T10")]
        internal static void WoodT10Postfix(ref ItemInfo __result)
        {
            try
            {
                if (!RoomLoot.On)
                {
                    return;
                }
                // GetRewardD1_T10 只有托管版 Destructible1_T10.AfterDead 会调,
                // 不走 Burst Job, 所以这里可以直接摸遗物池
                __result = RoomLoot.Apply(__result, RoomLoot.WoodScanRate, RoomLoot.WoodItemId, true, true, true);
                // v3.10.9: T10 木箱的外观是随机贴图, 不受 rewardItemInfo.id 影响
                // (对比 T0: 非 11 会变成打不开的铁箱, 所以 T0 永远只能 1 枚)
                __result = RoomLoot.ApplyDecorCoin(__result, true);
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("房间杂物掉落(主题10木箱)异常: " + e.Message);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(OutputMgr), "GetRewardD4_T3")]
        internal static void BerryPostfix(ref ItemInfo __result)
        {
            try
            {
                if (!RoomLoot.On)
                {
                    return;
                }
                __result = RoomLoot.Apply(__result, RoomLoot.BerryScanRate, RoomLoot.BerryItemId, false, false);
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("房间杂物掉落(野莓)异常: " + e.Message);
            }
        }
    }

    /// <summary>
    /// 彩蛋在"杂物被打碎的那一刻"判定。
    ///
    /// 为什么不在初始化时判定:
    ///   1) 初始化时玩家还没进房间, 玩家Mgr.BaData 可能还没准备好, 判定会直接失败;
    ///   2) 史诗遗物池一局只有 22 个(每个还带次数上限), 玩家没去碰的箱子
    ///      不该白白扣掉一个 —— 那样一局下来池子会被空气箱子吃光。
    ///   3) "打碎才发现是史诗"才是彩蛋该有的惊喜感。
    ///
    /// 用 Prefix 而不是 Postfix: 原方法里就是读 rewardItemInfo 去 CreateItem,
    /// 必须赶在它之前把字段换掉。
    /// </summary>
    [HarmonyPatch]
    internal static class RoomLootBreakPatch
    {
        private static AccessTools.FieldRef<Destructible1_T0, ItemInfo> _woodT0;
        private static AccessTools.FieldRef<Destructible1_T3, ItemInfo> _woodT3;
        private static AccessTools.FieldRef<Destructible4_T3, ItemInfo> _berry;

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Destructible1_T0), "AfterDead")]
        internal static void WoodT0Prefix(Destructible1_T0 __instance)
        {
            try
            {
                if (!RoomLoot.On || __instance == null)
                {
                    return;
                }
                if (_woodT0 == null)
                {
                    _woodT0 = AccessTools.FieldRefAccess<Destructible1_T0, ItemInfo>("rewardItemInfo");
                }
                ItemInfo cur = _woodT0(__instance);
                if (RoomLoot.EggAllowedUnit(__instance)
                    && RoomLoot.TryEpicEgg(ref cur, RoomLoot.EggIncludeEmpty, true))
                {
                    _woodT0(__instance) = cur;
                }
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("杂物彩蛋(主题0木箱)异常: " + e.Message);
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Destructible1_T3), "AfterDead")]
        internal static void WoodT3Prefix(Destructible1_T3 __instance)
        {
            try
            {
                if (!RoomLoot.On || __instance == null)
                {
                    return;
                }
                if (_woodT3 == null)
                {
                    _woodT3 = AccessTools.FieldRefAccess<Destructible1_T3, ItemInfo>("rewardItemInfo");
                }
                ItemInfo cur = _woodT3(__instance);
                if (RoomLoot.EggAllowedUnit(__instance)
                    && RoomLoot.TryEpicEgg(ref cur, RoomLoot.EggIncludeEmpty, true))
                {
                    _woodT3(__instance) = cur;
                }
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("杂物彩蛋(主题3木箱)异常: " + e.Message);
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Destructible4_T3), "AfterDead")]
        internal static void BerryPrefix(Destructible4_T3 __instance)
        {
            try
            {
                if (!RoomLoot.On || __instance == null)
                {
                    return;
                }
                if (_berry == null)
                {
                    _berry = AccessTools.FieldRefAccess<Destructible4_T3, ItemInfo>("rewardItemInfo");
                }
                ItemInfo cur = _berry(__instance);
                if (RoomLoot.EggAllowedUnit(__instance)
                    && RoomLoot.TryEpicEgg(ref cur, RoomLoot.EggIncludeEmpty, true))
                {
                    _berry(__instance) = cur;
                }
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("杂物彩蛋(野莓丛)异常: " + e.Message);
            }
        }

        /// <summary>
        /// 主题10 的木箱比较特别: 它在 AfterDead 里现调 OutputMgr.GetRewardD1_T10(),
        /// 没有存字段, 所以彩蛋在那个静态方法的后置里判就对了(时机同样是打碎时)。
        /// </summary>
    }

    /// <summary>
    /// 主题0 的木箱：rewardItemInfo 同时也是"木箱 or 铁箱"的外观开关，
    /// 所以在初始化跑完之后直接改私有字段，外观已经定好，不会再被带偏。
    /// </summary>
    [HarmonyPatch]
    internal static class RoomLootT0Patch
    {
        private static AccessTools.FieldRef<Destructible1_T0, ItemInfo> _reward;

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Destructible1_T0), "EveryInitialCallback")]
        internal static void Postfix(Destructible1_T0 __instance)
        {
            try
            {
                if (!RoomLoot.On || __instance == null)
                {
                    return;
                }
                if (_reward == null)
                {
                    _reward = AccessTools.FieldRefAccess<Destructible1_T0, ItemInfo>("rewardItemInfo");
                }
                ItemInfo cur = _reward(__instance);
                if (cur.id != RoomLoot.VanillaWoodItem)
                {
                    // 空箱子(0)没有高亮、看不出藏了东西;
                    // 铁箱(101/111/121)是 isSolidObj 实心物, 玩家打不碎, 给它塞彩蛋等于白扣一个遗物
                    return;
                }

                // 这里只改"掉什么"。彩蛋在被打碎时才判定(见 RoomLootBreakPatch),
                // 免得玩家没碰的箱子白白扣掉一个史诗遗物。
                int want = RoomLoot.WoodItemId;
                if (want == RoomLoot.VanillaWoodItem)
                {
                    return;
                }
                _reward(__instance) = (want <= 0) ? default(ItemInfo) : new ItemInfo(ItemType.Resource, want);
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("房间杂物掉落(主题0木箱改物品)异常: " + e.Message);
            }
        }
    }

    /// <summary>房间加载完 → 延迟给 DOTS 路径的箱子补一次判定。</summary>
    [HarmonyPatch]
    internal static class RoomLootDotsPatch
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(LevelMgr), "CreateLevelIE")]
        internal static void LevelCreated()
        {
            if (!RoomLoot.On)
            {
                return;
            }
            try
            {
                RoomLoot.ResetRoom();
                EnchantingCoinPlugin.RunCoroutine(RoomLoot.RescanDotsIE());
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("房间杂物掉落(DOTS)排程异常: " + e.Message);
            }
        }
    }

    /// <summary>
    /// 彩蛋运势档位机 —— 跨局的"隐藏运气"决策层。
    ///
    /// ===================== 设计意图(仅供改代码的人, 公开文档一律不写) =====================
    ///
    /// 玩家看到的永远是"1% 彩蛋"。实际上每局开局会暗中获得四档运势之一:
    ///
    ///   档0 HIGH「天选之子」  首个彩蛋几乎是开局必给(30~50% 起步乘性暴涨)。
    ///                         出场时机: ① 装模组后的第一局(第一印象, 必给);
    ///                                   ② 上一局没能通关(失败同情局, 继续给)。
    ///   档1 MID1「鸿运当头」  前几个杂物内大概率出(12~20% 起步线性爬升)。
    ///   档2 MID2「运势平稳」  一两个房间内出(5~9% 起步, 爬得慢)。
    ///   档3 LOW「真实脸」     基本就是公示 1%, 只带一丁点怜悯保底。
    ///
    /// 跨局规则(全部由本类决定, RunLuck 只按当前档位出概率):
    ///   1) runs == 0         → HIGH。装模组后必定先来一局"天选", 玩家第一局就觉得这 mod 神。
    ///   2) 上一局没通关      → HIGH。没通关就一直给高概率, 玩家卡关时体验始终在线。
    ///   3) 上一局通关了      → 加权随机 LOW 40% / MID2 33% / MID1 27%, 绝不掷 HIGH。
    ///                          (通关后不再连续喂高概率, 否则老玩家会统计出"局局必出")
    ///   换句话说: 通关是"出道即巅峰"的分水岭, 之前一直高概率, 之后在真实~平稳之间波动,
    ///   偶尔鸿运, 再也回不到天选 —— 除非又输了一局(回到规则2)。
    ///
    /// 状态持久化(egg_state.txt, 与音效同目录, k=v 纯文本, 坏了当全新安装):
    ///   runs    = 彩蛋系统已经"掷过档"的局数(首次判定才算, 空跑营地不计数)
    ///   wins    = 检测到的通关次数(仅统计用)
    ///   lastWin = 上一局是否通关(掷档时被消费掉, 由通关钩子重新点亮)
    ///
    /// 通关检测: 游戏在终局房间里放了一个 SpecialObj205(脚本物件), 玩家踏入时触发
    /// SO205PlayerEntered → 派发 OnGameClear 事件。这是官方唯一的"游戏通关"信号,
    /// 挂 Postfix 即可, 不用猜章节号也不用监听结算 UI。见文件底部 GameClearPatch。
    ///
    /// 反察觉措施:
    ///   - 档位名/参数只写 LogDebug(BepInEx 默认不显示 Debug 级), Info 日志无任何可统计线索;
    ///   - 状态文件只有 runs/wins/lastWin, 不存档位(玩家删文件 → 当全新安装重新给一局 HIGH,
    ///     这本身也是个"彩蛋重置"后门, 无副作用);
    ///   - 掷档时机是"本局第一个杂物被打碎时"而不是场景加载时 —— 营地/主菜单的反复
    ///     场景切换不会烧掉状态机的节奏。
    /// ==============================================================================
    /// </summary>
    internal static class EggTier
    {
        internal const int TierHigh = 0;   // 天选之子
        internal const int TierMid1 = 1;   // 鸿运当头
        internal const int TierMid2 = 2;   // 运势平稳
        internal const int TierLow = 3;    // 真实脸(≈公示概率)

        private static bool _loaded;
        private static int _runs;
        private static int _wins;
        private static bool _lastWin;

        private static bool _rolledThisRun;
        private static int _tier = TierHigh;

        /// <summary>每局重置: 下一次概率判定时重新掷档。</summary>
        internal static void ResetRun()
        {
            _rolledThisRun = false;
        }

        /// <summary>当前局档位(懒掷: 第一次访问时才决策, 决策结果落盘)。</summary>
        internal static int Current
        {
            get
            {
                RollIfNeeded();
                return _tier;
            }
        }

        private static void RollIfNeeded()
        {
            if (_rolledThisRun)
            {
                return;
            }
            _rolledThisRun = true;
            Load();
            _runs++;
            if (_runs <= 1 || !_lastWin)
            {
                // 规则1/规则2: 首局必给, 没通关就一直给。
                _tier = TierHigh;
            }
            else
            {
                // 规则3: 通关过一次之后, 只在三个"低调"档里加权抽, 不再掷 HIGH。
                // 权重故意不均分: 大多数局接近真实手感, 偶尔小惊喜, 概率上没有固定周期。
                int roll = UnityEngine.Random.Range(0, 100);
                if (roll < 40)
                {
                    _tier = TierLow;
                }
                else if (roll < 73)
                {
                    _tier = TierMid2;
                }
                else
                {
                    _tier = TierMid1;
                }
            }
            _lastWin = false; // 本局的掷档已消费"上一局通关"标记, 本局胜负重新决定下一局
            Save();
            EnchantingCoinPlugin.Log.LogDebug("彩蛋运势: 本局档位已定(仅调试可见)");
        }

        /// <summary>通关钩子(GameClearPatch 调用): 点亮 lastWin, 下一局掷档走规则3。</summary>
        internal static void OnGameClear()
        {
            try
            {
                Load();
                _wins++;
                _lastWin = true;
                Save();
                EnchantingCoinPlugin.Log.LogDebug("彩蛋运势: 通关标记已记录(仅调试可见)");
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("彩蛋运势通关记录异常: " + e.Message);
            }
        }

        private static string StatePath
        {
            get
            {
                return System.IO.Path.Combine(BepInEx.Paths.PluginPath, "EnchantingCoinDrop", "egg_state.txt");
            }
        }

        private static void Load()
        {
            if (_loaded)
            {
                return;
            }
            _loaded = true;
            try
            {
                if (!System.IO.File.Exists(StatePath))
                {
                    return; // 全新安装: runs=0 → 首局必 HIGH
                }
                string[] lines = System.IO.File.ReadAllLines(StatePath);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    int n;
                    if (!int.TryParse(v, out n))
                    {
                        continue;
                    }
                    if (k == "runs")
                    {
                        _runs = n;
                    }
                    else if (k == "wins")
                    {
                        _wins = n;
                    }
                    else if (k == "lastWin")
                    {
                        _lastWin = n != 0;
                    }
                }
            }
            catch (Exception)
            {
                // 读坏了就当全新安装, 后续 Save 会覆盖掉坏文件
            }
        }

        private static void Save()
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(StatePath);
                if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir))
                {
                    System.IO.Directory.CreateDirectory(dir);
                }
                System.IO.File.WriteAllText(StatePath, string.Format(
                    "runs={0}\r\nwins={1}\r\nlastWin={2}\r\n", _runs, _wins, _lastWin ? 1 : 0));
            }
            catch (Exception e)
            {
                // 写不进盘(只读目录等)只影响跨局记忆, 本局照常运行
                EnchantingCoinPlugin.Log.LogWarning("彩蛋运势状态写入失败: " + e.Message);
            }
        }
    }

    /// <summary>
    /// 彩蛋概率手感调节(软保底状态机)。开启 EggLuckEnable 后, EpicEggChance 里填的
    /// 数字是"公示概率", 实际判定概率由这里按"当前运势档位 + 局内进度"调节。
    ///
    /// ========================= 真实概率模型(仅供改代码的人) =========================
    ///
    /// 【档位】见 EggTier 类注释 —— 跨局的运势状态机在 EggTier, 这里只负责
    /// "本局内怎么把档位翻译成概率"。
    ///
    /// 【每局参数】由档位圈定范围, 每局开局(首次判定时)在范围内重摇一次:
    ///
    ///   档0 HIGH 天选之子:  P0 ∈ {30,40,50}%   乘性 GROW ∈ {1.6,1.8,2.0}  CAP0=90%
    ///     阶段0: P = P0 × GROW^k (k=本阶段已打杂物数), 撞 CAP0 封顶
    ///     → 约 60% 的局第 1 个杂物就中, ≥97% 第 3 个内。故意不给 100%。
    ///   档1 MID1 鸿运当头:  P0 ∈ [12..20]%     加性 STEP ∈ [6..9]          CAP0=55%
    ///     阶段0: P = min(P0 + STEP×k, CAP0) → 期望 2~5 个杂物内出第一颗。
    ///   档2 MID2 运势平稳:  P0 ∈ [5..9]%       加性 STEP ∈ [3..5]          CAP0=35%
    ///     → 期望 6~12 个杂物(一两个房间)。
    ///   档3 LOW 真实脸:     P0 = 公示概率(≥1)  加性 STEP=1                 CAP0=18%
    ///     → 基本就是玩家以为的"1% 原始概率", 只带一点点线性怜悯。
    ///
    /// 【阶段】(对全部档位一致):
    ///   阶段0(本局 0 颗): 上面各档的起步公式。
    ///   阶段1(已出 1 颗): 慢速 pity ——
    ///       P = min( base × 2^⌊k/PITY⌋, CAP1 )
    ///     base/CAP1/PITY 按档位: HIGH {max(公示,1)} / 50 / {20,30}(v3.9 原样)
    ///                            MID1 {max(公示,3)} / 35 / {10,15}
    ///                            MID2 {max(公示,2)} / 25 / {10,15}
    ///                            LOW  {max(公示,1)} / 10 / {8,12}
    ///     → 第二颗都在几十个杂物(约 2~4 章)的尺度上自然出现, 档位只影响毛细差别。
    ///   阶段2(已出 ≥2 颗): 纯公示概率, 不再干预。
    ///
    /// 【救场 —— 两层概率, 都不保证】(叠加在任何阶段上, 参数每局独立重摇):
    ///   第一层「险境感应」: HP比例 < TH1 ∈ {0.28,0.30,0.32} 时, 该次判定 +R1 ∈ [5..11] 点。
    ///     不消耗、无次数限制 —— 但幅度小, 单次看不出规律, 长期统计也≈"残血时稍微容易出"。
    ///   第二层「濒死奇迹」: HP比例 < TH2 ∈ {0.10,0.12,0.14} 时, 该次判定 +R2 ∈ [14..26] 点,
    ///     每局限 2 次, 判定即消耗(成败都算)。
    ///     大幅但限量: 濒死时"很可能"出, 但绝不是稳出 —— 不给玩家"残血刷箱子必出货"的把柄。
    ///   两层可叠加, 最终一律 min(..., 90) 封顶: 永远保留 10% 的失手, 永远不成确定性事件。
    ///   (v3.9 的旧救场 = 单层 +30 每局限 2 次, 太规律, 已被上面两层取代。)
    ///
    /// 【反侦测措施】:
    ///   - 日志不打印任何概率数字/档位/阶段信息, 只有命中记录;
    ///   - 全部参数每局重摇(档位间还有差异), 跨局统计不出固定数列;
    ///   - 单次判定概率封顶 90%(公示 1% 的几十倍以内, 主观上仍是"偶尔出货");
    ///   - 残血加成幅度小且阈值浮动, 濒死加成限量 —— 都无法被故意触发成"必出"。
    /// ==============================================================================
    /// </summary>
    internal static class RunLuck
    {
        // ---- 阶段0 参数(每局按档位重摇) ----
        private static int _p0;              // 起步概率(百分点)
        private static bool _multiplicative; // true=乘性递增(HIGH), false=线性递增
        private static int _step;            // 线性档每多打一个杂物的增量
        private static float _grow;          // 乘性档递增系数
        private static int _cap0;            // 阶段0 封顶
        // ---- 阶段1 pity 参数(每局按档位重摇) ----
        private static int _stage1Base;      // 基数(公示与档位兜底取大)
        private static int _pityEvery;       // 每打多少个杂物翻一倍
        private static int _cap1;            // 阶段1 封顶
        // ---- 救场两层(与档位无关, 每局独立重摇) ----
        private static float _hpTh1;         // 第一层阈值(险境)
        private static int _r1Bonus;         // 第一层加成
        private static float _hpTh2;         // 第二层阈值(濒死)
        private static int _r2Bonus;         // 第二层加成
        private static int _r2Left;          // 第二层剩余次数
        // ---- 局内进度 ----
        private static bool _paramsReady;
        private static int _stageChecks;     // 当前阶段已判定的杂物数

        /// <summary>单次判定概率的绝对封顶: 永远不给 100%。</summary>
        private const int HardCap = 90;

        internal static void ResetRun()
        {
            _paramsReady = false;
            _stageChecks = 0;
        }

        /// <summary>
        /// 本局首次判定时, 按当前运势档位把参数摇出来。
        /// 档位本身由 EggTier 决定(跨局状态机), 这里只做"档位 → 本局数字"的翻译。
        /// </summary>
        private static void RollParamsIfNeeded()
        {
            if (_paramsReady)
            {
                return;
            }
            _paramsReady = true;
            int cfg = RoomLoot.EggChance;
            switch (EggTier.Current)
            {
                case EggTier.TierMid1:
                    _p0 = 12 + 2 * UnityEngine.Random.Range(0, 5);            // 12~20
                    _multiplicative = false;
                    _step = UnityEngine.Random.Range(6, 10);                  // 6~9
                    _grow = 1f;
                    _cap0 = 55;
                    _stage1Base = Mathf.Max(cfg, 3);
                    _pityEvery = (UnityEngine.Random.Range(0, 2) == 0) ? 10 : 15;
                    _cap1 = 35;
                    break;
                case EggTier.TierMid2:
                    _p0 = 5 + UnityEngine.Random.Range(0, 5);                 // 5~9
                    _multiplicative = false;
                    _step = UnityEngine.Random.Range(3, 6);                   // 3~5
                    _grow = 1f;
                    _cap0 = 35;
                    _stage1Base = Mathf.Max(cfg, 2);
                    _pityEvery = (UnityEngine.Random.Range(0, 2) == 0) ? 10 : 15;
                    _cap1 = 25;
                    break;
                case EggTier.TierLow:
                    _p0 = Mathf.Max(cfg, 1);                                  // 公示概率本身
                    _multiplicative = false;
                    _step = 1;                                                // 每 1% 一点怜悯
                    _grow = 1f;
                    _cap0 = 18;
                    _stage1Base = Mathf.Max(cfg, 1);
                    _pityEvery = (UnityEngine.Random.Range(0, 2) == 0) ? 8 : 12;
                    _cap1 = 10;
                    break;
                default: // TierHigh —— v3.9 的"开局惊喜"手感原样保留
                    _p0 = 30 + 10 * UnityEngine.Random.Range(0, 3);           // 30/40/50
                    _multiplicative = true;
                    _step = 0;
                    _grow = new float[] { 1.6f, 1.8f, 2.0f }[UnityEngine.Random.Range(0, 3)];
                    _cap0 = HardCap;
                    _stage1Base = Mathf.Max(cfg, 1);
                    _pityEvery = (UnityEngine.Random.Range(0, 2) == 0) ? 20 : 30;
                    _cap1 = 50;
                    break;
            }
            // 救场两层: 阈值和幅度都在浮动区间里摇, 避免固定阈值被统计识破
            _hpTh1 = 0.28f + 0.02f * UnityEngine.Random.Range(0, 3);          // 0.28/0.30/0.32
            _r1Bonus = UnityEngine.Random.Range(5, 12);                       // 5~11
            _hpTh2 = 0.10f + 0.02f * UnityEngine.Random.Range(0, 3);          // 0.10/0.12/0.14
            _r2Bonus = UnityEngine.Random.Range(14, 27);                      // 14~26
            _r2Left = 2;
        }

        /// <summary>
        /// 计算这一次判定该用的概率(百分点), 并推进内部计数。
        /// EggLuckEnable 关闭时直接返回公示概率。
        /// </summary>
        internal static int CurrentChance()
        {
            if (RoomLoot.EggLuckEnable == null || !RoomLoot.EggLuckEnable.Value)
            {
                return RoomLoot.EggChance;
            }
            RollParamsIfNeeded();
            int stage = RoomLoot.EggCount;
            int cfg = RoomLoot.EggChance;
            int chance;
            if (stage <= 0)
            {
                chance = _multiplicative
                    ? (int)Mathf.Min(_p0 * Mathf.Pow(_grow, _stageChecks), _cap0)
                    : Mathf.Min(_p0 + _step * _stageChecks, _cap0);
            }
            else if (stage == 1)
            {
                int doubles = Mathf.Min(_stageChecks / _pityEvery, 6);
                chance = Mathf.Min(_stage1Base * (1 << doubles), _cap1);
            }
            else
            {
                chance = cfg;
            }
            _stageChecks++;

            // 护栏: 手感调节只加不减 —— 玩家把公示概率调高时, 状态机不得把概率压回去。
            // (没有这行, 公示填 50 而 LOW 档起步 1% 时, 实际只有 18% 封顶, 等于暗改玩家的配置。)
            chance = Mathf.Max(chance, cfg);

            // 救场第一层「险境感应」: 残血常驻微光, 不消耗不保证
            float hp = (PlayerMgr.Inst != null) ? PlayerMgr.Inst.PlayerHPRatio : 1f;
            if (hp < _hpTh1)
            {
                chance += _r1Bonus;
            }
            // 救场第二层「濒死奇迹」: 大幅但限量, 判定即消耗(成败都算)
            if (hp < _hpTh2 && _r2Left > 0)
            {
                _r2Left--;
                chance += _r2Bonus;
            }
            chance = Mathf.Min(chance, HardCap);
            // 公示概率是绝对地板: 救场封顶(90)不许把玩家自己调高的公示概率砍掉
            return Mathf.Max(chance, cfg);
        }

        /// <summary>彩蛋命中(含池空回退)后推进阶段, 重置本阶段计数。</summary>
        internal static void OnEggHit()
        {
            _stageChecks = 0;
        }
    }

    /// <summary>
    /// 通关检测: 终局房间里的 SpecialObj205 在玩家踏入时调 SO205PlayerEntered,
    /// 随后派发官方 OnGameClear 事件 —— 这是游戏唯一的"通关"信号。
    /// 只做记录(给 EggTier 的跨局运势状态机用), 不碰游戏逻辑, 挂坏了也不影响原版。
    /// 单独成类注册: 游戏更新若改名, 只有这一条补丁失效。
    /// </summary>
    [HarmonyPatch]
    internal static class GameClearPatch
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(SpecialObj205), "SO205PlayerEntered")]
        internal static void Postfix()
        {
            EggTier.OnGameClear();
        }
    }

    /// <summary>
    /// 彩蛋音效。彩蛋命中时(TryEpicEgg 成功)只挂一个 3 分钟的 pending 标记,
    /// 真正的播放点在"物品实体被创建"的托管出口(CreateItem / CreateItemDrop)上:
    ///   - 托管箱子: AfterDead 命中后同帧物化, 音效和掉落几乎同时出现;
    ///   - DOTS(Burst) 箱子: Burst job 改写组件后由引擎创建掉落实体, 这里是唯一能观测到的托管收口。
    /// 判定条件是"新创建的物品实体里有 Relic 类型"且 pending 未过期 ——
    /// 遗物房/血祭房正常掉史诗时没有 pending, 不会误响。
    /// </summary>
    [HarmonyPatch]
    internal static class EggSoundPatch
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(QuickCreateSystem), "CreateItem",
            new Type[] { typeof(Vector2Int), typeof(ItemInfo), typeof(float3), typeof(bool), typeof(bool) })]
        internal static void OnCreateItem(ItemInfo __1)
        {
            EggSound.OnItemMaybeCreated(__1);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(QuickCreateSystem), "CreateItemDrop",
            new Type[] { typeof(Vector2Int), typeof(BlobAssetReference<BlobArray<ItemInfo>>), typeof(float3), typeof(float), typeof(float), typeof(bool) })]
        internal static void OnCreateItemDrop(BlobAssetReference<BlobArray<ItemInfo>> __1)
        {
            try
            {
                BlobArray<ItemInfo> arr = __1.Value;
                for (int i = 0; i < arr.Length; i++)
                {
                    ItemInfo info = arr[i];
                    if (info.type == ItemType.Relic && info.id > 0)
                    {
                        EggSound.OnItemMaybeCreated(info);
                        return;
                    }
                }
            }
            catch (Exception)
            {
                // Blob 解析失败就当没看见, 不影响掉落本身
            }
        }
    }

    /// <summary>
    /// 彩蛋音效播放器: 启动后惰性加载一次 wav(16bit PCM, 纯托管解析, 不依赖协程),
    /// 彩蛋物化时用 PlayClipAtPoint(2D 全局) 播放, 播完自动销毁。
    /// </summary>
    internal static class EggSound
    {
        /// <summary>pending 有效窗口: DOTS 扫描改写后, 玩家慢一点打箱子也能响。</summary>
        private const float PendingWindow = 180f;

        private static float _pendingUntil = -1f;
        private static bool _pendingFallback;   // 本次彩蛋是不是池空回退(回退物是 Resource 类型)
        private static int _pendingFallbackId;
        private static AudioClip _clip;
        private static bool _loadTried;

        internal static void MarkPending(bool isFallback, int fallbackId)
        {
            _pendingUntil = Time.time + PendingWindow;
            _pendingFallback = isFallback;
            _pendingFallbackId = fallbackId;
        }

        internal static void ResetRun()
        {
            // 只清 pending。音效片段(_clip)故意跨局缓存: wav 解析 + AudioClip 创建
            // 是一次性开销, 之前每次进场景(包括回营地)都销毁重载, 纯浪费;
            // 播放器本体是临时 GameObject 播完自毁, 片段本身可以一直复用。
            _pendingUntil = -1f;
        }

        internal static void OnItemMaybeCreated(ItemInfo info)
        {
            if (_pendingUntil < 0f || Time.time > _pendingUntil)
            {
                return;
            }
            bool hit;
            if (_pendingFallback)
            {
                // 回退物是资源(默认金币堆), 收口条件按资源匹配;
                // 附赠的 999《神奇的东西》是 Relic, 故意不匹配, 不会替它响
                hit = info.type == ItemType.Resource && info.id == _pendingFallbackId;
            }
            else
            {
                hit = info.type == ItemType.Relic && info.id > 0;
            }
            if (!hit)
            {
                return;
            }
            _pendingUntil = -1f;
            Play();
        }

        private static void Play()
        {
            try
            {
                if (RoomLoot.EggSoundEnable != null && !RoomLoot.EggSoundEnable.Value)
                {
                    return;
                }
                EnsureLoaded();
                if (_clip == null)
                {
                    return;
                }
                float vol = (RoomLoot.EggSoundVolume != null)
                    ? Mathf.Clamp(RoomLoot.EggSoundVolume.Value, 0f, 3f)
                    : 1.0f;
                // 手动挂一个临时音源(这个 Unity 版本的 PlayClipAtPoint 返回 void,
                // 没法把 3D 音源改成 2D 全局)。播完按片段长度自毁。
                GameObject go = new GameObject("EnchantingCoinDrop_EggSound");
                AudioSource src = go.AddComponent<AudioSource>();
                src.clip = _clip;
                src.volume = vol;
                src.spatialBlend = 0f; // 2D 全局, 不随距离衰减
                src.priority = 40;
                src.Play();
                UnityEngine.Object.Destroy(go, _clip.length + 0.2f);
                EnchantingCoinPlugin.Log.LogInfo("杂物彩蛋音效已播放");
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("杂物彩蛋音效播放异常: " + e.Message);
            }
        }

        private static void EnsureLoaded()
        {
            if (_loadTried)
            {
                return;
            }
            _loadTried = true;
            try
            {
                string file = (RoomLoot.EggSoundFile != null && !string.IsNullOrEmpty(RoomLoot.EggSoundFile.Value))
                    ? RoomLoot.EggSoundFile.Value
                    : System.IO.Path.Combine(BepInEx.Paths.PluginPath, "EnchantingCoinDrop", "egg_sound.wav");
                if (!System.IO.File.Exists(file))
                {
                    EnchantingCoinPlugin.Log.LogWarning("杂物彩蛋音效文件不存在: " + file);
                    return;
                }
                _clip = LoadWav(System.IO.File.ReadAllBytes(file));
                if (_clip == null)
                {
                    EnchantingCoinPlugin.Log.LogWarning(
                        "杂物彩蛋音效解析失败(仅支持 16bit PCM 的 .wav): " + file);
                }
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("杂物彩蛋音效加载异常: " + e.Message);
            }
        }

        /// <summary>
        /// 最小 WAV 解析器: 只处理 RIFF/PCM16。比 UnityWebRequest 简单可靠 ——
        /// 不需要协程宿主、不依赖文件扩展名注册表, 断线期间也能加载本地文件。
        /// </summary>
        private static AudioClip LoadWav(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 44
                || bytes[0] != 'R' || bytes[1] != 'I' || bytes[2] != 'F' || bytes[3] != 'F')
            {
                return null;
            }
            int pos = 12; // 跳过 "RIFF" size "WAVE"
            int rate = 0, channels = 0, bits = 0;
            byte[] data = null;
            while (pos + 8 <= bytes.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(bytes, pos, 4);
                int size = BitConverter.ToInt32(bytes, pos + 4);
                if (id == "fmt " && pos + 8 + 16 <= bytes.Length)
                {
                    channels = BitConverter.ToInt16(bytes, pos + 8 + 2);
                    rate = BitConverter.ToInt32(bytes, pos + 8 + 4);
                    bits = BitConverter.ToInt16(bytes, pos + 8 + 14);
                }
                else if (id == "data")
                {
                    int copy = Math.Min(size, bytes.Length - pos - 8);
                    data = new byte[copy];
                    Array.Copy(bytes, pos + 8, data, 0, copy);
                }
                pos += 8 + size + (size & 1);
            }
            if (data == null || bits != 16 || channels <= 0 || rate <= 0)
            {
                return null;
            }
            int frameCount = data.Length / 2 / channels;
            if (frameCount <= 0)
            {
                return null;
            }
            float[] samples = new float[frameCount * channels];
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] = BitConverter.ToInt16(data, i * 2) / 32768f;
            }
            AudioClip clip = AudioClip.Create("EnchantingCoinDrop_Egg", frameCount, channels, rate, false);
            // 直接调 SetData 会撞上需要 System.Memory 的 span 重载(目标框架没带),
            // 用精确签名反射调用绕开重载决策。
            var setData = typeof(AudioClip).GetMethod(
                "SetData", new Type[] { typeof(float[]), typeof(int) });
            if (setData == null || !Convert.ToBoolean(setData.Invoke(clip, new object[] { samples, 0 })))
            {
                UnityEngine.Object.Destroy(clip);
                return null;
            }
            return clip;
        }
    }
}
