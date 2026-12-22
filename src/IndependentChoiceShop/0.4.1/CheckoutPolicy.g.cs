// Generated from design/checkout-rules.json. Do not hand-edit.
using System;
namespace Magicraft.ChoiceShop.Direct {
 public enum GateCode {Unreconciled, Busy, InvalidIntent, ReadFailed, ContextChanged, ItemChanged, NotForSale, UnsupportedCurrency, InvalidPrice, PriceChanged, NoRoom, NoFunds, NoAtomicRoute, Ready}
 [Flags] public enum GateBits {None=0, Unreconciled=1, Busy=2, InvalidIntent=4, ReadFailed=8, ContextChanged=16, ItemChanged=32, NotForSale=64, UnsupportedCurrency=128, InvalidPrice=256, PriceChanged=512, NoRoom=1024, NoFunds=2048, NoAtomicRoute=4096}
 public static class CheckoutPolicy {
  public static GateCode FirstFailure(GateBits bits) {
   if ((bits & GateBits.Unreconciled) != 0) return GateCode.Unreconciled;
   if ((bits & GateBits.Busy) != 0) return GateCode.Busy;
   if ((bits & GateBits.InvalidIntent) != 0) return GateCode.InvalidIntent;
   if ((bits & GateBits.ReadFailed) != 0) return GateCode.ReadFailed;
   if ((bits & GateBits.ContextChanged) != 0) return GateCode.ContextChanged;
   if ((bits & GateBits.ItemChanged) != 0) return GateCode.ItemChanged;
   if ((bits & GateBits.NotForSale) != 0) return GateCode.NotForSale;
   if ((bits & GateBits.UnsupportedCurrency) != 0) return GateCode.UnsupportedCurrency;
   if ((bits & GateBits.InvalidPrice) != 0) return GateCode.InvalidPrice;
   if ((bits & GateBits.PriceChanged) != 0) return GateCode.PriceChanged;
   if ((bits & GateBits.NoRoom) != 0) return GateCode.NoRoom;
   if ((bits & GateBits.NoFunds) != 0) return GateCode.NoFunds;
   if ((bits & GateBits.NoAtomicRoute) != 0) return GateCode.NoAtomicRoute;
   return GateCode.Ready;
  }
 }
}
