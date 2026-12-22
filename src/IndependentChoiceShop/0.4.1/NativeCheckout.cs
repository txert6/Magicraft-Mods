using System;
using System.Collections.Generic;
using System.Threading;
using Magicraft.ChoiceShop.Direct;
using Magicraft.ChoiceShop.UnityUI;
using UnityEngine;
namespace Jasper.Magicraft.FreeShop {
 internal enum DropWrite { Unchanged, Dropped, Uncertain }
 internal sealed class NativeCheckout : IDestinationBoundShop {
  readonly ChoiceShop shop; readonly NativeWands wands=new NativeWands(); internal string Failure {get;private set;}
  readonly int thread;
  readonly Dictionary<Guid,Receipt> receipts=new Dictionary<Guid,Receipt>();
  readonly Queue<Guid> order=new Queue<Guid>();
  public NativeCheckout(ChoiceShop shop){this.shop=shop;thread=Thread.CurrentThread.ManagedThreadId;}
  bool Main{get{return thread==Thread.CurrentThread.ManagedThreadId;}}
  internal Quote Current(Goods x){
   if(!Main||x==null||!shop.ShopIsLive||x.Id<=0)return null;
   ItemType kind;
   if(x.Kind==GoodsKind.Spell){SpellConfig cfg;if(SpellConfig.dic==null||!SpellConfig.dic.TryGetValue(x.Id,out cfg)||cfg==null||cfg.level!=x.Tier||!SpellSaleRules.Allows(GameMgr.InEndlessMode,cfg.level)||cfg.priceCoin<=0||SpellConfig.ResolveCurrentModeID(x.Id)!=x.Id)return null;kind=ItemType.Spell;}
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
  static SlotData NewSlot(int id){var s=new SlotData(id);s.mimicSpellID=0;return s;}
  bool Placement(PlayerMgr player,BattleData data,Goods item,out int slot){
   slot=-1;if(player==null||data==null||item==null)return false;
   if(item.Kind==GoodsKind.Spell){
    if(data.bagSpellDatas==null||data.bagSpellDatas.Count==0)return false;
    var bag=data.bagSpellDatas.ToArray();slot=NativeBagShadow.Find(bag,new bool[bag.Length],NewSlot(item.Id),out _);return true;
   }
   if(item.Kind==GoodsKind.Potion){
    if(data.potionIDs==null||data.potionIDs.Count==0)return false;
    foreach(var id in data.potionIDs)if(id<0)return false;
    slot=FirstVacantSlot.Find(data.potionIDs.ToArray());return true;
   }
   return item.Kind==GoodsKind.Wand&&NativeWands.TryVacant(player,data,out slot);
  }
  public Live Read(Quote shown){
   if(!Main||shown==null||!shop.ShopIsLive)return null;
   var player=PlayerMgr.Inst;var data=player==null?null:player.BaData;
   if(data==null)return null;
   var item=shop.Find(shown.Kind,shown.ItemId,shown.Tier);var q=Current(item);if(q==null)return null;
   var hud=UIPlayerDataMgr.Inst;
   bool pot=q.Kind==GoodsKind.Potion,wand=q.Kind==GoodsKind.Wand,spell=q.Kind==GoodsKind.Spell;
   bool direct=spell||pot&&hud&&hud.uiPotionsCtrller||wand&&wands.Linked&&player.ItemCtrller!=null;
   bool funds=data.coinCount>=q.Gold;
   if(!shop.TransactionalSignature||!hud||!shop.InventoryInputClear)return new Live(q,true,funds,false);
   if(!Placement(player,data,item,out var slot))return new Live(q,false,funds,false);
   if(slot>=0)return new Live(q,true,funds,direct);
   return new Live(q,NativeOverflow.Ready(shop),funds,true,DeliveryKind.Floor);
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
  public Receipt CommitOnce(Guid id,Quote q){return CommitOnce(id,q,Read(q)?.Delivery??DeliveryKind.Inventory);}
  public Receipt CommitOnce(Guid id,Quote q,DeliveryKind accepted){
   if(!Main)throw new InvalidOperationException("Shop is main-thread only");
   Receipt prior;if(receipts.TryGetValue(id,out prior))return prior;
   Failure=null; if(!shop.TransactionalSignature||q==null||!shop.ShopIsLive||!shop.InventoryInputClear)return NoChange(id);
   var live=Read(q);
   if(live==null||!EqualQuote(q,live.Quote)||!live.HasFunds||!live.HasRoom||!live.CanCommit||live.Delivery!=accepted)return NoChange(id);
   if(live.Delivery==DeliveryKind.Floor)return CommitOverflow(id,q);
   if(q.Kind==GoodsKind.Potion)return CommitPotion(id,q); if(q.Kind==GoodsKind.Wand)return CommitWand(id,q);
   if(q.Kind!=GoodsKind.Spell)return NoChange(id);
   var player=PlayerMgr.Inst;var data=player==null?null:player.BaData;
   if(data==null||data.bagSpellDatas==null)return NoChange(id);
   var current=Current(shop.Find(q.Kind,q.ItemId,q.Tier));var old=data.bagSpellDatas;int gold=data.coinCount;
   if(!EqualQuote(q,current)||q.Gold<1||q.Gold>gold)return NoChange(id);
   var before=old.ToArray();var placed=NewSlot(q.ItemId); bool pushes;
   int position=NativeBagShadow.Find(before,new bool[before.Length],placed,out pushes);if(position<0)return NoChange(id);
   SlotData[] after;
   try{after=NativeBagShadow.Plan(before,placed,position,pushes);}
   catch(Exception e){shop.Record("Native bag staging rejected",e);after=null;}
   if(after==null){Failure="原版背包无法在保留已有法术的前提下排位，没有扣款。";return NoChange(id);}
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
  Receipt CommitOverflow(Guid id,Quote quote){
   var p=PlayerMgr.Inst;var data=p==null?null:p.BaData;
   var item=shop.Find(quote.Kind,quote.ItemId,quote.Tier);
   if(data==null||item==null||quote.Gold<1||quote.Gold>data.coinCount)return NoChange(id);
   int oldGold=data.coinCount,debit=checked((int)quote.Gold);
   var bags=data.bagSpellDatas;var potions=data.potionIDs;var wcfgs=data.wandCfgs;
   var bag=bags?.ToArray();var pot=potions?.ToArray();var wand=wcfgs?.ToArray();
   bool Unchanged<T>(List<T> now,List<T> prev,T[] original){
    if(!ReferenceEquals(now,prev))return false;if(now==null)return original==null;
    if(original==null||original.Length!=now.Count)return false;
    for(int i=0;i<original.Length;i++)if(!EqualityComparer<T>.Default.Equals(now[i],original[i]))return false;return true;
   }
   bool Valid(){return Main&&shop.ShopIsLive&&shop.InventoryInputClear&&ReferenceEquals(PlayerMgr.Inst,p)&&ReferenceEquals(p.BaData,data)&&
      data.coinCount==oldGold&&EqualQuote(quote,Current(item))&&Unchanged(data.bagSpellDatas,bags,bag)&&
      Unchanged(data.potionIDs,potions,pot)&&Unchanged(data.wandCfgs,wcfgs,wand)&&Placement(p,data,item,out int slot)&&slot<0;}
   var result=NativeOverflow.Commit(shop,item,Valid,()=>data.coinCount=oldGold-debit);
   if(result==DropWrite.Unchanged){Failure="没有安全掉落点或商品状态已经变化，没有扣款。";return NoChange(id);}
   if(result==DropWrite.Uncertain){
    shop.Record("Uncertain overflow object; locked against duplicate. id="+quote.ItemId,null);
    return new Receipt(id,CommitCode.Unknown,false,null,0,0,false);
   }
   var receipt=Save(new Receipt(id,CommitCode.Purchased,true,quote,1,debit,true,DeliveryKind.Floor));
   shop.Record("Overflow purchase confirmed: kind="+quote.Kind+" id="+quote.ItemId+" gold="+debit+" delivered=ground",null);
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
  Receipt CommitWand(Guid id,Quote q){
   var player=PlayerMgr.Inst;var d=player==null?null:player.BaData;var hud=UIPlayerDataMgr.Inst;
   if(!wands.Linked||d==null||!hud||player.ItemCtrller==null)return NoChange(id);
   int index=NativeWands.Vacant(player,d);if(index<0)return NoChange(id);
   var original=d.wandCfgs;var previous=original.ToArray();var target=player.Wands[index];int gold=d.coinCount;
   var bag=d.bagSpellDatas;var potions=d.potionIDs;int capacity=d.wandMaxCount;int selected=player.SelectedWandIndex;
   var fresh=Current(shop.Find(q.Kind,q.ItemId,q.Tier));if(!EqualQuote(q,fresh)||q.Gold<1||q.Gold>gold)return NoChange(id);
   WandConfig stage;
   try{stage=wands.Plan(previous,WandConfig.dic[q.ItemId],index);}
   catch(Exception e){shop.Record("Native empty wand layout rejected",e);stage=null;}
   if(stage==null||stage.id!=q.ItemId){Failure="原版排槽无法无损装入，没有扣款。";return NoChange(id);}
   var after=(WandConfig[])previous.Clone();after[index]=stage;
   if(!WandSlotRules.ExactlyOne(previous,after,stage,index))return NoChange(id);
   var newWands=new List<WandConfig>(after);int debit=checked((int)q.Gold);var expectedSpells=NativeWands.Spells(stage);
   var priorGear=new WandConfig[previous.Length];for(int i=0;i<previous.Length;i++)if(previous[i]!=null)priorGear[i]=previous[i].Copy();
   bool SameRun(){return shop.ShopIsLive&&ReferenceEquals(player.BaData,d)&&ReferenceEquals(player,PlayerMgr.Inst)&&
     ReferenceEquals(d.bagSpellDatas,bag)&&ReferenceEquals(d.potionIDs,potions)&&d.wandMaxCount==capacity&&player.SelectedWandIndex==selected&&
     index<player.Wands.Count&&ReferenceEquals(target,player.Wands[index])&&target.WandIndex==index;}
   bool SameSlots(List<WandConfig> current,WandConfig[] expected){
    if(current==null||current.Count!=expected.Length)return false;
    for(int i=0;i<expected.Length;i++)if(!ReferenceEquals(current[i],expected[i]))return false;return true;
   }
   bool NeighborsUnchanged(){
    for(int i=0;i<previous.Length;i++)if(i!=index&&previous[i]!=null&&!NativeWands.Same(previous[i],priorGear[i]))return false;
    return true;
   }
   bool Before(){return SameRun()&&NeighborsUnchanged()&&d.coinCount==gold&&ReferenceEquals(d.wandCfgs,original)&&SameSlots(original,previous)&&target.WandCfg==null;}
   bool After(){return SameRun()&&NeighborsUnchanged()&&d.coinCount==gold-debit&&ReferenceEquals(d.wandCfgs,newWands)&&SameSlots(newWands,after)&&ReferenceEquals(target.WandCfg,stage);}
   var publish=WandSlotRules.Bind(
      ()=>Before()&&NativeWands.Vacant(player,d)==index&&EqualQuote(q,Current(shop.Find(q.Kind,q.ItemId,q.Tier))),
      ()=>{d.wandCfgs=newWands;d.coinCount=gold-debit;},
      After,
      ()=>wands.Initialize(target,index),
      ()=>ReferenceEquals(target.WandCfg,stage)&&target.WandCfg.id==q.ItemId&&NativeWands.SameOwnedSpells(expectedSpells,stage),
      ()=>{d.wandCfgs=original;d.coinCount=gold;},
      Before,
      ()=>{target.Initialize(index);hud.WandUpdate(index);});
   if(publish==PublishResult.Unchanged){Failure="法杖未入装备栏，没有扣款。";return NoChange(id);}
   if(publish!=PublishResult.Committed){
    shop.Record("Uncertain wand purchase; no repeat or speculative refund. Id="+q.ItemId,null);
    return new Receipt(id,CommitCode.Unknown,false,null,0,0,false);
   }
   var receipt=Save(new Receipt(id,CommitCode.Purchased,true,fresh,1,debit,true));
   try{hud.WandUpdate(index);}catch(Exception e){shop.Record("Equipped wand HUD refresh failed after verified purchase",e);}
   shop.Record("Wand purchase confirmed: id="+q.ItemId+" gold="+debit+" player slot="+index,null);
   return receipt;
  }
  public Receipt Reconcile(Guid id,Quote shown){Receipt r;return Main&&receipts.TryGetValue(id,out r)?r:null;}
 }
}
