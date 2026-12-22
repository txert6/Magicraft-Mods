using System.Collections.Generic;

namespace EnchantingCoinDrop
{
    /// <summary>
    /// 鲸鱼娘 Mod 功能注册表:功能以"研究"条目注入老头的研究商店(原版 UI/机制),
    /// 货币为混沌核心,解锁后可像原版研究一样启用/停用。
    /// 贪婪种子为常驻功能(开局自带、充满自动重置),免费。
    /// 重铸器/钥匙串为多级研究链;选项/重选类功能解锁后开局自带对应遗物。
    /// </summary>
    public static class WhaleMod
    {
        public class FeatureDef
        {
            public int ResearchId;      // 注入 ResearchConfig 的 id(名称文案 = id+9000000)
            public int AbilityType;     // 同一功能族共用一个 abilityType(停用状态按族生效)
            public string Name;
            public string Desc;
            public int Cost;            // 混沌核心价格
            public string Icon;         // 研究图标(复用原版图标的编号)
            public int Int1;            // 数值型功能的效果值
            public int PreResearchId;   // 前置研究(0=无)
            public int GrantRelicId;    // 解锁后开局自带的遗物(0=无)
            public int GrantLevel;      // 该研究对应的遗物目标等级
        }

        // 研究条目 id 区间(用于原版研究界面的购买/文案拦截标记)
        public const int RIdMin = 901;
        public const int RIdMax = 962;

        public const int RIdCoin = 901;
        public const int RIdCompound = 902;
        public const int RIdGreedSeed = 903;
        public const int RIdBerry = 904;
        public const int RIdBerry2 = 914;
        public const int RIdReroll1 = 905;
        public const int RIdReroll2 = 915;
        public const int RIdReroll3 = 925;
        public const int RIdKeychain1 = 906;
        public const int RIdKeychain2 = 916;
        public const int RIdKeychain3 = 926;
        public const int RIdSpellOpt1 = 931;
        public const int RIdSpellOpt2 = 932;
        public const int RIdRelicOpt1 = 941;
        public const int RIdRelicOpt2 = 942;
        public const int RIdSpellReroll1 = 951;
        public const int RIdSpellReroll2 = 952;
        public const int RIdRelicReroll1 = 961;
        public const int RIdRelicReroll2 = 962;
        public const int RIdTongue = 907;

        public const int DialogId = 995001;
        public const int DialogTextId = 9950101;
        public const int DialogTextId2 = 9950102;
        public const int WhalePortraitId = 998001;

        public static readonly List<FeatureDef> Features = new List<FeatureDef>
        {
            new FeatureDef { ResearchId = RIdCoin, AbilityType = 9001, Name = "鲸鱼娘·注魔硬币",
                Desc = "关卡法术奖励必带一个注魔硬币选项,本局已拥有时自动停用", Cost = 10, Icon = "1" },
            new FeatureDef { ResearchId = RIdCompound, AbilityType = 9002, Name = "鲸鱼娘·合成两合一",
                Desc = "合成台升级法术只需2个相同法术(原版3个)", Cost = 10, Icon = "2" },
            new FeatureDef { ResearchId = RIdGreedSeed, AbilityType = 9003, Name = "鲸鱼娘·贪婪种子",
                Desc = "每局开局送一颗贪婪种子;吃满充能(+70最大生命)后收回遗物池,之后还能再捡到,可反复获得", Cost = 0, Icon = "3",
                GrantRelicId = 49, GrantLevel = 1 },
            new FeatureDef { ResearchId = RIdBerry, AbilityType = 9004, Name = "鲸鱼娘·野生浆果增强",
                Desc = "遗迹之森的浆果灌木丛结果率提升到30%(原版3%)", Cost = 10, Icon = "11", Int1 = 30 },
            new FeatureDef { ResearchId = RIdBerry2, AbilityType = 9004, Name = "鲸鱼娘·野生浆果增强+",
                Desc = "遗迹之森的浆果灌木丛结果率提升到60%", Cost = 20, Icon = "11", Int1 = 60, PreResearchId = RIdBerry },
            new FeatureDef { ResearchId = RIdReroll1, AbilityType = 9005, Name = "鲸鱼娘·重铸器三级",
                Desc = "加工房重铸器可用次数提升到30次(原版满级15次)", Cost = 15, Icon = "5", Int1 = 30, PreResearchId = 52 },
            new FeatureDef { ResearchId = RIdReroll2, AbilityType = 9005, Name = "鲸鱼娘·重铸器四级",
                Desc = "加工房重铸器可用次数提升到45次", Cost = 30, Icon = "5", Int1 = 45, PreResearchId = RIdReroll1 },
            new FeatureDef { ResearchId = RIdReroll3, AbilityType = 9005, Name = "鲸鱼娘·重铸器五级",
                Desc = "加工房重铸器可用次数提升到60次", Cost = 60, Icon = "5", Int1 = 60, PreResearchId = RIdReroll2 },
            new FeatureDef { ResearchId = RIdKeychain1, AbilityType = 9006, Name = "鲸鱼娘·钥匙串4",
                Desc = "每次冒险携带的钥匙数提升到4把(原版满级3把)", Cost = 15, Icon = "6", Int1 = 4, PreResearchId = 63 },
            new FeatureDef { ResearchId = RIdKeychain2, AbilityType = 9006, Name = "鲸鱼娘·钥匙串5",
                Desc = "每次冒险携带的钥匙数提升到5把", Cost = 30, Icon = "6", Int1 = 5, PreResearchId = RIdKeychain1 },
            new FeatureDef { ResearchId = RIdKeychain3, AbilityType = 9006, Name = "鲸鱼娘·钥匙串6",
                Desc = "每次冒险携带的钥匙数提升到6把", Cost = 60, Icon = "6", Int1 = 6, PreResearchId = RIdKeychain2 },
            new FeatureDef { ResearchId = RIdSpellOpt1, AbilityType = 9011, Name = "鲸鱼娘·法术选项+1",
                Desc = "关卡法术奖励的选项数量+1(开局自带『法术选项+1』遗物)", Cost = 12, Icon = "1",
                GrantRelicId = 901, GrantLevel = 1 },
            new FeatureDef { ResearchId = RIdSpellOpt2, AbilityType = 9011, Name = "鲸鱼娘·法术选项+2",
                Desc = "关卡法术奖励的选项数量+2", Cost = 24, Icon = "1",
                GrantRelicId = 901, GrantLevel = 2, PreResearchId = RIdSpellOpt1 },
            new FeatureDef { ResearchId = RIdRelicOpt1, AbilityType = 9012, Name = "鲸鱼娘·遗物选项+1",
                Desc = "遗物奖励的选项数量+1(开局自带『遗物选项+1』遗物)", Cost = 12, Icon = "3",
                GrantRelicId = 24, GrantLevel = 1 },
            new FeatureDef { ResearchId = RIdRelicOpt2, AbilityType = 9012, Name = "鲸鱼娘·遗物选项+2",
                Desc = "遗物奖励的选项数量+2", Cost = 24, Icon = "3",
                GrantRelicId = 24, GrantLevel = 2, PreResearchId = RIdRelicOpt1 },
            new FeatureDef { ResearchId = RIdSpellReroll1, AbilityType = 9013, Name = "鲸鱼娘·法术重选+1",
                Desc = "奖励界面的法术重选次数+1(开局自带对应遗物)", Cost = 12, Icon = "2",
                GrantRelicId = 902, GrantLevel = 1 },
            new FeatureDef { ResearchId = RIdSpellReroll2, AbilityType = 9013, Name = "鲸鱼娘·法术重选+2",
                Desc = "奖励界面的法术重选次数+2", Cost = 24, Icon = "2",
                GrantRelicId = 902, GrantLevel = 2, PreResearchId = RIdSpellReroll1 },
            new FeatureDef { ResearchId = RIdRelicReroll1, AbilityType = 9014, Name = "鲸鱼娘·遗物重选+1",
                Desc = "奖励界面的遗物重选次数+1(开局自带对应遗物)", Cost = 12, Icon = "4",
                GrantRelicId = 38, GrantLevel = 1 },
            new FeatureDef { ResearchId = RIdRelicReroll2, AbilityType = 9014, Name = "鲸鱼娘·遗物重选+2",
                Desc = "奖励界面的遗物重选次数+2", Cost = 24, Icon = "4",
                GrantRelicId = 38, GrantLevel = 2, PreResearchId = RIdRelicReroll1 },
            new FeatureDef { ResearchId = RIdTongue, AbilityType = 9007, Name = "鲸鱼娘·舌簇三选一",
                Desc = "食腐舌簇吃掉法术后弹出三个特殊法术任选其一", Cost = 15, Icon = "13" }
        };

        /// <summary>某条研究是否已解锁且其功能族未被停用(原版研究状态即 Mod 开关)。</summary>
        public static bool FeatureOn(int researchId)
        {
            WorldData wd = DataMgr.selectedWorldData;
            if (wd == null)
            {
                return false;
            }
            FeatureDef def = GetDef(researchId);
            if (def == null || !wd.researchedIDs.Contains(researchId))
            {
                return false;
            }
            return !wd.researchDisactive2.Contains((ResearchAbilityType)def.AbilityType);
        }

        public static FeatureDef GetDef(int researchId)
        {
            for (int i = 0; i < Features.Count; i++)
            {
                if (Features[i].ResearchId == researchId)
                {
                    return Features[i];
                }
            }
            return null;
        }

        /// <summary>功能族当前生效的 Int1(取族内已解锁且未停用的条目最大值)。</summary>
        public static int FamilyValue(int abilityType, int fallback)
        {
            WorldData wd = DataMgr.selectedWorldData;
            if (wd == null)
            {
                return 0;
            }
            bool disactive = wd.researchDisactive2.Contains((ResearchAbilityType)abilityType);
            int best = 0;
            for (int i = 0; i < Features.Count; i++)
            {
                FeatureDef f = Features[i];
                if (f.AbilityType == abilityType && !disactive && wd.researchedIDs.Contains(f.ResearchId) && f.Int1 > best)
                {
                    best = f.Int1;
                }
            }
            return (best > 0) ? best : fallback;
        }

        /// <summary>指定遗物在当前功能配置下应在开局达到的等级(0=不需要)。</summary>
        public static int GetGrantLevel(int relicId)
        {
            WorldData wd = DataMgr.selectedWorldData;
            if (wd == null)
            {
                return 0;
            }
            int best = 0;
            for (int i = 0; i < Features.Count; i++)
            {
                FeatureDef f = Features[i];
                if (f.GrantRelicId == relicId && wd.researchedIDs.Contains(f.ResearchId)
                    && !wd.researchDisactive2.Contains((ResearchAbilityType)f.AbilityType)
                    && f.GrantLevel > best)
                {
                    best = f.GrantLevel;
                }
            }
            return best;
        }

        public static bool IsMarker(int researchId)
        {
            return researchId >= RIdMin && researchId <= RIdMax;
        }

        public static int GetChaosCoreCount()
        {
            WorldData wd = DataMgr.selectedWorldData;
            return (wd != null) ? wd.chaosCoreCount : -1;
        }

        /// <summary>ChangeAncientBlood 拦截标记:鲸鱼娘条目解锁时把扣费改道成混沌核心。</summary>
        public static bool ConsumeChaosCoreNext;

        /// <summary>老版本迁移:之前默认开启的注魔硬币/两合一,以及常驻的贪婪种子,直接视为已研究。</summary>
        public static void MigrateOldUnlocks()
        {
            WorldData wd = DataMgr.selectedWorldData;
            if (wd == null)
            {
                return;
            }
            if (!wd.researchedIDs.Contains(RIdCoin) && !wd.researchedIDs.Contains(RIdCompound))
            {
                wd.researchedIDs.Add(RIdCoin);
                wd.researchedIDs.Add(RIdCompound);
                EnchantingCoinPlugin.Log.LogInfo("迁移:注魔硬币/两合一已按旧版默认开启");
            }
            if (!wd.researchedIDs.Contains(RIdGreedSeed))
            {
                wd.researchedIDs.Add(RIdGreedSeed);
                EnchantingCoinPlugin.Log.LogInfo("迁移:贪婪种子常驻已开启");
            }
        }
    }
}
