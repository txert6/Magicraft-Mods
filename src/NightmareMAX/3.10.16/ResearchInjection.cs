using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace EnchantingCoinDrop
{
    /// <summary>
    /// 把鲸鱼娘 Mod 功能注入原版研究系统:
    /// - 研究条目注入 ResearchConfig(老头的研究商店里直接出现,原版 UI)
    /// - 名称/描述文案注入 TextConfig
    /// - 解锁货币:鲸鱼娘条目扣混沌核心,其他研究仍扣古血
    /// - 解锁后可像原版"可停用"研究一样自由开关
    /// - 注入一条原版对话供鲸鱼娘 NPC 使用
    /// </summary>
    public static class ResearchInjection
    {
        private static MethodInfo unlockStage1;
        private static MethodInfo unlockStage2;

        public static void Prepare()
        {
            unlockStage1 = AccessTools.Method(typeof(UIResearch), "UnlockStage1");
            unlockStage2 = AccessTools.Method(typeof(UIResearch), "UnlockStage2");
        }

        // ---------- 配置注入 ----------

        [HarmonyPatch(typeof(ResearchConfig.Initializer), "ApplyResult")]
        [HarmonyPostfix]
        public static void InjectResearchConfigs()
        {
            try
            {
                if (ResearchConfig.dic == null || ResearchConfig.dic.ContainsKey(WhaleMod.RIdCoin))
                {
                    return;
                }
                for (int i = 0; i < WhaleMod.Features.Count; i++)
                {
                    WhaleMod.FeatureDef f = WhaleMod.Features[i];
                    ResearchConfig cfg = new ResearchConfig();
                    cfg.id = f.ResearchId;
                    cfg.abilityType = (ResearchAbilityType)f.AbilityType;
                    cfg.openType = ResearchOpenType.Always;
                    cfg.int1 = f.Int1;
                    cfg.cost = f.Cost;
                    cfg.preResearchID = f.PreResearchId;
                    cfg.icon = f.Icon;
                    cfg.hdID = 0;
                    cfg.canDisactive = true;
                    ResearchConfig.list.Add(cfg);
                    ResearchConfig.dic.Add(cfg.id, cfg);
                }
                EnchantingCoinPlugin.Log.LogInfo("已注入 " + WhaleMod.Features.Count + " 条鲸鱼娘研究条目");
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("研究条目注入失败: " + e.Message);
            }
        }

        [HarmonyPatch(typeof(HardDialogueConfig.Initializer), "ApplyResult")]
        [HarmonyPostfix]
        public static void InjectDialogue()
        {
            try
            {
                if (HardDialogueConfig.dic == null || HardDialogueConfig.dic.ContainsKey(WhaleMod.DialogId))
                {
                    return;
                }
                // 原版单句对话的 endOptions 为 null(JSON 空串解析为 null);
                // 若给空数组会走"创建0个选项"分支导致对话永远无法推进(卡死)。
                // 两轮对话:portraits 同ID走 ChangeTextOnly,endOptions=null 走完即结束
                HardDialogueConfig dialog = default(HardDialogueConfig);
                dialog.id = WhaleMod.DialogId;
                dialog.portraits = new int[2] { WhaleMod.WhalePortraitId, WhaleMod.WhalePortraitId };
                dialog.textIDs = new int[2] { WhaleMod.DialogTextId, WhaleMod.DialogTextId2 };
                dialog.eventStrs = new string[2] { "", "" };
                dialog.endOptions = null;
                dialog.canOptionBackSibling = null;
                dialog.canForceStop = false;
                HardDialogueConfig.list.Add(dialog);
                HardDialogueConfig.dic.Add(dialog.id, dialog);
                EnchantingCoinPlugin.Log.LogInfo("已注入鲸鱼娘对话");
            }
            catch (Exception e)
            {
                EnchantingCoinPlugin.Log.LogWarning("对话注入失败: " + e.Message);
            }
        }

        // ---------- 鲸鱼娘对话肖像 ----------

        /// <summary>对话肖像:鲸鱼娘自定义肖像ID直接用鲸鱼娘立绘。</summary>
        [HarmonyPatch(typeof(UIDialogueMgr), nameof(UIDialogueMgr.ResetPortrait))]
        [HarmonyPrefix]
        public static bool WhalePortraitPrefix(UIDialogueMgr __instance, int portraitID)
        {
            if (portraitID != WhaleMod.WhalePortraitId)
            {
                return true;
            }
            Sprite sprite = WhaleGirl.PortraitSprite;
            if (sprite == null)
            {
                return true;
            }
            __instance.image_HDPortrait.sprite = sprite;
            __instance.image_HDPortrait.preserveAspect = true; // 等比显示,避免立绘被拉伸压扁
            __instance.image_HDPortrait.gameObject.SetActive(value: true);
            return false;
        }

        [HarmonyPatch(typeof(UIDialogueMgr), nameof(UIDialogueMgr.ResetName))]
        [HarmonyPrefix]
        public static bool WhaleNamePrefix(UIDialogueMgr __instance, int portraitID)
        {
            if (portraitID != WhaleMod.WhalePortraitId)
            {
                return true;
            }
            __instance.text_Namecard.text = "鲸鱼娘";
            return false;
        }

        // ---------- 文案注入 ----------

        [HarmonyPatch(typeof(TextConfig), nameof(TextConfig.GetText))]
        [HarmonyPostfix]
        public static void InjectTexts(int id, ref string __result)
        {
            if (id >= 9000000 + WhaleMod.RIdMin && id <= 9000000 + WhaleMod.RIdMax)
            {
                WhaleMod.FeatureDef def = WhaleMod.GetDef(id - 9000000);
                if (def != null)
                {
                    __result = def.Name;
                }
            }
            else if (id >= 9100000 + WhaleMod.RIdMin && id <= 9100000 + WhaleMod.RIdMax)
            {
                WhaleMod.FeatureDef def = WhaleMod.GetDef(id - 9100000);
                if (def != null)
                {
                    __result = def.Desc;
                }
            }
            else if (id == WhaleMod.DialogTextId)
            {
                __result = "你好呀,我是鲸鱼娘~这是 天柱同学 的 Magicraft 便利Mod:注魔硬币稳定出、两合一合成、贪婪种子常驻等二十项研究,大多用混沌核心解锁,之后随时开关!";
            }
            else if (id == WhaleMod.DialogTextId2)
            {
                __result = "营地形象来自开源表情包 deepseek-chan-meme-pack,对话立绘来自 dsh-whale-galgame(角色原案:上善等),感谢开源社区分享!这就带你去看功能列表~";
            }
            else if (id == 1000902)
            {
                // 合成提示文案跟随两合一开关
                int materialCount = WhaleMod.FeatureOn(WhaleMod.RIdCompound)
                    ? EnchantingCoinPlugin.CompoundMaterialCount.Value : 3;
                if (materialCount != 3 && __result != null && __result.Contains("3"))
                {
                    __result = __result.Replace("3", materialCount.ToString());
                }
            }
        }


        // ---------- 购买流程:鲸鱼娘条目扣混沌核心 ----------

        [HarmonyPatch(typeof(UIResearch), nameof(UIResearch.SlotClick))]
        [HarmonyPrefix]
        public static bool SlotClickPrefix(UIResearch __instance, UIResearchSlot slot)
        {
            if (!WhaleMod.IsMarker(slot.ID))
            {
                return true;
            }
            __instance.StartCoroutine(MarkerClickIE(__instance, slot));
            return false;
        }

        private static IEnumerator MarkerClickIE(UIResearch ui, UIResearchSlot slot)
        {
            if (slot.IsResearched)
            {
                if (slot.Cfg.canDisactive)
                {
                    List<ResearchAbilityType> disactive = DataMgr.selectedWorldData.researchDisactive2;
                    ResearchAbilityType type = slot.Cfg.abilityType;
                    if (slot.IsActive)
                    {
                        if (!disactive.Contains(type))
                        {
                            disactive.Add(type);
                        }
                    }
                    else if (disactive.Contains(type))
                    {
                        disactive.Remove(type);
                    }
                    slot.UpdateState(anime: true);
                    slot.UpdateLanguage();
                }
            }
            else
            {
                int cost = EnchantingCoinPlugin.EffectiveCost(slot.Cfg.cost);
                int cores = WhaleMod.GetChaosCoreCount();
                if (cores >= cost)
                {
                    WhaleMod.ConsumeChaosCoreNext = true;
                    if (unlockStage1 != null)
                    {
                        unlockStage1.Invoke(ui, new object[1] { slot });
                    }
                    yield return null;
                    if (unlockStage2 != null)
                    {
                        unlockStage2.Invoke(ui, new object[1] { slot });
                    }
                    EnchantingCoinPlugin.Log.LogInfo("鲸鱼娘研究已解锁:" + slot.Cfg.GetName() + " (花费" + cost + "核心)");
                }
                else
                {
                    EnchantingCoinPlugin.Log.LogInfo("核心不足,未购买 " + slot.Cfg.GetName() + ":需要" + cost + ",当前" + cores);
                    Animator anima = AccessTools.Field(typeof(UIResearchSlot), "anima")?.GetValue(slot) as Animator;
                    if (anima != null)
                    {
                        anima.SetTrigger("NotEnough");
                    }
                    SEMgr.Inst.uiResearchWrong.PlaySE();
                }
            }
            yield return new WaitForEndOfFrame();
        }

        /// <summary>鲸鱼娘条目解锁时,把原版的扣古血改道为扣混沌核心(按价格倍率)。</summary>
        [HarmonyPatch(typeof(PlayerMgr), nameof(PlayerMgr.ChangeAncientBlood))]
        [HarmonyPrefix]
        public static bool RedirectCurrency(int value)
        {
            if (WhaleMod.ConsumeChaosCoreNext)
            {
                WhaleMod.ConsumeChaosCoreNext = false;
                if (value < 0)
                {
                    PlayerMgr.Inst.ChangeChaosCore(-EnchantingCoinPlugin.EffectiveCost(-value));
                }
                return false;
            }
            return true;
        }

        /// <summary>鲸鱼娘条目的价格显示为"N核心",红绿按混沌核心余额判断。</summary>
        [HarmonyPatch(typeof(UIResearchSlot), nameof(UIResearchSlot.CheckCost))]
        [HarmonyPrefix]
        public static bool CheckCostPrefix(UIResearchSlot __instance)
        {
            if (!WhaleMod.IsMarker(__instance.ID))
            {
                return true;
            }
            if (__instance.IsResearched)
            {
                return false;
            }
            int cost = EnchantingCoinPlugin.EffectiveCost(__instance.Cfg.cost);
            __instance.text_Cost.text = cost + "核心";
            __instance.text_Cost.color = ((cost <= WhaleMod.GetChaosCoreCount()) ? Color.green : Color.red);
            return false;
        }
    }
}
