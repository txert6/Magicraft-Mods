// Detached verification host ONLY. Never compiled into the game plugin or used for a real purchase.
using System;
using System.Collections.Generic;
using Magicraft.ChoiceShop.Direct;
using Magicraft.ChoiceShop.UnityUI;
namespace UnityEngine{internal class CompilationMarker{}}
namespace Magicraft.ChoiceShop.UnityUI{
 public sealed class Goods {public GoodsKind Kind;public int Id,Tier;public Goods(GoodsKind k,int id,int tier){Kind=k;Id=id;Tier=tier;}}
}
namespace Jasper.Magicraft.FreeShop{
 internal static class NativeOverflow {
  internal static bool Available;internal static int Drops;internal static DropWrite Injected=DropWrite.Dropped;
  internal static bool Ready(ChoiceShop shop){return Available&&shop.ShopIsLive;}
  internal static DropWrite Commit(ChoiceShop shop,Goods item,Func<bool> before,Action debit) {
   if(!Ready(shop)||!before())return DropWrite.Unchanged;
   if(Injected!=DropWrite.Dropped)return Injected;
   Drops++;debit();return DropWrite.Dropped;
  }
 }
 public sealed class ChoiceShop {
  public bool ShopIsLive=true,TransactionalSignature=true,InventoryInputClear=true;public string Scope="ordinary:1";public readonly List<Goods> stock=new List<Goods>();
  public Goods Find(GoodsKind kind,int id,int tier){return stock.Find(x=>x.Kind==kind&&x.Id==id&&x.Tier==tier);}
  public void Record(string ignored,Exception e){}
 }
}
public enum ItemType {Wand,Spell,Potion}
public struct ItemInfo{public ItemType kind;public int id;public ItemInfo(ItemType k,int i,int quantity){kind=k;id=i;}}
public struct Item{
 public ItemInfo info;public float priceFactor;public bool isStore,isEndlessNormalStoreItem;
 public bool UsesHPPrice{get{return false;}}
 public int GetFinalPrice(){int price=info.kind==ItemType.Wand?WandConfig.dic[info.id].priceCoin:info.kind==ItemType.Potion?PotionConfig.dic[info.id].priceCoin:SpellConfig.dic[info.id].priceCoin;return (int)(price*priceFactor*(GameMgr.InEndlessMode?GameConst.endlessGeneralPriceIncreaseRatio:1f));}
}
public static class GameMgr{public static bool InEndlessMode;}
public static class GameConst{public static float endlessGeneralPriceIncreaseRatio=2f;}
public sealed class SpellConfig{public static readonly Dictionary<int,SpellConfig> dic=new Dictionary<int,SpellConfig>();public int level=1,priceCoin,width=1;public static int ResolveCurrentModeID(int i){return i;}}
public sealed class PotionConfig{public static readonly Dictionary<int,PotionConfig> dic=new Dictionary<int,PotionConfig>();public int priceCoin;}
public sealed class SlotData{
 public int id,specialInt,mimicSpellID,slotSpellExtraLevel;public bool isAllFieldSharedSpell;public SlotData sealSlotOwner;
 public bool isSealSlot{get{return sealSlotOwner!=null;}}public SlotData(){}public SlotData(int id){this.id=id;}
 public int GetFinalSlotCost(){return SpellConfig.dic[id].width;}
 public SlotData Copy(){return (SlotData)MemberwiseClone();}
}
public static class SlotDataArrayExtend{
 public static bool FaultBag;
 public static SlotData[] Bag_DeepCopy(SlotData[] s){
  var d=(SlotData[])s.Clone();for(int i=0;i<d.Length;i++)if(d[i]!=null)d[i]=d[i].Copy();
  for(int i=0;i<d.Length;i++)if(d[i]!=null&&d[i].isSealSlot)d[i].sealSlotOwner=d[Array.IndexOf(s,s[i].sealSlotOwner)];return d;
 }
 public static bool Bag_CanSetSpell(SlotData[] s,bool[] f,SlotData x,int i){int n=x.GetFinalSlotCost();if(i<0||i+n>s.Length)return false;for(int j=i;j<i+n;j++)if(s[j]!=null)return false;return true;}
 public static bool Bag_CanSetSlotWithPush(SlotData[] s,bool[] f,SlotData x,int i){int empty=0;foreach(var e in s)if(e==null)empty++;return i>=0&&i<s.Length&&s[i]==null&&empty>=x.GetFinalSlotCost();}
 public static void Bag_SetSlot(SlotData[] s,bool[] f,SlotData x,int i){if(!Bag_CanSetSpell(s,f,x,i))throw new Exception("no room");s[i]=x;for(int j=i+1;j<i+x.GetFinalSlotCost();j++)s[j]=new SlotData{sealSlotOwner=x};}
 public static void Bag_SetSlotWithPush(SlotData[] s,bool[] f,SlotData x,int i){
  var old=(SlotData[])s.Clone();Array.Clear(s,0,s.Length);int pos=0;bool placed=false;
  for(int j=0;j<old.Length;j++){if(j==i){Bag_SetSlot(s,f,x,pos);pos+=x.GetFinalSlotCost();placed=true;}
   if(old[j]==null||old[j].isSealSlot)continue;
   old[j].specialInt=0;Bag_SetSlot(s,f,old[j],pos);pos+=old[j].GetFinalSlotCost();}
  if(FaultBag)s[0]=null;if(!placed)throw new Exception("mock placement");
 }
}
public sealed class WandConfig{
 public static readonly Dictionary<int,WandConfig> dic=new Dictionary<int,WandConfig>();
 public int id,priceCoin; public SlotData[] normalSlots=new SlotData[2],postSlots=new SlotData[0],transIntoPostslotData=new SlotData[0];
 public bool[] normalSlotIsLock=new bool[2],postSlotIsLock=new bool[0],transIntoPostslotLockData=new bool[0];public int? postSlotCountBeforeSolidification;
 public WandConfig Copy(){var c=(WandConfig)MemberwiseClone();c.normalSlots=SlotDataArrayExtend.Bag_DeepCopy(normalSlots);c.postSlots=SlotDataArrayExtend.Bag_DeepCopy(postSlots);c.normalSlotIsLock=(bool[])normalSlotIsLock.Clone();return c;}
 public void ApplyCurrentModeSpellReplacements(){}
}
public sealed class Wand{
 public static int Fixture;public int WandIndex,HydrationCount;public float CurrentMP,MaxMP=100;
 public static implicit operator bool(Wand c){return c!=null;}
 public WandConfig WandCfg{get{return PlayerMgr.Inst.BaData.wandCfgs[WandIndex];}}
 internal sealed class SlotLayout{
  public readonly List<SlotData> removed=new List<SlotData>();private SlotData[] planned;
  public SlotLayout(SlotData[] slots){planned=slots;}
  public void Apply(WandConfig c){c.normalSlots=planned;}
 }
 private static bool TryPlanWandTransfer(WandConfig[] cfg,int index,List<SlotData> unused,out SlotLayout[] layout,out List<SlotData> pending){
  layout=null;pending=new List<SlotData>();if(Fixture==3)return false;if(Fixture==4)pending.Add(new SlotData(5));
  var slots=new List<SlotLayout>();for(int i=0;i<cfg.Length;i++)if(cfg[i]!=null){var a=cfg[i].normalSlots;if(i!=index&&Fixture==2)a=new SlotData[a.Length+1];slots.Add(new SlotLayout(a));}layout=slots.ToArray();return true;
 }
 public void Initialize(int i){WandIndex=i;if(Fixture==5&&WandCfg!=null)throw new Exception("injected initialize");}
 private void FinishSlotLayout(bool fade,bool training){HydrationCount++;if(Fixture==6){PlayerMgr.Inst.BaData.coinCount--;throw new Exception("externally changed wallet");}}
}
public sealed class BattleData{public int coinCount,wandMaxCount;public List<SlotData> bagSpellDatas;public List<int> potionIDs;public List<WandConfig> wandCfgs;}
public sealed class PlayerMgr{
 public static PlayerMgr Inst;public BattleData BaData;public object ItemCtrller=new object(); public List<Wand> Wands;public int SelectedWandIndex;
 private static bool TryPlanDetachedWand(WandConfig item,bool strip,out Wand.SlotLayout plan,out List<SlotData> pending){
  plan=null;pending=new List<SlotData>();if(strip||Wand.Fixture==7)return false;
  var normal=(SlotData[])item.normalSlots.Clone();plan=new Wand.SlotLayout(normal);
  if(Wand.Fixture==8)plan.removed.Add(new SlotData(5));
  if(Wand.Fixture==9)pending.Add(new SlotData(5));
  if(Wand.Fixture==10)normal[0]=null;
  if(Wand.Fixture==11)normal[1]=null; // synthetic echo can disappear without a loss
  return true;
 }
}
public sealed class UIPotionsController{public static implicit operator bool(UIPotionsController c){return c!=null;}}
public sealed class UIPlayerDataMgr{
 public static UIPlayerDataMgr Inst=new UIPlayerDataMgr(); public UIPotionsController uiPotionsCtrller=new UIPotionsController();
 public static implicit operator bool(UIPlayerDataMgr c){return c!=null;}
 public void WandUpdate(int slot){}
}
