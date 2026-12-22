using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Magicraft.ChoiceShop.Direct;
using Magicraft.ChoiceShop.UnityUI;
using UnityEngine;
using UnityEngine.UI;

namespace Jasper.Magicraft.FreeShop {
 public sealed partial class ChoiceShop {
  void BuildCatalogue(){
   goods.Clear();icons.Clear();
   var wands=new List<Goods>();var spells=new List<Goods>();var potions=new List<Goods>();
   if(WandConfig.list!=null)foreach(var w in WandConfig.list)if(w!=null&&w.id>0&&(w.priceCoin>0||w.priceHP>0))
    wands.Add(new Goods(GoodsKind.Wand,w.id,1,w.GetName(),"法杖 #"+w.id,null));
   if(SpellConfig.list!=null&&SpellConfig.dic!=null){
    var seen=new HashSet<int>();
    foreach(var original in SpellConfig.list){
     if(original==null||original.id<=0)continue;int id=SpellConfig.ResolveCurrentModeID(original.id);SpellConfig s;
     if(!seen.Add(id)||!SpellConfig.dic.TryGetValue(id,out s)||s==null||(s.priceCoin<=0&&s.priceHP<=0)||
          (!endless&&(s.endlessOriginalID>0||s.isEndlessUnlockSpell)))continue;
     spells.Add(new Goods(GoodsKind.Spell,s.id,s.level,s.GetName(false),"法术 #"+s.id+" 等级 "+s.level,null));
    }
   }
   if(PotionConfig.list!=null)foreach(var p in PotionConfig.list)if(p.id>0&&p.priceCoin>0)potions.Add(new Goods(GoodsKind.Potion,p.id,1,p.GetName(null),"药水 #"+p.id,null));
   foreach(var l in new[]{wands,spells,potions}) l.Sort((a,b)=>string.Compare(a.Name,b.Name,StringComparison.CurrentCulture));
   goods[GoodsKind.Wand]=wands;goods[GoodsKind.Spell]=spells;goods[GoodsKind.Potion]=potions;
  }
  public IList<Goods> Catalog(GoodsKind category){List<Goods> g;return goods.TryGetValue(category,out g)?g:null;}
  internal Goods Find(GoodsKind k,int id,int tier){var r=Catalog(k);if(r!=null)for(int i=0;i<r.Count;i++)if(r[i].Id==id&&r[i].Tier==tier)return r[i];return null;}
  public Sprite IconFor(Goods x){
   if(x==null)return null;string key=x.Kind.ToString()+":"+x.Id;Sprite icon;if(icons.TryGetValue(key,out icon))return icon;
   try {
    string path=x.Kind==GoodsKind.Spell?SpellConfig.dic[x.Id].GetIconPath():x.Kind==GoodsKind.Wand?WandConfig.dic[x.Id].GetIconPath():PotionConfig.dic[x.Id].GetIconPath();
    if(!string.IsNullOrEmpty(path))icon=ABResources.LoadAsset<Sprite>(path);
   }catch(Exception e){Record("Icon "+key,e);}
   icons[key]=icon;return icon;
  }
  public Sprite RarityFrame(Goods x){
   if(x==null||x.Kind!=GoodsKind.Spell||!UIMgr.Inst||!UIMgr.Inst.uiInfoSpellHover)return null;
   var art=UIMgr.Inst.uiInfoSpellHover;var rank=(int)SpellConfig.dic[x.Id].dropType;
   return rank==1?art.spriteRareBGImageFrame:rank==2?art.spriteEpicBGImageFrame:rank==3?art.spriteSpecialBGImageFrame:art.spriteCommonImageFrame;
  }
  public string RecentRefusal{get{return native.Failure;}} public Quote QuoteFor(Goods x){return native.Current(x);}
  public Live Inspect(Quote q){return native.Read(q);}
  public string WalletAndBag(){
   var player=PlayerMgr.Inst;var data=player==null?null:player.BaData;
   if(data==null||data.bagSpellDatas==null)return "金币 —　空格 —";
   int empty=0;foreach(var x in data.bagSpellDatas)if(x==null)empty++;
      int freeWand=0,freePotion=0;if(data.wandCfgs!=null)foreach(var x in data.wandCfgs)if(x==null)freeWand++;
   if(data.potionIDs!=null)foreach(var x in data.potionIDs)if(x==0)freePotion++;
   return (GameMgr.InEndlessMode?"无尽":"普通")+" · 金币 "+data.coinCount.ToString(CultureInfo.InvariantCulture)+"\n余位　法术 "+empty+"　法杖 "+freeWand+"　药水 "+freePotion;
  }
  public void NotifyUiAfterConfirmed(Goods x){
   // Native HUD subscribes to the coin event. Isolate failures from accepted transactions.
   var hud=UIPlayerDataMgr.Inst;if(hud){try{if(x.Kind==GoodsKind.Potion){hud.uiPotionsCtrller.UpdateAllUI(true);hud.UISlotPotionInfoUpdate();}else if(x.Kind==GoodsKind.Wand){var p=PlayerMgr.Inst;var data=p==null?null:p.BaData;if(data!=null&&(!p.SelectedWand||p.SelectedWand.WandCfg==null)){for(int i=0;i<data.wandCfgs.Count;i++)if(data.wandCfgs[i]!=null&&p.WandSelect(i))break;}}else hud.UpdateBag(-1);}catch(Exception e){Record("Spell received; bag UI refresh failed",e);}
    try{hud.UpdateCoin();}catch(Exception e){Record("Coin debit accepted; HUD refresh failed",e);}}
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
     return "等级 "+s.level+"　#"+s.id+"\n\n"+string.Join("\n\n",snippets.ToArray());
    }
    if(x.Kind==GoodsKind.Wand)return "原版法杖属性\n\n"+Plain(WandConfig.dic[x.Id].GetInfo());
    if(x.Kind==GoodsKind.Potion)return "原版药水效果\n\n"+Plain(PotionConfig.dic[x.Id].GetInfo());
   }catch(Exception e){Record("Native description unavailable for #"+x.Id,e);}
   return "游戏没有返回可核实的描述。";
  }
  sealed class PauseToken:IDisposable {
   PauseRequest p;public PauseToken(PauseRequest p){this.p=p;}public void Dispose(){if(p!=null){p.Release();p=null;}}
  }
  public IDisposable AcquireMenuInput(){
   if(!CanShow||!TimeScaleMgr.Inst||TimeScaleMgr.Inst.GamePaused)return null;
   var p=new PauseRequest();
   try{p.Pause(this);if(!p.IsActive)return null;var player=PlayerMgr.Inst;if(player&&player.PlayerCtrller!=null)player.PlayerCtrller.StopMotion();return new PauseToken(p);}
   catch{p.Release();throw;}
  }
  sealed class LabelRun:ITextRun {
   readonly Text t;readonly RectTransform holder;readonly LayoutElement metrics;
   internal LabelRun(Text t,RectTransform holder,LayoutElement m){this.t=t;this.holder=holder;metrics=m;}
   public string Value {set{t.text=value??"";if(metrics){var width=holder.rect.width;metrics.preferredHeight=Mathf.Max(t.fontSize*1.50f,t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text,t.GetGenerationSettings(new Vector2(width<=1f?560f:width,0))) / t.pixelsPerUnit+12f);}}}
  }
  static RectTransform TextRect(RectTransform holder,string name){
   var o=new GameObject(name,typeof(RectTransform));var r=(RectTransform)o.transform;r.SetParent(holder,false);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;return r;
  }
  public ITextRun AddText(RectTransform holder,TextRole role,TextAnchor align,int size){
   var r=TextRect(holder,"Localized label");var txt=r.gameObject.AddComponent<Text>();txt.font=normalFont;txt.fontSize=size;txt.alignment=align;
   txt.supportRichText=false;txt.raycastTarget=false;txt.horizontalOverflow=HorizontalWrapMode.Wrap;
   txt.verticalOverflow=VerticalWrapMode.Truncate;txt.color=role==TextRole.Caption?new Color(.91f,.82f,.68f):new Color(.99f,.95f,.86f);
   txt.fontStyle=role==TextRole.Title||role==TextRole.Action?FontStyle.Bold:FontStyle.Normal;
   var shadow=r.gameObject.AddComponent<UnityEngine.UI.Shadow>();shadow.effectColor=new Color(.065f,.044f,.075f,.90f);shadow.effectDistance=new Vector2(1,-1);
   var layout=holder.parent&&holder.parent.GetComponent<VerticalLayoutGroup>()?holder.gameObject.AddComponent<LayoutElement>():null;
   return new LabelRun(txt,holder,layout);
  }
  public void AddSearch(RectTransform holder,Action<string> onChanged){
   var bg=holder.gameObject.AddComponent<Image>();bg.sprite=theme.Slot;bg.type=theme.Slot.border.sqrMagnitude>0?Image.Type.Sliced:Image.Type.Simple;
   var r=TextRect(holder,"Search glyphs");r.offsetMin=new Vector2(12,3);r.offsetMax=new Vector2(-12,-3);
   var t=r.gameObject.AddComponent<Text>();t.font=normalFont;t.fontSize=15;t.alignment=TextAnchor.MiddleLeft;t.color=Color.white;t.raycastTarget=false;t.supportRichText=false;
   var ph=TextRect(holder,"Search hint");ph.offsetMin=r.offsetMin;ph.offsetMax=r.offsetMax;
   var hint=ph.gameObject.AddComponent<Text>();hint.font=normalFont;hint.fontSize=14;hint.text="搜索名称 / 编号";hint.alignment=TextAnchor.MiddleLeft;hint.color=new Color(.86f,.77f,.62f);hint.raycastTarget=false;
   var i=holder.gameObject.AddComponent<InputField>();i.targetGraphic=bg;i.textComponent=t;i.placeholder=hint;i.characterLimit=62;i.onValueChanged.AddListener(x=>onChanged(x));
  }
 }
}
