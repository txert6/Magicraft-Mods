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
  internal static int SpellUnit(long purchase){return purchase<=0||purchase>int.MaxValue?0:(int)(purchase*4L/5L);}
  internal static int Unit(int price,bool endless){return price<=0?0:endless?price/2:price;}
  internal static int Maximum(int held,long price,long gold){
   if(held<1||price<1||gold<0||gold>=int.MaxValue)return 0;
   return (int)Math.Min(Math.Min(held,OrderMath.Limit),(int.MaxValue-gold)/price);
  }
  internal const int CategoryCount=3;
  internal static GoodsKind CategoryAt(int i){
   switch(i){case 0:return GoodsKind.Spell;case 1:return GoodsKind.Wand;case 2:return GoodsKind.Potion;default:throw new ArgumentOutOfRangeException("i");}
  }
  internal static bool Supports(GoodsKind kind){return kind==GoodsKind.Spell||kind==GoodsKind.Wand||kind==GoodsKind.Potion;}
  internal static IList<Goods> VisibleOwned(ISaleBindings seller,GoodsKind category){
   var safe=new List<Goods>();
   if(seller==null||!Supports(category))return safe;
   var rows=seller.OwnedItems(category);
   if(rows!=null)foreach(var row in rows)if(row!=null&&row.Kind==category)safe.Add(row);
   return safe;
  }
  internal static string Origin(Goods x){
   if(x.Kind==GoodsKind.Wand)return "第 "+(x.WandSlot+1)+" 栏备用法杖";
   if(x.Kind==GoodsKind.Spell)return "背包 · "+ShopPresentation.Tier(x.Tier);
   return x.Kind==GoodsKind.Potion?"药水栏":"";
  }
 }
}
