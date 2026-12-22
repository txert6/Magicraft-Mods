// Decision procedures for the presentation layer; no state or game writes.
using System;
using System.Globalization;
using Magicraft.ChoiceShop.Direct;
namespace Magicraft.ChoiceShop.UnityUI {
 internal enum PriceState { Stale, Unavailable, Full, Short, Ready }
 internal static class ShopPresentation {
  internal static void Tooltip(float pointerX,float pointerY,float width,float height,float tipW,float tipH,out float x,out float y){
   const float gap=20,edge=9;
   float side=pointerX+tipW+gap+edge<=width?pointerX+gap:pointerX-gap-tipW;
   x=Math.Max(edge,Math.Min(width-tipW-edge,side));
   y=Math.Max(edge,Math.Min(height-tipH-edge,pointerY-35));
  }
  internal static float FitWithSidebar(float width,float height,float extra){
   return Math.Min(width/(1280f+extra),height/720f);
  }
  internal const int Columns=10,Rows=5,PageSize=Columns*Rows;
  internal static float Scale(float w,float h){return Math.Min(w/1280f,h/720f);}
  internal static int Pages(int count,int step){if(count<1||step<1)return 1;return 1+(count-1)/step;}
  internal static int Page(int i,int max){return Math.Max(0,Math.Min(i,max-1));}
  internal static bool Matches(string name,string group,string query){return string.IsNullOrWhiteSpace(query)||((name??"")+" "+(group??"")).IndexOf(query.Trim(),StringComparison.OrdinalIgnoreCase)>=0;}
  internal static bool Bound(Quote q,GoodsKind kind,int id,int tier,string scope){
   return q!=null&&q.Exact&&q.Currency==PayKind.Gold&&q.ForSale&&q.Gold>=0&&q.Gold<=9007199254740991L&&(q.Gold>0||q.VerifiedZero)
       &&q.ItemId==id&&q.Tier==tier&&q.Kind==kind&&!string.IsNullOrEmpty(scope)&&q.Context==scope&&!string.IsNullOrEmpty(q.PricingToken);
  }
  internal static bool Same(Quote a,Quote b){return a!=null&&b!=null&&a.SameGoods(b)&&a.Context==b.Context&&a.PricingToken==b.PricingToken&&a.Disclosure==b.Disclosure&&a.Gold==b.Gold&&a.Currency==b.Currency&&a.Exact==b.Exact&&a.VerifiedZero==b.VerifiedZero&&a.ForSale==b.ForSale;}
  internal static bool Selectable(Quote displayed,Quote now,bool validNow){return displayed==null?!validNow:validNow&&Same(displayed,now);}
  internal static PriceState State(Quote shown,Live live){
   if(live==null||shown==null||!Bound(live.Quote,shown.Kind,shown.ItemId,shown.Tier,shown.Context)||!Same(shown,live.Quote))return PriceState.Stale;
   if(!live.CanCommit)return PriceState.Unavailable;
   if(!live.HasRoom)return PriceState.Full;
   if(!live.HasFunds)return PriceState.Short;
   return PriceState.Ready;
  }
  internal static string GoldText(long x){return x.ToString("N0",CultureInfo.InvariantCulture);}
  internal static string Tier(int x){return x.ToString(CultureInfo.InvariantCulture)+"级";}
  internal static string Capacity(int count){return count<0?"—":count.ToString(CultureInfo.InvariantCulture);}
  internal static string Kind(GoodsKind k){return k==GoodsKind.Spell?"法术":k==GoodsKind.Wand?"法杖":k==GoodsKind.Potion?"药水":"";}
  internal static string Destination(GoodsKind k){return k==GoodsKind.Spell?"放入背包":k==GoodsKind.Wand?"放入空法杖槽":"放入空药水格";}
  internal static string Delivered(GoodsKind k){return k==GoodsKind.Spell?"已放入背包":k==GoodsKind.Wand?"已放入法杖槽":"已放入药水格";}
 }
}
