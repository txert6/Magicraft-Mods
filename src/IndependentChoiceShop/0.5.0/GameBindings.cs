using System;
using System.Collections.Generic;

using System.Text.RegularExpressions;
using Magicraft.ChoiceShop.Direct;
using Magicraft.ChoiceShop.UnityUI;
using UnityEngine;
using UnityEngine.UI;

namespace Jasper.Magicraft.FreeShop {
 public sealed partial class ChoiceShop {
  static Goods ForWand(WandConfig w){
   int n=w.normalSlots==null?0:w.normalSlots.Length,p=w.postSlots==null?0:w.postSlots.Length;
   string store=Shelf.Pool(w.dropStage,false),boss=Shelf.Pool(w.dropStage,true);
   string scatter=w.angle.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+"°";
   var g=new Goods(GoodsKind.Wand,w.id,1,w.GetName(),"法杖 #"+w.id);
   g.Tagged(Shelf.Store,store,w.dropStage).Tagged(Shelf.Boss,boss,w.dropStage)
    .Tagged("普通格",n+" 格",n).Tagged("后置格",p+" 格",p)
    .Tagged("基础散射",scatter,w.angle).Tagged("同时释放",w.shootCount+" 发",w.shootCount);
   g.Summary="普通格 "+n+"    后置格 "+p+"    基础散射 "+scatter+
    "\n同时释放 "+w.shootCount+"    法力 "+w.maxMP+"    回魔 "+w.mpRecovery+
    (store==null?"":"\n"+store+" · 商店刷新")+(boss==null?"":"\n"+boss+" · 首领掉落");
   return g;
  }
  static Goods ForSpell(SpellConfig s){
   var g=new Goods(GoodsKind.Spell,s.id,s.level,s.GetName(false),"法术 #"+s.id+" 等级 "+s.level,SpellId.Family(s.id));
   string kind=s.useType==SpellType.Missile?"攻击":s.useType==SpellType.Summon?"召唤":s.useType==SpellType.Enhance?"辅助强化":"被动";
   string rank=s.dropType==ItemDropType.Rare?"稀有":s.dropType==ItemDropType.Epic?"史诗":s.dropType==ItemDropType.Special?"特殊":s.dropType==ItemDropType.Common?"普通":"其他";
   g.Tagged("用途",kind,(int)s.useType).Tagged("品质",rank,(int)s.dropType);
   switch(s.abilityType){
    case SpellAbilityType.OnOverTrigger:case SpellAbilityType.OnOverSplitTrigger:case SpellAbilityType.OnMoveTrigger:
    case SpellAbilityType.OnStartRotationTrigger:case SpellAbilityType.OnHitTrigger:g.Tagged("用途","触发施法",4);break;
    case SpellAbilityType.Multishot:case SpellAbilityType.SpellSplit:g.Tagged("用途","多重施法",5);break;
   }
   g.Summary=kind+"  ·  "+rank;return g;
  }
  static Goods ForPotion(PotionConfig p){
   var g=new Goods(GoodsKind.Potion,p.id,1,p.GetName(null),"药水 #"+p.id);
   switch(p.abilityType){
    case PotionAbilityType.RecoverRandomHP:case PotionAbilityType.HP1AddMaxHP:case PotionAbilityType.UnstableRedPotion:
     g.Tagged("用途","生命",0);break;
    case PotionAbilityType.LoseHPAddShield:case PotionAbilityType.HPToShield:case PotionAbilityType.LoseHPAddTempShield:
     g.Tagged("用途","护盾",1).Tagged("用途","生命",0);break;
    case PotionAbilityType.RemoveCurse:case PotionAbilityType.TearOfTheGoddess:case PotionAbilityType.Purification:
     g.Tagged("用途","解除诅咒",2);break;
    case PotionAbilityType.LostMaxHpRecoverAllMp:g.Tagged("用途","法力",3).Tagged("用途","生命",0);break;
    case PotionAbilityType.ManaRouse:case PotionAbilityType.MPRecovery:case PotionAbilityType.UnstableBluePotion:
     g.Tagged("用途","法力",3);break;
    case PotionAbilityType.AddCritical:case PotionAbilityType.AddDamage:case PotionAbilityType.Invincible:
    case PotionAbilityType.MoveSpeed:case PotionAbilityType.Invisible:g.Tagged("用途","战斗增益",4);break;
    default:g.Tagged("用途","特殊效果",5);break;
   }
   g.Summary=string.Join("  ·  ",g.Tags.ConvertAll(t=>t.Label).ToArray());return g;
  }
  void BuildCatalogue(){
   goods.Clear();icons.Clear();
   var wands=new List<Goods>();var spells=new List<Goods>();var potions=new List<Goods>();
   if(WandConfig.list!=null)foreach(var w in WandConfig.list)if(w!=null&&w.id>0&&(w.priceCoin>0||w.priceHP>0))
    wands.Add(ForWand(w));
   if(SpellConfig.list!=null&&SpellConfig.dic!=null){
    var seen=new HashSet<int>();
    foreach(var original in SpellConfig.list){
     if(original==null||original.id<=0)continue;int id=SpellConfig.ResolveCurrentModeID(original.id);SpellConfig s;
     if(!seen.Add(id)||!SpellConfig.dic.TryGetValue(id,out s)||s==null||(s.priceCoin<=0&&s.priceHP<=0)||
          (!endless&&(s.endlessOriginalID>0||s.isEndlessUnlockSpell))||!SpellSaleRules.Allows(s.level))continue;
     spells.Add(ForSpell(s));
    }
    // Workbench unlock metadata may exist on rank one only. Restore the priced cover
    // of an already stocked family without introducing alternate-mode replacements.
    if(!endless){
     var listed=new HashSet<int>();foreach(var entry in spells)listed.Add(entry.Id);
     int originalCount=spells.Count;
     for(int i=0;i<originalCount;i++){
      int first=SpellId.First(spells[i].Id);SpellConfig baseSpell;
      if(listed.Contains(first)||!SpellConfig.dic.TryGetValue(first,out baseSpell)||baseSpell==null||
       !baseSpell.isEndlessUnlockSpell||baseSpell.endlessOriginalID>0||baseSpell.level!=1||baseSpell.priceCoin<=0||
       SpellConfig.ResolveCurrentModeID(first)!=first)continue;
      listed.Add(first);spells.Add(ForSpell(baseSpell));
     }
    }
   }
   if(PotionConfig.list!=null)foreach(var p in PotionConfig.list)if(p.id>0&&p.priceCoin>0)potions.Add(ForPotion(p));
   foreach(var l in new[]{wands,spells,potions}) l.Sort((a,b)=>string.Compare(a.Name,b.Name,StringComparison.CurrentCulture));
   goods[GoodsKind.Wand]=wands;goods[GoodsKind.Spell]=spells;goods[GoodsKind.Potion]=potions;
  }
  public IList<Goods> Catalog(GoodsKind category){List<Goods> g;return goods.TryGetValue(category,out g)?g:null;}
  internal Goods Find(GoodsKind k,int id,int tier){var r=Catalog(k);if(r!=null)for(int i=0;i<r.Count;i++)if(r[i].Id==id&&r[i].Tier==tier)return r[i];return null;}
  public Sprite IconFor(Goods x){
   if(x==null)return null;string key=x.Kind.ToString()+":"+x.Id;Sprite icon;if(icons.TryGetValue(key,out icon))return icon;
   try {
    string path=x.Kind==GoodsKind.Spell?SpellConfig.dic[x.Id].GetIconPath():x.Kind==GoodsKind.Wand?WandConfig.dic[x.Id].GetIconPath():x.Kind==GoodsKind.Relic?RelicConfig.dic[x.Id].GetIconPath():PotionConfig.dic[x.Id].GetIconPath();
    if(!string.IsNullOrEmpty(path))icon=ABResources.LoadAsset<Sprite>(path);
   }catch(Exception e){Record("Icon "+key,e);}
   icons[key]=icon;return icon;
  }
  public Sprite RarityFrame(Goods x){
   if(x==null||x.Kind!=GoodsKind.Spell||!UIMgr.Inst||!UIMgr.Inst.uiInfoSpellHover)return null;
   var art=UIMgr.Inst.uiInfoSpellHover;var rank=SpellConfig.dic[x.Id].dropType;
   return rank==ItemDropType.Rare?art.spriteRareBGImageFrame:rank==ItemDropType.Epic?art.spriteEpicBGImageFrame:rank==ItemDropType.Special?art.spriteSpecialBGImageFrame:art.spriteCommonImageFrame;
  }
  public string RecentRefusal{get{return native.Failure;}} public Quote QuoteFor(Goods x){return native.Current(x);}
  public Live Inspect(Quote q){return native.Read(q);}
  public ShopWallet Wallet(){
   var player=PlayerMgr.Inst;var data=player==null?null:player.BaData;
   if(data==null)return new ShopWallet(false,false,0,-1,-1,-1);
   int spell=-1,wand=-1,potion=-1;
   if(data.bagSpellDatas!=null){spell=0;foreach(var x in data.bagSpellDatas)if(x==null)spell++;}
   if(data.wandCfgs!=null){wand=0;foreach(var x in data.wandCfgs)if(x==null)wand++;}
   if(data.potionIDs!=null){potion=0;foreach(var x in data.potionIDs)if(x==0)potion++;}
   return new ShopWallet(true,GameMgr.InEndlessMode,data.coinCount,spell,wand,potion);
  }
  public void NotifyUiAfterConfirmed(Goods x,DeliveryKind delivery){
   // Native HUD subscribes to the coin event. Isolate failures from accepted transactions.
   var hud=UIPlayerDataMgr.Inst;if(hud){try{if(delivery==DeliveryKind.Floor){}else if(x.Kind==GoodsKind.Potion){hud.uiPotionsCtrller.UpdateAllUI(true);hud.UISlotPotionInfoUpdate();}else if(x.Kind==GoodsKind.Wand){var p=PlayerMgr.Inst;var data=p==null?null:p.BaData;if(data!=null&&(!p.SelectedWand||p.SelectedWand.WandCfg==null)){for(int i=0;i<data.wandCfgs.Count;i++)if(data.wandCfgs[i]!=null&&p.WandSelect(i))break;}}else hud.UpdateBag(-1);}catch(Exception e){Record("Transaction completed; inventory HUD refresh failed",e);}
    try{hud.UpdateCoin();}catch(Exception e){Record("Balance updated; HUD refresh failed",e);}}
   var listeners=EventMgr.coinCountChange;if(listeners!=null)foreach(Delegate callback in listeners.GetInvocationList())try{((Action)callback)();}catch(Exception e){Record("Post-commit coin listener failed",e);}
  }
  static string Plain(string s){
   if(string.IsNullOrWhiteSpace(s))return "";
   return Regex.Replace(s.Replace("\\n","\n").Replace("<br>","\n").Replace("<br/>","\n").Replace("<br />","\n"),
      @"</?(?:color|size|b|i|u|s|link|indent|line-height|line-indent|margin|space|noparse|nobr|align|voffset|font|style|alpha|mark|sub|sup|cspace|mspace|pos|width)(?:\s[^>]*|=[^>]*)?>","",RegexOptions.IgnoreCase).Trim();
  }
  public string Description(Goods x){
   if(x==null)return "";try{
    if(x.Kind==GoodsKind.Spell){
     var s=SpellConfig.dic[x.Id];var snippets=new List<string>();
     var effect=Plain(s.GetDes(1d,TextMgr.str_DescPrefixSquareSpace,GameConst.colorSpellDes,TextMgr.str_DescPrefixSquareSpace));
     var extra=Plain(new SlotData(x.Id).GetAdditionalInfo(null,null));var stats=Plain(s.GetInfo(1d,TextMgr.str_DescPrefixSquareSpace,true));
     if(effect!="")snippets.Add("原版效果\n"+effect);if(extra!=""&&extra!=effect)snippets.Add(extra);if(stats!="")snippets.Add("基础属性\n"+stats);
     return snippets.Count>0?string.Join("\n\n",snippets.ToArray()):"游戏没有返回可核实的法术效果或属性。";
    }
    if(x.Kind==GoodsKind.Wand){
     string detail="";
     if(PlayerMgr.Inst&&PlayerMgr.Inst.ItemCtrller!=null)detail=Plain(WandConfig.dic[x.Id].GetInfo());
     return x.Summary+(detail==""?"":"\n\n"+detail);
    }
    if(x.Kind==GoodsKind.Relic){
     var relic=x.SaleInstance as RelicConfig;
     return "持有 "+x.Owned+" 层\n"+Plain((relic??RelicConfig.dic[x.Id]).GetInfo(true,false,null,false));
    }
    if(x.Kind==GoodsKind.Potion){var detail=Plain(PotionConfig.dic[x.Id].GetInfo());if(detail!="")return "原版药水效果\n"+detail;}
   }catch(Exception e){Record("Native description unavailable for #"+x.Id,e);}
   return "游戏没有返回可核实的描述。";
  }
  public IDisposable AcquireMenuInput(MonoBehaviour owner){
   if(!owner||!CanShow||!TimeScaleMgr.Inst||TimeScaleMgr.Inst.GamePaused)return null;
   // Native StopMotion locks player movement/interaction independently of a pause and
   // is intentionally not called here. The modal owns only its native PauseRequest.
   var request=new PauseRequest();
   return ShopPauseLease.Acquire(()=>request.Pause(owner),()=>request.IsActive,request.Release);
  }
  sealed class LabelRun:ITextRun {
   readonly Text t;readonly RectTransform holder;readonly LayoutElement metrics;readonly bool squeeze;
   string source="";
   internal LabelRun(Text t,RectTransform holder,LayoutElement m,bool squeeze){this.t=t;this.holder=holder;metrics=m;this.squeeze=squeeze;}
   public string Value {set{source=value??"";if(squeeze)source=source.Replace('\n',' ').Replace('\r',' ');Reflow();}}
   public Color Ink {set{t.color=value;}}
   public void Reflow(){
    var width=holder.rect.width;
    if(squeeze&&width>1f){
     var settings=t.GetGenerationSettings(new Vector2(width,0));settings.horizontalOverflow=HorizontalWrapMode.Overflow;
     var gen=t.cachedTextGeneratorForLayout;float units=Mathf.Max(t.pixelsPerUnit,.001f);
     if(gen.GetPreferredWidth(source,settings)/units>width){
      int hi=source.Length,lo=0;while(lo<hi){int m=(lo+hi+1)/2;
       if(gen.GetPreferredWidth(source.Substring(0,m)+"…",settings)/units<=width)lo=m;else hi=m-1;
      }
      if(lo>0&&char.IsHighSurrogate(source[lo-1]))lo--;
      t.text=source.Substring(0,lo)+"…";
     }else t.text=source;
    }else t.text=source;
    if(metrics){
     float available=width<=1f?560f:width;var s=t.GetGenerationSettings(new Vector2(available,0));
     metrics.preferredHeight=Mathf.Max(t.fontSize*1.5f,t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text,s)/Mathf.Max(t.pixelsPerUnit,.001f)+9f);
    }
   }
  }
  static RectTransform TextRect(RectTransform holder,string name){
   var o=new GameObject(name,typeof(RectTransform));var r=(RectTransform)o.transform;r.SetParent(holder,false);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;return r;
  }
  public ITextRun AddText(RectTransform holder,TextRole role,TextAnchor align,int size){
   var r=TextRect(holder,"Localized label");var txt=r.gameObject.AddComponent<Text>();txt.font=normalFont;txt.fontSize=size;txt.alignment=align;
   txt.supportRichText=false;txt.raycastTarget=false;txt.horizontalOverflow=HorizontalWrapMode.Wrap;
   txt.verticalOverflow=VerticalWrapMode.Overflow;txt.lineSpacing=role==TextRole.Body?1.11f:1f;txt.color=role==TextRole.Caption||role==TextRole.CellPrice?new Color(.91f,.82f,.68f):new Color(.99f,.95f,.86f);
   txt.fontStyle=role==TextRole.Title||role==TextRole.Action?FontStyle.Bold:FontStyle.Normal;
   if(role==TextRole.CellPrice){
    txt.resizeTextForBestFit=true;txt.resizeTextMinSize=10;txt.resizeTextMaxSize=size;
    txt.verticalOverflow=VerticalWrapMode.Truncate;
   }
   var shadow=r.gameObject.AddComponent<UnityEngine.UI.Shadow>();shadow.effectColor=new Color(.065f,.044f,.075f,.90f);shadow.effectDistance=new Vector2(1,-1);
   var layout=holder.parent&&holder.parent.GetComponent<VerticalLayoutGroup>()?holder.gameObject.AddComponent<LayoutElement>():null;
   return new LabelRun(txt,holder,layout,role==TextRole.CellTitle);
  }
  public void AddSearch(RectTransform holder,Action<string> onChanged){
   var bg=holder.gameObject.AddComponent<Image>();bg.color=new Color(.085f,.066f,.122f,1f);
   var r=TextRect(holder,"Search glyphs");r.offsetMin=new Vector2(12,3);r.offsetMax=new Vector2(-12,-3);
   var t=r.gameObject.AddComponent<Text>();t.font=normalFont;t.fontSize=17;t.alignment=TextAnchor.MiddleLeft;t.color=Color.white;t.raycastTarget=false;t.supportRichText=false;
   var ph=TextRect(holder,"Search hint");ph.offsetMin=r.offsetMin;ph.offsetMax=r.offsetMax;
   var hint=ph.gameObject.AddComponent<Text>();hint.font=normalFont;hint.fontSize=16;hint.text="搜索名称 / 编号";hint.alignment=TextAnchor.MiddleLeft;hint.color=new Color(.86f,.77f,.62f);hint.raycastTarget=false;
   var i=holder.gameObject.AddComponent<InputField>();i.targetGraphic=bg;i.textComponent=t;i.placeholder=hint;i.characterLimit=62;i.onValueChanged.AddListener(x=>onChanged(x));
  }
 }
}
