using System;
using System.Collections.Generic;
using System.Linq;
using Jasper.Magicraft.FreeShop;
using Magicraft.ChoiceShop.Direct;
using Magicraft.ChoiceShop.UnityUI;
class NativeAdapterSmoke {
 const int Spell=7,Potion=8,WandId=9; static int tests;
 static void Assert(bool ok,string name){tests++;if(!ok)throw new Exception("Check "+tests+": "+name);}
 sealed class Env{
  public ChoiceShop shop;public NativeCheckout adapter;public CheckoutGuard guard;public BattleData data;public Goods s,p,w;
  public Quote Price(Goods x){return adapter.Current(x);}
  public Outcome Buy(Goods x){return guard.Buy(guard.Arm(Price(x)));}
 }
 static Env Fresh(int gold=100,bool endless=false){
  GameMgr.InEndlessMode=endless;GameConst.endlessGeneralPriceIncreaseRatio=2f;
  SpellConfig.dic[Spell]=new SpellConfig{priceCoin=32,width=2};SpellConfig.dic[5]=new SpellConfig{priceCoin=10};
  PotionConfig.dic[Potion]=new PotionConfig{priceCoin=15};WandConfig.dic[WandId]=new WandConfig{id=WandId,priceCoin=45,normalSlots=new SlotData[]{new SlotData(5),null}};
  Wand.Fixture=0;SlotDataArrayExtend.FaultBag=false;NativeOverflow.Available=false;NativeOverflow.Drops=0;NativeOverflow.Injected=DropWrite.Dropped;
  var e=new Env{shop=new ChoiceShop(),s=new Goods(GoodsKind.Spell,Spell,1),p=new Goods(GoodsKind.Potion,Potion,1),w=new Goods(GoodsKind.Wand,WandId,1)};
  e.shop.stock.AddRange(new[]{e.s,e.w,e.p});
  e.data=new BattleData{coinCount=gold,wandMaxCount=3,wandCfgs=new List<WandConfig>{new WandConfig{id=11,normalSlots=new SlotData[]{new SlotData(5),null}},null,null},
   bagSpellDatas=new List<SlotData>(new SlotData[6]),potionIDs=new List<int>{777,0,0}};
  PlayerMgr.Inst=new PlayerMgr{BaData=e.data,Wands=new List<Wand>{new Wand{WandIndex=0},new Wand{WandIndex=1},new Wand{WandIndex=2}}};
  e.adapter=new NativeCheckout(e.shop);e.guard=new CheckoutGuard(e.adapter);return e;
 }
 static void Main(){
  var e=Fresh();var show=e.Price(e.w);Assert(show!=null&&show.Gold==45,"wand quote");
  var ink=e.guard.Arm(show);var original=e.data.wandCfgs[0];var ownedSpell=original.normalSlots[0];
  Assert(e.guard.Buy(ink).Result==ResultCode.Purchased,"empty legitimate slot bought");
  Assert(e.data.wandCfgs[1].id==WandId&&e.data.coinCount==55&&PlayerMgr.Inst.Wands[1].HydrationCount==1,"wand materialized and debited");
  Assert(ReferenceEquals(original,e.data.wandCfgs[0])&&ReferenceEquals(ownedSpell,original.normalSlots[0])&&PlayerMgr.Inst.SelectedWandIndex==0,"old wand and selection unchanged");
  Assert(e.guard.Buy(ink).Gate==GateCode.InvalidIntent&&e.data.coinCount==55,"double click cannot rebuy");
  e=Fresh();e.data.wandCfgs[1]=new WandConfig{id=18};e.data.wandCfgs[2]=new WandConfig{id=19};Assert(e.Buy(e.w).Gate==GateCode.NoRoom&&e.data.coinCount==100,"no eviction if full");
  e=Fresh();PlayerMgr.Inst.Wands[1].WandIndex=0;Assert(e.Buy(e.w).Gate==GateCode.NoRoom&&e.data.coinCount==100,"wrong native slot index");
  e=Fresh(44);Assert(e.Buy(e.w).Gate==GateCode.NoFunds&&e.data.wandCfgs[1]==null,"wand insufficient");
  for(int k=2;k<=5;k++){
   e=Fresh();Wand.Fixture=k;var old=e.data.wandCfgs;var outcome=e.Buy(e.w);
   Assert(outcome.Result==ResultCode.RetryWithFreshQuote&&e.data.coinCount==100&&ReferenceEquals(old,e.data.wandCfgs)&&old[1]==null&&!e.guard.IsLocked,"preflight/initialize fail safely "+k);
  }
  e=Fresh();Wand.Fixture=6;Assert(e.Buy(e.w).Result==ResultCode.InDoubt&&e.guard.IsLocked,"foreign change after physical write locks");
  int locked=e.data.coinCount;Assert(e.Buy(e.w).Result==ResultCode.InDoubt&&locked==e.data.coinCount&&e.guard.Reconcile().Result==ResultCode.InDoubt,"no duplicate or guessed refund");
  e=Fresh();e.shop.TransactionalSignature=false;Assert(e.Buy(e.w).Gate==GateCode.NoAtomicRoute&&e.data.coinCount==100,"wrong game build");
  e=Fresh(100,true);Assert(e.Price(e.w).Gold==90&&e.Buy(e.w).Result==ResultCode.Purchased&&e.data.coinCount==10,"endless fixture");
  e=Fresh();var before=PlayerMgr.Inst.BaData.wandCfgs;ink=e.guard.Arm(e.Price(e.w));WandConfig.dic[WandId].priceCoin=46;
  Assert(e.guard.Buy(ink).Gate==GateCode.PriceChanged&&ReferenceEquals(before,e.data.wandCfgs)&&e.data.coinCount==100,"price changed");
  e=Fresh();ink=e.guard.Arm(e.Price(e.w));e.shop.Scope="room 2";Assert(e.guard.Buy(ink).Gate==GateCode.ContextChanged&&e.data.coinCount==100,"leave scope");
  e=Fresh();Assert(e.Buy(e.p).Result==ResultCode.Purchased&&e.data.coinCount==85&&e.data.potionIDs.SequenceEqual(new[]{777,Potion,0}),"potion first vacant");
  e=Fresh();e.data.potionIDs[1]=6;e.data.potionIDs[2]=7;Assert(e.Buy(e.p).Gate==GateCode.NoRoom&&e.data.coinCount==100&&e.data.potionIDs.SequenceEqual(new[]{777,6,7}),"full potion");
  e=Fresh();Assert(e.Buy(e.s).Result==ResultCode.Purchased&&e.data.bagSpellDatas[0].id==Spell&&e.data.bagSpellDatas[1].sealSlotOwner==e.data.bagSpellDatas[0]&&e.data.coinCount==68,"clear spell space and native seal");
  foreach(bool broken in new[]{false,true}){
   e=Fresh();SlotDataArrayExtend.FaultBag=broken;var a=new SlotData(5){specialInt=99};var b=new SlotData(5){specialInt=12};var c=new SlotData(5){mimicSpellID=203};
   var bag=e.data.bagSpellDatas=new List<SlotData>{a,null,b,null,c,null};var result=e.Buy(e.s);
   Assert(a.specialInt==99&&b.specialInt==12&&c.mimicSpellID==203,"native shift only touched copies");
   if(broken)Assert(e.data.coinCount==100&&ReferenceEquals(e.data.bagSpellDatas,bag)&&result.Result==ResultCode.RetryWithFreshQuote,"no partial spell push");
   else Assert(e.data.coinCount==68&&result.Result==ResultCode.Purchased&&e.data.bagSpellDatas[0]==a&&e.data.bagSpellDatas[3]==b&&e.data.bagSpellDatas[4]==c,"preserves originals in native planned order");
  }
  e=Fresh();e.s.Tier=SpellConfig.dic[Spell].level=5;
  var originalNativeQuote=e.Price(e.s);
  Assert(originalNativeQuote!=null&&e.Buy(e.s).Result==ResultCode.Purchased&&e.data.coinCount==68,"normal sells level 5 inclusive");
  foreach(int level in new[]{6,9,10,13,15,21}){
   e=Fresh(200000000);int id=level<10?10350+level:110350000+level;
   e.s.Id=id;e.s.Tier=level;SpellConfig.dic[id]=new SpellConfig{level=level,priceCoin=76527504,width=1};
   var high=e.Price(e.s);Assert(high!=null&&high.Tier==level&&high.ItemId==id&&high.Gold==76527504,"native price for tier "+level);
   Assert(e.Buy(e.s).Result==ResultCode.Purchased&&e.data.bagSpellDatas[0].id==id&&e.data.coinCount==123472496,"correct rank, exact debit "+level);
   e=Fresh();e.s.Id=id;e.s.Tier=level;
   Assert(e.Buy(e.s).Result==ResultCode.Gated&&e.data.coinCount==100&&e.data.bagSpellDatas[0]==null,"insufficient funds at "+level);
  }
  e=Fresh();e.s.Id=110350099;e.s.Tier=99;
  Assert(e.Price(e.s)==null&&e.Buy(e.s).Result==ResultCode.Gated&&e.data.coinCount==100,"cannot invent missing levels");
  Assert(e.Price(e.w)!=null&&e.Price(e.p)!=null,"normal unrelated categories untouched");
  e=Fresh();e.s.Tier=SpellConfig.dic[Spell].level=5;ink=e.guard.Arm(e.Price(e.s));SpellConfig.dic[Spell].level=6;e.s.Tier=6;
  Assert(e.guard.Buy(ink).Result==ResultCode.Gated&&e.data.coinCount==100,"checkout rejects quote for a different rank");
  e=Fresh(100,true);e.s.Tier=SpellConfig.dic[Spell].level=6;
  Assert(e.Price(e.s)!=null&&e.Buy(e.s).Result==ResultCode.Purchased&&e.data.coinCount==36,"existing Endless sale path allows eligible level 6");

  foreach(var which in new[]{GoodsKind.Spell,GoodsKind.Wand,GoodsKind.Potion}){
   e=Fresh();NativeOverflow.Available=true;
   var selected=which==GoodsKind.Spell?e.s:which==GoodsKind.Wand?e.w:e.p;
   if(which==GoodsKind.Spell)e.data.bagSpellDatas=new List<SlotData>{new SlotData(5),new SlotData(5),new SlotData(5),new SlotData(5),new SlotData(5),new SlotData(5)};
   else if(which==GoodsKind.Wand){e.data.wandCfgs[1]=new WandConfig{id=18};e.data.wandCfgs[2]=new WandConfig{id=19};}
   else e.data.potionIDs=new List<int>{555,556,557};
   var itemQuote=e.Price(selected);var l=e.adapter.Read(itemQuote);
   Assert(l!=null&&l.HasRoom&&l.CanCommit&&l.Delivery==DeliveryKind.Floor,"verified full "+which);
   var bBag=e.data.bagSpellDatas;var pIDs=e.data.potionIDs;var wCfgs=e.data.wandCfgs;
   var wrong=e.guard.Arm(itemQuote,DeliveryKind.Inventory);
   Assert(e.guard.Buy(wrong).Result==ResultCode.RetryWithFreshQuote&&e.data.coinCount==100&&NativeOverflow.Drops==0,"unaccepted ground destination "+which);
   var floor=e.guard.Arm(itemQuote,DeliveryKind.Floor);
   var bought=e.guard.Buy(floor);
   Assert(bought.Result==ResultCode.Purchased&&bought.Delivery==DeliveryKind.Floor&&NativeOverflow.Drops==1&&e.data.coinCount==100-itemQuote.Gold,"one matching ground delivery "+which);
   Assert(ReferenceEquals(bBag,e.data.bagSpellDatas)&&ReferenceEquals(pIDs,e.data.potionIDs)&&ReferenceEquals(wCfgs,e.data.wandCfgs),"old owned inventories unchanged "+which);
   Assert(e.guard.Buy(floor).Gate==GateCode.InvalidIntent&&NativeOverflow.Drops==1,"no repeated drop "+which);
  }
  e=Fresh();NativeOverflow.Available=true;
  Assert(e.adapter.Read(e.Price(e.s)).Delivery==DeliveryKind.Inventory&&e.Buy(e.s).Result==ResultCode.Purchased&&NativeOverflow.Drops==0,"native bag has priority over floor");
  e=Fresh();NativeOverflow.Available=true;e.data.potionIDs=new List<int>{34,35,36};ink=e.guard.Arm(e.Price(e.p),DeliveryKind.Floor);e.data.potionIDs[1]=0;
  Assert(e.guard.Buy(ink).Gate==GateCode.PriceChanged&&e.data.coinCount==100&&NativeOverflow.Drops==0,"route switch floor to inventory requires reselection");
  e=Fresh();NativeOverflow.Available=true;e.data.potionIDs=new List<int>{34,35,36};NativeOverflow.Injected=DropWrite.Unchanged;ink=e.guard.Arm(e.Price(e.p),DeliveryKind.Floor);
  Assert(e.guard.Buy(ink).Result==ResultCode.RetryWithFreshQuote&&e.data.coinCount==100&&NativeOverflow.Drops==0,"clean floor failure does not charge");
  e=Fresh();NativeOverflow.Available=true;e.data.potionIDs=new List<int>{34,35,36};NativeOverflow.Injected=DropWrite.Uncertain;ink=e.guard.Arm(e.Price(e.p),DeliveryKind.Floor);
  Assert(e.guard.Buy(ink).Result==ResultCode.InDoubt&&e.guard.IsLocked&&e.data.coinCount==100,"uncertain object locks without charge");
  Assert(e.guard.Buy(ink).Result==ResultCode.InDoubt&&NativeOverflow.Drops==0,"uncertain object cannot duplicate");
  e=Fresh();NativeOverflow.Available=true;e.shop.InventoryInputClear=false;
  Assert(e.Buy(e.s).Result==ResultCode.Gated&&e.data.coinCount==100&&NativeOverflow.Drops==0,"native drag never purchased through");
  e=Fresh();NativeOverflow.Available=true;PlayerMgr.Inst.Wands[1].WandIndex=0;
  Assert(e.Buy(e.w).Result==ResultCode.Gated&&e.data.coinCount==100&&NativeOverflow.Drops==0,"corrupt wand row is not high-confidence full");

  e=Fresh();var player=PlayerMgr.Inst;
  var saleWand=new WandConfig{id=18,normalSlots=new[]{new SlotData(5),new SlotData(6){isAllFieldSharedSpell=true}}};
  e.data.wandCfgs[1]=saleWand;
  foreach(int mode in new[]{0,2,3,4,7,8,9,10,11}){
   Wand.Fixture=mode;
   Assert(NativeWands.CanRemoveWithoutSpill(player,e.data,1)==(mode==0||mode==11),"real detached-sale preflight fixture "+mode);
   Assert(ReferenceEquals(e.data.wandCfgs[1],saleWand)&&saleWand.normalSlots[0].id==5&&saleWand.normalSlots[1].id==6&&e.data.coinCount==100,"preflight leaves live config and wallet untouched "+mode);
  }
  Console.WriteLine("Real compiled adapter over detached simulated game boundaries: "+tests+" checks across spell, wand, potion and injected faults.");
 }
}
