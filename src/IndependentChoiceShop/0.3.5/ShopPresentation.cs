// Decision procedures for the presentation layer; no state or game writes.
using System;
using System.Globalization;
using Magicraft.ChoiceShop.Direct;
namespace Magicraft.ChoiceShop.UnityUI {
 internal enum PriceState { Stale, Unavailable, Full, Short, Ready }
 // Active owner survives pointer motion. An old row's up cannot release a later owner's preview.
 internal sealed class PointerPreviewLatch<T> where T:class {
  T owner;
  internal bool Active {get{return owner!=null;}}
  internal void Begin(T value){if(value!=null)owner=value;}
  internal bool End(T value){if(value==null||!ReferenceEquals(owner,value))return false;return Cancel();}
  internal bool ReleaseIfIdle(bool down){return !down&&Cancel();}
  internal bool Cancel(){if(owner==null)return false;owner=null;return true;}
 }
 internal static class ShopPresentation {
  internal static int Columns(float width,float height) {
   if(width<=1||height<=1)return 5;
   if(width<365f||height<115f)return 3;
   if(width<530f||height<143f)return 4;
   return 5;
  }
  internal static int Pages(int count,int step){if(count<1||step<1)return 1;return 1+(count-1)/step;}
  internal static int Page(int i,int max){return Math.Max(0,Math.Min(i,max-1));}
  internal static bool Matches(string name,string group,string query){return string.IsNullOrWhiteSpace(query)||((name??"")+" "+(group??"")).IndexOf(query.Trim(),StringComparison.OrdinalIgnoreCase)>=0;}
  internal static bool Bound(Quote q,GoodsKind kind,int id,int tier,string scope){
   return q!=null&&q.Exact&&q.Currency==PayKind.Gold&&q.ForSale&&q.Gold>=0&&q.Gold<=9007199254740991L&&(q.Gold>0||q.VerifiedZero)
       &&q.ItemId==id&&q.Tier==tier&&q.Kind==kind&&!string.IsNullOrEmpty(scope)&&q.Context==scope&&!string.IsNullOrEmpty(q.PricingToken);
  }
  internal static bool Same(Quote a,Quote b){return a!=null&&b!=null&&a.SameGoods(b)&&a.Context==b.Context&&a.PricingToken==b.PricingToken&&a.Gold==b.Gold&&a.Currency==b.Currency&&a.Exact==b.Exact&&a.VerifiedZero==b.VerifiedZero&&a.ForSale==b.ForSale;}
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
  internal static string Kind(GoodsKind k){return k==GoodsKind.Spell?"法术":k==GoodsKind.Wand?"法杖":"药水";}
  internal static string Destination(GoodsKind k){return k==GoodsKind.Spell?"放入背包":k==GoodsKind.Wand?"放入空法杖槽":"放入空药水格";}
  internal static string Delivered(GoodsKind k){return k==GoodsKind.Spell?"已放入背包":k==GoodsKind.Wand?"已放入法杖槽":"已放入药水格";}
 }
}
