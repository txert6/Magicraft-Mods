using System;
using System.Collections.Generic;
using UnityEngine;
using Magicraft.ChoiceShop.Direct;

namespace Magicraft.ChoiceShop.UnityUI {
 public sealed partial class ShopWindow {
  Key buyingTab,sellingTab;
  ITextRun idleTitle,idleAction,orderTitle;
  bool selling;
  long displayedSaleBalance=-1;
  ISaleBindings Seller {get{return h as ISaleBindings;}}
  void SetSelling(bool value){
   if(!Interactive()||(value&&Seller==null))return;
   if(selling==value){if(value){ReloadOwned();Status("库存和回收报价已刷新。",Muted);}return;}
   selling=value;
   Switch(tab);
  }
  string SaleTip(){
   string rule=h.Wallet().Endless?"无尽回收价为基础价的一半，向下取整。":"按基础金币价回收。";
   switch(tab){
    case GoodsKind.Spell:return "只卖背包中的法术，杖上法术保留。"+rule;
    case GoodsKind.Wand:return "只卖未选中且没有装法术的备用杖。"+rule;
    case GoodsKind.Relic:return "每次出售扣除对应层数，独特遗物受保护。"+rule;
    default:return "出售药水不会触发饮用效果。"+rule;
   }
  }
  string EmptySaleText(){
   switch(tab){
    case GoodsKind.Spell:return "背包里没有可出售的法术";
    case GoodsKind.Wand:return "没有可出售的备用空杖";
    case GoodsKind.Relic:return "没有可出售的非独特遗物";
    default:return "药水栏里没有可出售的药水";
   }
  }
  void SaleBadge(RectTransform tile,Family family){
   int count=0;
   foreach(var r in family.Ranks)count+=r.Owned;
   string badge=family.First.Kind==GoodsKind.Wand?"栏 "+(family.First.WandSlot+1):"×"+count;
   float w=Math.Min(72,Math.Max(32,12+badge.Length*9));
   var backing=At(tile,"持有",74-w,52,w,22);
   Plate(backing,Teal);
   Label(backing,badge,14,Ivory,1,0,w-2,22,TextAnchor.MiddleCenter,TextRole.CellPrice);
  }
  bool SaleValid(Quote shown,int qty){
   if(!selling||selected==null||shown==null||gate.IsLocked||!ScopeOk())return false;
   var w=h.Wallet();
   return w.Known&&qty>0&&qty<=Sales.Maximum(selected.Owned,shown.Gold,w.Gold)&&
          ShopPresentation.Same(shown,PriceFor(selected));
  }
  void SaleState(){
   bool ok=SaleValid(quote,1);
   availability.Ink=ok?Mint:Bad;
   availability.Value=gate.IsLocked?"待核对":ok?"可售 "+selected.Owned+Sales.UnitLabel(tab):
      quote!=null&&Sales.Maximum(selected.Owned,quote.Gold,h.Wallet().Gold)==0?"金币已满":"点顶部“出售”刷新";
   buy.Button.interactable=ok;
   buy.Text.Value=ok?"出售":"暂不可出售";
  }
  void SaleOrderState(){
   int qty=Quantity();var w=h.Wallet();
   displayedSaleBalance=w.Known?w.Gold:-1;
   int max=Sales.Maximum(selected.Owned,orderQuote.Gold,w.Gold);
   bool ok=SaleValid(orderQuote,qty);
   long gain=qty>0&&qty<=OrderMath.Limit?orderQuote.Gold*qty:0;
   total.Value="到账  +"+ShopPresentation.GoldText(gain);
   remaining.Value=ok?"售后余额  "+ShopPresentation.GoldText(w.Gold+gain):"持有  "+ShopPresentation.GoldText(w.Gold);
   confirm.Button.interactable=ok;
   minus.Button.interactable=qty>1;plus.Button.interactable=ten.Button.interactable=qty<max;
   maximum.Button.interactable=max>0&&qty!=max;
   orderNote.Ink=ok?Mint:Bad;
   orderNote.Value=qty<=0?"请输入出售数量":qty>max?"受持有数量和金币上限限制，最多可售 "+max+Sales.UnitLabel(tab):
     !ok?"物品或价格已变化，请取消后重新选择":
     tab==GoodsKind.Relic?"将移除 "+qty+" 层遗物，相关效果会随之变化。剩余 "+(selected.Owned-qty)+" 层。":
     tab==GoodsKind.Wand?"将移除"+Sales.Origin(selected)+"，不会掉落到地面。":
     tab==GoodsKind.Spell?"只移除背包里的这个等级，卖出后剩余 "+(selected.Owned-qty)+" 件。":
     "将从药水栏移除 "+qty+" 瓶，剩余 "+(selected.Owned-qty)+" 瓶。";
  }
  void ReloadOwned(){
   var saved=new List<Tag>(shelf.Chosen.Values);
   shelf.Load(Seller.OwnedItems(tab));
   foreach(var old in saved){
    List<Tag> options;
    if(!shelf.Options.TryGetValue(old.Axis,out options))continue;
    var match=options.Find(t=>t.Label==old.Label);if(match!=null)shelf.Chosen[old.Axis]=match;
   }
   if(side)BuildSidebar();
   Rebuild();Totals();
  }
  void ConfirmSale(){
   int qty=Quantity();
   if(!ordering||busy||!SaleValid(orderQuote,qty)){OrderState();return;}
   var currentWallet=h.Wallet();
   if(!currentWallet.Known||displayedSaleBalance!=currentWallet.Gold){
    OrderState();orderNote.Value="余额刚有变动，请核对新的售后余额后再确认。";orderNote.Ink=Bad;return;
   }
   busy=true;ordering=false;confirm.Button.interactable=false;
   var x=selected;SaleReceipt result;
   try{result=Seller.Sell(x,orderQuote,qty);}
   catch(Exception e){
    Debug.LogWarning("[Independent Choice Shop] Sale stopped: "+e);
    result=new SaleReceipt(0,0,"未能核实成交，请核对背包和余额。");
   }finally{
    busy=false;gate.Cancel();orderQuote=null;if(order)order.gameObject.SetActive(false);
   }
   if(closed||!ScopeOk())return;
   ReloadOwned();
   string text=result.Sold>0?"已售 "+x.Name+(tab==GoodsKind.Spell?" "+ShopPresentation.Tier(x.Tier):"")+
     " ×"+result.Sold+"    到账 +"+ShopPresentation.GoldText(result.Income)+" 金币":"";
   Status(text+(result.Notice==""?"":"   "+result.Notice),result.Notice==""?Mint:Bad);
  }
 }
}
