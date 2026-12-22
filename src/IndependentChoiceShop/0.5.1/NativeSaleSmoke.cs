// Detached functional checks: exercise the production NativeSales.cs adapter over a simulated game boundary.
// Nothing here is linked into IndependentChoiceShop.dll or loaded in the player's game.
using System;
using System.Collections.Generic;
using System.Linq;
using Magicraft.ChoiceShop.Direct;
using Magicraft.ChoiceShop.UnityUI;
using Jasper.Magicraft.FreeShop;
public enum ItemDropType {Common,Rare,Epic,Special}
public class SpellConfig {public static Dictionary<int,SpellConfig> dic=new Dictionary<int,SpellConfig>();public int id,level,priceCoin;public string GetName(bool x){return "spell"+id;} public static int ResolveCurrentModeID(int id){return id;}}
public class PotionConfig {public static Dictionary<int,PotionConfig> dic=new Dictionary<int,PotionConfig>();public int id,priceCoin;}
public class RelicConfig {public static Dictionary<int,RelicConfig> dic=new Dictionary<int,RelicConfig>();public int id,level,priceCoin;public ItemDropType Rarity;public string GetName(bool a,object b){return "r"+id;}}
public class SlotData {public int id,specialInt,mimicSpellID,slotSpellExtraLevel;public bool isSealSlot,isAllFieldSharedSpell;public SlotData owner;public SlotData sealSlotOwner {get{return owner;}}public SlotData(int i){id=i;}}
public class WandConfig {public static Dictionary<int,WandConfig> dic=new Dictionary<int,WandConfig>();public int id,priceCoin;public SlotData[] normalSlots=new SlotData[2],postSlots=new SlotData[1],transIntoPostslotData=new SlotData[0];public bool[] normalSlotIsLock=new bool[2],postSlotIsLock=new bool[1];}
public class Wand {public int WandIndex;public WandConfig WandCfg;public static implicit operator bool(Wand w){return w!=null;}}
public class BattleData {public int coinCount=100,wandMaxCount=8;public List<SlotData> bagSpellDatas=new List<SlotData>();public List<int> potionIDs=new List<int>();public List<RelicConfig> relicCfgs=new List<RelicConfig>();public List<WandConfig> wandCfgs=new List<WandConfig>();public int pool;public void BackRelicToPool(int id,int n){pool+=n;}}
public class ItemController {
 public PlayerMgr p;public Action onRemove;public int failure;
 public void PotionRemove(int i){if(failure==1)return;if(failure==2)throw new Exception("before");p.data.potionIDs[i]=0;if(onRemove!=null)onRemove();if(failure==3)throw new Exception("after");}
 public void RelicRemove(int id,int n){var r=p.data.relicCfgs.Find(e=>e.id==id);if((r.level-=n)==0)p.data.relicCfgs.Remove(r);}
}
public class PlayerMgr {public static PlayerMgr Inst;public BattleData data;public List<Wand> Wands=new List<Wand>();public int SelectedWandIndex;public ItemController ItemCtrller;public int worldDrops;public bool spillRisk,dropOnlyData;
 public bool TryExchangeSpellMaterials(int[] ids,object result,int n,out bool placed){placed=false;int i=data.bagSpellDatas.FindIndex(s=>s!=null&&!s.isSealSlot&&!s.isAllFieldSharedSpell&&s.id==ids[0]);if(i<0)return false;var sold=data.bagSpellDatas[i];for(int j=0;j<data.bagSpellDatas.Count;j++)if(data.bagSpellDatas[j]==sold||(data.bagSpellDatas[j]!=null&&data.bagSpellDatas[j].owner==sold))data.bagSpellDatas[j]=null;return true;}
 public bool DropWand(int slot,bool spawn,object where){if(spawn)worldDrops++;if(!dropOnlyData)Wands[slot].WandCfg=null;data.wandCfgs[slot]=null;return true;}
}
namespace Jasper.Magicraft.FreeShop {
 public static class NativeWands { public static bool CanRemoveWithoutSpill(PlayerMgr p,BattleData d,int s){return !p.spillRisk;} }
 public sealed class SaleGate { public bool IsLocked; }
 public sealed partial class ChoiceShop {
  public bool signature=true,CanShow=true,InventoryInputClear=true,endless;public SaleGate gate=new SaleGate();public BattleData run=new BattleData();public string Scope="room1";public int notices;public bool hudFault;
  public int rejectSpell;
  public Quote QuoteFor(Goods x){if(x.Id==rejectSpell)return null;var c=SpellConfig.dic[x.Id];int gp=c.priceCoin*(endless?2:1);return gp<1?null:new Quote(Scope,x.Kind,x.Id,x.Tier,"normal"+gp,gp,PayKind.Gold,true,true);}
  Goods ForSpell(SpellConfig v){return new Goods(GoodsKind.Spell,v.id,v.level,"same name","spell",10);}
  Goods ForPotion(PotionConfig v){return new Goods(GoodsKind.Potion,v.id,1,"p","p");}
  Goods ForWand(WandConfig v){return new Goods(GoodsKind.Wand,v.id,1,"w","w");}
  void Record(string log,Exception e){} void NotifyUiAfterConfirmed(Goods g,DeliveryKind d){notices++;if(hudFault)throw new Exception("HUD");}
 }
}
class NativeSaleSmoke {
 static int passes; static ChoiceShop s; static PlayerMgr p;
 static void A(bool v,string fact){if(!v)throw new Exception(fact);passes++;}
 static ChoiceShop New(){
  s=new ChoiceShop();p=PlayerMgr.Inst=new PlayerMgr{data=s.run};p.ItemCtrller=new ItemController{p=p};
  SpellConfig.dic.Clear();PotionConfig.dic.Clear();RelicConfig.dic.Clear();WandConfig.dic.Clear();
  SpellConfig.dic[10]=new SpellConfig{id=10,level=1,priceCoin=7};SpellConfig.dic[11]=new SpellConfig{id=11,level=2,priceCoin=11};
  PotionConfig.dic[30]=new PotionConfig{id=30,priceCoin=9};
  var own=new SlotData(10);s.run.bagSpellDatas.AddRange(new[]{own,new SlotData(10){isSealSlot=true,owner=own},new SlotData(11),new SlotData(10){isAllFieldSharedSpell=true},new SlotData(10)});
  s.run.potionIDs.AddRange(new[]{30,30,30,0});foreach(var rarity in new[]{ItemDropType.Rare,ItemDropType.Special}){var r=new RelicConfig{id=rarity==ItemDropType.Special?42:41,level=2,priceCoin=5,Rarity=rarity};RelicConfig.dic[r.id]=r;s.run.relicCfgs.Add(r);}
  for(int i=0;i<6;i++){var w=new WandConfig{id=20,priceCoin=13};if(i==2)w.normalSlots[0]=new SlotData(10);if(i==3)w.postSlots[0]=new SlotData(11);if(i==4)w.transIntoPostslotData=new[]{new SlotData(10)};s.run.wandCfgs.Add(w);p.Wands.Add(new Wand{WandIndex=i,WandCfg=w});WandConfig.dic[w.id]=w;}
  return s;
 }
 static Goods Pick(GoodsKind k){return s.OwnedItems(k)[0];}
 static void Main(){
  New();var a=s.OwnedItems(GoodsKind.Spell);A(a.Count==2&&a[0].Owned==2&&a[1].Tier==2,"exact ids, owners only");var g=a[0];var q=s.SaleOffer(g);A(q.Gold==5&&s.run.coinCount==100&&s.QuoteFor(g).Gold==7,"nonmutating quotation");var r=s.Sell(g,q,2);A(r.Sold==2&&r.Income==10&&s.run.coinCount==110,"confirmed bulk sale");A(s.run.bagSpellDatas[1]==null&&s.run.bagSpellDatas[2].id==11&&s.run.bagSpellDatas[3].isAllFieldSharedSpell&&s.run.wandCfgs[2].normalSlots[0].id==10,"wide footprint, alternate rank, shared/equipped preserved");A(s.Sell(g,q,2).Sold==0&&s.run.coinCount==110,"no duplicate commit");A(s.notices==1,"single notification");
  New();s.endless=true;g=Pick(GoodsKind.Potion);q=s.SaleOffer(g);A(q.Gold==4,"endless odd round down");r=s.Sell(g,q,2);A(r.Income==8&&s.run.coinCount==108&&s.run.potionIDs.Count(id=>id==30)==1,"two potions removed singly");A(s.Sell(g,q,1).Sold==0,"reject stale click");
  New();a=s.OwnedItems(GoodsKind.Wand);A(a.Count==4&&a.Select(x=>x.WandSlot).SequenceEqual(new[]{1,2,3,5}),"allow loaded spare but not active or unmatched transformed cells");g=a[3];q=s.SaleOffer(g);p.SelectedWandIndex=5;A(s.Sell(g,q,1).Sold==0&&s.run.coinCount==100,"selected after quote");p.SelectedWandIndex=0;g=s.OwnedItems(GoodsKind.Wand)[3];q=s.SaleOffer(g);r=s.Sell(g,q,1);A(r.Sold==1&&s.run.coinCount==113&&p.worldDrops==0&&s.run.wandCfgs[5]==null&&s.run.wandCfgs[1]!=null,"remove exact instance without drop");
  New();s.endless=true;g=Pick(GoodsKind.Spell);q=s.SaleOffer(g);A(s.QuoteFor(g).Gold==14&&q.Gold==11,"endless spell uses current normal buy price x 0.8, not x 0.5");
  New();s.rejectSpell=10;A(s.OwnedItems(GoodsKind.Spell).All(x=>x.Id!=10)&&s.OwnedItems(GoodsKind.Wand).All(x=>x.WandSlot!=2),"no exact GOLD price: reject spell and loaded wand");
  New();var loaded=s.run.wandCfgs[2];var spell=loaded.normalSlots[0];
  loaded.normalSlots=new[]{spell,new SlotData(10){isSealSlot=true,owner=spell},new SlotData(10){isAllFieldSharedSpell=true},new SlotData(11)};
  loaded.normalSlotIsLock=new[]{false,false,false,true};
  var template=new WandConfig{id=20,priceCoin=13,normalSlots=new[]{null,null,null,new SlotData(11)},normalSlotIsLock=new[]{false,false,false,true}};
  WandConfig.dic[20]=template;
  loaded.postSlots[0]=new SlotData(11);loaded.transIntoPostslotData=new[]{loaded.postSlots[0]};
  g=s.OwnedItems(GoodsKind.Wand).Single(x=>x.WandSlot==2);q=s.SaleOffer(g);
  A(q.Gold==26&&q.Disclosure.Contains("杖身")&&q.Disclosure.Contains("普通 1")&&q.Disclosure.Contains("后置 1")&&!q.Disclosure.Contains("普通 2")&&!q.Disclosure.Contains("普通 3")&&!q.Disclosure.Contains("普通 4")&&q.Disclosure.Contains("合计"),"wand item breakdown, no locked/shared/footprint or transformed alias double count");
  spell.specialInt=7;A(s.Sell(g,q,1).Sold==0&&s.run.coinCount==100,"same price slot fingerprint changed");spell.specialInt=0;
  loaded.normalSlots[3]=new SlotData(10);A(s.Sell(g,q,1).Sold==0&&s.run.coinCount==100,"unknown lock refused");loaded.normalSlots[3]=new SlotData(11);
  loaded.normalSlots[1].owner=null;A(s.SaleOffer(g)==null,"invalid wide placeholder is refused without crash");loaded.normalSlots[1].owner=spell;
  p.spillRisk=true;A(s.Sell(g,q,1).Sold==0&&s.run.coinCount==100&&s.run.wandCfgs[2]==loaded,"unsafe native plan cannot remove or credit");p.spillRisk=false;
  g=s.OwnedItems(GoodsKind.Wand).Single(x=>x.WandSlot==2);q=s.SaleOffer(g);r=s.Sell(g,q,1);
  A(r.Sold==1&&r.Income==26&&s.run.coinCount==126&&s.run.wandCfgs[2]==null&&p.Wands[2].WandCfg==null&&p.worldDrops==0&&s.run.bagSpellDatas[0]!=null&&s.run.wandCfgs[0]!=null,"loaded wand plus contents sold exactly once, other stock intact");
  A(s.Sell(g,q,1).Sold==0&&s.run.coinCount==126,"reject duplicate loaded wand sale");
  New();g=s.OwnedItems(GoodsKind.Wand).Single(x=>x.WandSlot==2);q=s.SaleOffer(g);p.dropOnlyData=true;
  A(s.Sell(g,q,1).Sold==0&&s.run.coinCount==100&&p.Wands[2].WandCfg!=null,"do not credit partial removal");
  foreach(bool endlessMode in new[]{false,true}){
   New();s.endless=endlessMode;var allowed=Pick(GoodsKind.Potion);var allowedQuote=s.SaleOffer(allowed);
   A(s.OwnedItems(GoodsKind.Relic).Count==0,"no relic listing in either mode");
   foreach(var relic in s.run.relicCfgs){
    var forged=new Goods(GoodsKind.Relic,relic.id,1,"relic","test"){Owned=relic.level,SaleInstance=relic};
    var old=new Quote(s.Scope,GoodsKind.Relic,relic.id,1,"sell:-1:"+relic.level+":"+endlessMode,endlessMode?2:5,PayKind.Gold,true,true);
    A(s.SaleOffer(forged)==null,"no normal or unique relic quote");
    A(s.Sell(forged,old,1).Sold==0,"reject old or forged relic offer");
    A(s.Sell(forged,allowedQuote,1).Sold==0&&s.Sell(allowed,old,1).Sold==0,"reject mixed offer and stock categories");
   }
   A(s.run.relicCfgs.Count==2&&s.run.relicCfgs.All(x=>x.level==2)&&s.run.pool==0&&s.run.coinCount==100&&s.notices==0&&s.run.potionIDs.Count(id=>id==30)==3,"relics, wallet, other stock, pool and HUD untouched");
   A(s.Sell(allowed,allowedQuote,1).Sold==1,"relic refusal does not invalidate existing potion offer");
  }
  New();g=Pick(GoodsKind.Potion);q=s.SaleOffer(g);A(s.Sell(g,q,0).Sold==0&&s.Sell(g,q,4).Sold==0,"reject quantity");s.run.coinCount=int.MaxValue-8;A(s.Sell(g,q,1).Sold==0&&s.run.potionIDs[0]==30,"balance overflow");s.run.coinCount=int.MaxValue-9;r=s.Sell(g,q,1);A(r.Sold==1&&s.run.coinCount==int.MaxValue,"exact ceiling");
  New();g=Pick(GoodsKind.Potion);q=s.SaleOffer(g);PotionConfig.dic[30].priceCoin++;A(s.Sell(g,q,1).Sold==0&&s.run.coinCount==100,"changed price");PotionConfig.dic[30].priceCoin--;s.Scope="room2";A(s.Sell(g,q,1).Sold==0,"changed room");s.Scope="room1";s.run.potionIDs[0]=0;A(s.Sell(g,q,1).Sold==0,"changed stock");
  New();g=Pick(GoodsKind.Potion);q=s.SaleOffer(g);s.gate.IsLocked=true;A(s.Sell(g,q,1).Sold==0,"shared gate");s.gate.IsLocked=false;s.InventoryInputClear=false;A(s.Sell(g,q,1).Sold==0,"dragging");s.InventoryInputClear=true;Pick(GoodsKind.Spell);A(s.Sell(g,q,1).Sold==0,"stale owner after tab switch");
  foreach(int mode in new[]{1,2,3}){New();p.ItemCtrller.failure=mode;g=Pick(GoodsKind.Potion);q=s.SaleOffer(g);r=s.Sell(g,q,3);A(r.Sold==(mode==3?1:0)&&s.run.coinCount==(mode==3?109:100)&&r.Notice.Length>0,"callback "+mode);}
  New();g=Pick(GoodsKind.Potion);q=s.SaleOffer(g);bool nested=false;p.ItemCtrller.onRemove=()=>{nested=s.Sell(g,q,1).Sold==0;s.CanShow=false;};r=s.Sell(g,q,3);A(nested&&r.Sold==1&&r.Income==9&&s.run.coinCount==109,"no reentry, halt after scene change");
  New();s.hudFault=true;g=Pick(GoodsKind.Potion);q=s.SaleOffer(g);r=s.Sell(g,q,1);A(r.Sold==1&&s.run.coinCount==109&&s.Sell(g,q,1).Sold==0,"HUD failure not duplicate");
  New();A(Sales.SpellUnit(1)==0&&Sales.SpellUnit(2)==1&&Sales.SpellUnit(int.MaxValue)==1717986917,"percent rounds down without overflow");A(Sales.Maximum(555,1,0)==99&&Sales.Maximum(3,4,-1)==0&&Sales.Maximum(4,0,5)==0,"input bounds");Console.WriteLine("Native sales adapter: "+passes+" scenario assertions passed (production adapter, simulated game boundary).");
 }
}
