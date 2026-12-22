using System;
using System.Collections.Generic;
using Magicraft.ChoiceShop.Direct;

namespace Magicraft.ChoiceShop.UnityUI {
 public interface ISaleBindings {
  IList<Goods> OwnedItems(GoodsKind category);
  Quote SaleOffer(Goods item);
  SaleReceipt Sell(Goods item,Quote shown,int quantity);
 }
 public sealed class SaleReceipt {
  public readonly int Sold;
  public readonly long Income;
  public readonly string Notice;
  public SaleReceipt(int sold,long income,string notice=""){Sold=sold;Income=income;Notice=notice;}
 }
 internal static class Sales {
  internal static int Unit(int price,bool endless){return price<=0?0:endless?price/2:price;}
  internal static int Maximum(int held,long price,long gold){
   if(held<1||price<1||gold<0||gold>=int.MaxValue)return 0;
   return (int)Math.Min(Math.Min(held,OrderMath.Limit),(int.MaxValue-gold)/price);
  }
  internal static string UnitLabel(GoodsKind kind){return kind==GoodsKind.Relic?"层":"件";}
  internal static string Origin(Goods x){
   if(x.Kind==GoodsKind.Wand)return "第 "+(x.WandSlot+1)+" 栏空杖";
   if(x.Kind==GoodsKind.Spell)return "背包 · "+ShopPresentation.Tier(x.Tier);
   return x.Kind==GoodsKind.Relic?"遗物":"药水栏";
  }
 }
}
