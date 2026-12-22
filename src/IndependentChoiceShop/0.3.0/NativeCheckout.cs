using System;
using System.Collections.Generic;
using System.Threading;
using Magicraft.ChoiceShop.Direct;
using Magicraft.ChoiceShop.UnityUI;
using UnityEngine;
namespace Jasper.Magicraft.FreeShop {
 internal sealed class NativeCheckout : INativeShop {
  readonly ChoiceShop shop;
  readonly int thread;
  readonly Dictionary<Guid,Receipt> receipts=new Dictionary<Guid,Receipt>();
  readonly Queue<Guid> order=new Queue<Guid>();
  public NativeCheckout(ChoiceShop shop){this.shop=shop;thread=Thread.CurrentThread.ManagedThreadId;}
  bool Main{get{return thread==Thread.CurrentThread.ManagedThreadId;}}
  internal Quote Current(Goods x){
   if(!Main||x==null||!shop.ShopIsLive||x.Id<=0)return null;
   ItemType kind;
   if(x.Kind==GoodsKind.Spell){SpellConfig cfg;if(SpellConfig.dic==null||!SpellConfig.dic.TryGetValue(x.Id,out cfg)||cfg==null||cfg.level!=x.Tier||cfg.priceCoin<=0||SpellConfig.ResolveCurrentModeID(x.Id)!=x.Id)return null;kind=ItemType.Spell;}
   else if(x.Kind==GoodsKind.Potion){if(!PotionConfig.dic.ContainsKey(x.Id)||PotionConfig.dic[x.Id].priceCoin<=0)return null;kind=ItemType.Potion;}
   else if(x.Kind==GoodsKind.Wand){if(!WandConfig.dic.ContainsKey(x.Id)||WandConfig.dic[x.Id].priceCoin<=0)return null;kind=ItemType.Wand;}
   else return null;
   // Pure struct, never an entity: exactly the independent 0.2.0 offer flags and price factor.
   // Native room's individual random discounts/free shelf slots are not inherited by independent stock.
   bool endless=GameMgr.InEndlessMode;float ratio=endless?GameConst.endlessGeneralPriceIncreaseRatio:1f;
   if(ratio<=0f||float.IsNaN(ratio)||float.IsInfinity(ratio))return null;
   var offer=new Item{info=new ItemInfo(kind,x.Id,1),priceFactor=1f,isStore=true,isEndlessNormalStoreItem=endless};
   if(offer.UsesHPPrice)return null;
   int price=offer.GetFinalPrice();if(price<=0)return null; // No private discounts, promises or “free” fallback.
   return new Quote(shop.Scope,x.Kind,x.Id,x.Tier,"native-base:"+ratio.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+":"+price,price,PayKind.Gold,true,true);
  }
  static bool EqualQuote(Quote a,Quote b){
   return a!=null&&b!=null&&a.SameGoods(b)&&a.Context==b.Context&&a.PricingToken==b.PricingToken&&a.Gold==b.Gold&&a.Currency==b.Currency&&a.Exact==b.Exact&&a.ForSale==b.ForSale;
  }
  // Match the first (no-shift) pass of the game's native PlayerMgr bag capacity check.
  static int FindFit(SlotData[] bag,bool[] flags,SlotData s){
   int size=s.GetFinalSlotCost();if(size<=0||size>bag.Length)return -1;
   for(int i=0;i<=bag.Length-size;i++) if(bag[i]==null&&SlotDataArrayExtend.Bag_CanSetSpell(bag,flags,s,i))return i;return -1;
  }
  static SlotData NewSlot(int id){var s=new SlotData(id);s.mimicSpellID=0;return s;}
  public Live Read(Quote shown){
   if(!Main||shown==null||!shop.ShopIsLive)return null;
   var player=PlayerMgr.Inst;var data=player==null?null:player.BaData;if(data==null||data.bagSpellDatas==null)return null;
   var item=shop.Find(shown.Kind,shown.ItemId,shown.Tier);var q=Current(item);if(q==null)return null;
   bool spell=q.Kind==GoodsKind.Spell;var bag=spell?data.bagSpellDatas.ToArray():null;
   var hud=UIPlayerDataMgr.Inst;bool pot=q.Kind==GoodsKind.Potion;
   bool fit=spell?FindFit(bag,new bool[bag.Length],NewSlot(q.ItemId))>=0:(!pot||data.potionIDs!=null&&data.potionIDs.IndexOf(0)>=0);
   bool route=shop.TransactionalSignature&&hud&&(spell||pot&&hud.uiPotionsCtrller);
   return new Live(q,fit,data.coinCount>=q.Gold,route);
  }
  Receipt Save(Receipt r){
   if(!receipts.ContainsKey(r.Token)){receipts.Add(r.Token,r);order.Enqueue(r.Token);if(order.Count>32)receipts.Remove(order.Dequeue());}
   return r;
  }
  Receipt NoChange(Guid id){return Save(new Receipt(id,CommitCode.RejectedWithoutMutation,true,null,0,0,true));}
  void VerifyUnchanged(BattleData data,List<SlotData> old,SlotData[] orig,int gold){
   if(data.coinCount!=gold||!ReferenceEquals(data.bagSpellDatas,old)||old.Count!=orig.Length)throw new InvalidOperationException("Concurrent shop modification before commit");
   for(int i=0;i<orig.Length;i++)if(!ReferenceEquals(old[i],orig[i]))throw new InvalidOperationException("Concurrent inventory modification before commit");
  }
  public Receipt CommitOnce(Guid id,Quote q){
   if(!Main)throw new InvalidOperationException("Shop is main-thread only");
   Receipt prior;if(receipts.TryGetValue(id,out prior))return prior;
   if(!shop.TransactionalSignature||q==null||!shop.ShopIsLive)return NoChange(id);
   if(q.Kind==GoodsKind.Potion)return CommitPotion(id,q);
   if(q.Kind!=GoodsKind.Spell)return NoChange(id);
   var player=PlayerMgr.Inst;var data=player==null?null:player.BaData;
   if(data==null||data.bagSpellDatas==null)return NoChange(id);
   var current=Current(shop.Find(q.Kind,q.ItemId,q.Tier));var old=data.bagSpellDatas;int gold=data.coinCount;
   if(!EqualQuote(q,current)||q.Gold<1||q.Gold>gold)return NoChange(id);
   var before=old.ToArray();var after=(SlotData[])before.Clone();var flags=new bool[after.Length];var placed=NewSlot(q.ItemId);
   int position=FindFit(after,flags,placed);if(position<0)return NoChange(id);
   try {SlotDataArrayExtend.Bag_SetSlot(after,flags,placed,position);}
   catch(Exception e){shop.Record("Native bag staging rejected",e);return NoChange(id);}
   if(!StagedInsertion.Verify(before,after,position,placed,placed.GetFinalSlotCost(),slot=>slot.isSealSlot,slot=>slot.sealSlotOwner))return NoChange(id);
   var newBag=new List<SlotData>(after);var debit=checked((int)q.Gold);
   if(!shop.ShopIsLive||!ReferenceEquals(data,player.BaData)||!EqualQuote(q,Current(shop.Find(q.Kind,q.ItemId,q.Tier))))return NoChange(id);
   try{VerifyUnchanged(data,old,before,gold);}catch(InvalidOperationException){return NoChange(id);}
   // No calls, game events, waits, or Unity APIs between the two authoritative field assignments.
   // We don't call ChangeCoin(+price) or a save API; callbacks are emitted only after the consistent commit.
   var receipt=new Receipt(id,CommitCode.Purchased,true,current,1,debit,true);
   data.bagSpellDatas=newBag;data.coinCount=gold-debit;
   Save(receipt);
   shop.Record("Spell purchase confirmed: id="+q.ItemId+" gold="+debit+" position="+position+" mode="+(GameMgr.InEndlessMode?"endless":"ordinary"),null);
   return receipt;
  }
  Receipt CommitPotion(Guid id,Quote q){
   var p=PlayerMgr.Inst;var hud=UIPlayerDataMgr.Inst;var data=p==null?null:p.BaData;
   if(data==null||data.potionIDs==null||!hud||!hud.uiPotionsCtrller)return NoChange(id);
   var now=Current(shop.Find(q.Kind,q.ItemId,q.Tier));var old=data.potionIDs;int gold=data.coinCount;
   if(!EqualQuote(q,now)||q.Gold<1||q.Gold>gold)return NoChange(id);
   var before=old.ToArray();var staged=(int[])before.Clone();int slot=FirstVacantSlot.Find(staged);
   if(slot<0)return NoChange(id);staged[slot]=q.ItemId;
   if(!FirstVacantSlot.Verify(before,staged,q.ItemId,slot))return NoChange(id);
   var newSlots=new List<int>(staged);int price=checked((int)q.Gold);
   if(!shop.ShopIsLive||!ReferenceEquals(data,p.BaData)||!EqualQuote(q,Current(shop.Find(q.Kind,q.ItemId,q.Tier)))||
      !ReferenceEquals(old,data.potionIDs)||old.Count!=before.Length||data.coinCount!=gold)return NoChange(id);
   for(int i=0;i<before.Length;i++)if(before[i]!=old[i])return NoChange(id);
   // The successful branch of native PotionPickup changes only this slot before HUD refresh.
   // Avoid calling PotionPickup directly because the full-inventory branch drops an item from the current potion slot.
   var receipt=new Receipt(id,CommitCode.Purchased,true,now,1,price,true);data.potionIDs=newSlots;data.coinCount=gold-price;Save(receipt);
   shop.Record("Potion purchase confirmed: id="+q.ItemId+" gold="+price+" slot="+slot,null);return receipt;
  }
  public Receipt Reconcile(Guid id,Quote shown){Receipt r;return Main&&receipts.TryGetValue(id,out r)?r:null;}
 }
}
