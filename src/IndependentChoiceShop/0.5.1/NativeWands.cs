using System;
using System.Collections.Generic;
using System.Reflection;
using Magicraft.ChoiceShop.Direct;
namespace Jasper.Magicraft.FreeShop {
 // Game build-specific reflection: resolve exact signature once; any missing binding disables wand purchase.
 internal sealed class NativeWands {
  readonly Type planType;
  readonly MethodInfo plan,apply,finish,detach;
  readonly FieldInfo removed;
  public NativeWands() {
   const BindingFlags hidden=BindingFlags.NonPublic;
   planType=typeof(Wand).GetNestedType("SlotLayout",hidden);
   if(planType==null)return;
   plan=typeof(Wand).GetMethod("TryPlanWandTransfer",BindingFlags.Static|hidden,null,
        new[]{typeof(WandConfig[]),typeof(int),typeof(List<SlotData>),planType.MakeArrayType().MakeByRefType(),typeof(List<SlotData>).MakeByRefType()},null);
   apply=planType.GetMethod("Apply",BindingFlags.Instance|BindingFlags.Public,null,new[]{typeof(WandConfig)},null);
   removed=planType.GetField("removed",BindingFlags.Instance|BindingFlags.Public);
   detach=typeof(PlayerMgr).GetMethod("TryPlanDetachedWand",BindingFlags.Static|hidden,null,
        new[]{typeof(WandConfig),typeof(bool),planType.MakeByRefType(),typeof(List<SlotData>).MakeByRefType()},null);
   finish=typeof(Wand).GetMethod("FinishSlotLayout",BindingFlags.Instance|hidden,null,new[]{typeof(bool),typeof(bool)},null);
  }
  public bool Linked {get{return plan!=null&&plan.ReturnType==typeof(bool)&&apply!=null&&apply.ReturnType==typeof(void)&&finish!=null&&finish.ReturnType==typeof(void)&&removed!=null;}}
  internal static int Vacant(PlayerMgr player,BattleData data) {int at;return TryVacant(player,data,out at)?at:-1;}
  internal static bool TryVacant(PlayerMgr player,BattleData data,out int slot) {
   slot=-1;if(player==null||data==null||player.Wands==null||data.wandCfgs==null||player.Wands.Count!=data.wandCfgs.Count||
      data.wandMaxCount!=data.wandCfgs.Count||data.wandCfgs.Count<=0)return false;
   var cfgs=data.wandCfgs.ToArray();var valid=new bool[cfgs.Length];
   for(int i=0;i<cfgs.Length;i++){var w=player.Wands[i];valid[i]=w&&w.WandIndex==i&&ReferenceEquals(w.WandCfg,cfgs[i]);if(!valid[i])return false;}
   slot=WandSlotRules.FirstVacant(cfgs,valid);return true;
  }
  static bool Flags(bool[] a,bool[] b){
   if(a==null||b==null)return a==b;if(a.Length!=b.Length)return false;
   for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;return true;
  }
  internal static bool SpellCells(SlotData[] a,SlotData[] b) {
   if(a==null||b==null)return a==b;if(a.Length!=b.Length)return false;
   for(int i=0;i<a.Length;i++){
    var x=a[i];var y=b[i];if(x==null||y==null){if(x!=y)return false;continue;}
    if(x.isSealSlot!=y.isSealSlot)return false;
    if(x.isSealSlot){
     int from=Array.IndexOf(a,x.sealSlotOwner),to=Array.IndexOf(b,y.sealSlotOwner);
     if(from<0||from!=to)return false;
    }else if(x.id!=y.id||x.mimicSpellID!=y.mimicSpellID||x.specialInt!=y.specialInt||
             x.isAllFieldSharedSpell!=y.isAllFieldSharedSpell||x.slotSpellExtraLevel!=y.slotSpellExtraLevel)return false;
   }
   return true;
  }
  internal static bool Same(WandConfig a,WandConfig b) {
   return a!=null&&b!=null&&a.id==b.id&&SpellCells(a.normalSlots,b.normalSlots)&&SpellCells(a.postSlots,b.postSlots)&&
      Flags(a.normalSlotIsLock,b.normalSlotIsLock)&&Flags(a.postSlotIsLock,b.postSlotIsLock)&&
      Flags(a.transIntoPostslotLockData,b.transIntoPostslotLockData)&&
      (a.transIntoPostslotData==null?0:a.transIntoPostslotData.Length)==(b.transIntoPostslotData==null?0:b.transIntoPostslotData.Length)&&a.postSlotCountBeforeSolidification==b.postSlotCountBeforeSolidification;
  }
  internal static Dictionary<string,int> Spells(WandConfig w){
   var d=new Dictionary<string,int>();
   foreach(var a in new[]{w.normalSlots,w.postSlots})if(a!=null)foreach(var s in a)if(s!=null&&!s.isSealSlot&&!s.isAllFieldSharedSpell){
    string k=s.id.ToString()+":"+s.specialInt;int c;d.TryGetValue(k,out c);d[k]=c+1;
   }
   return d;
  }
  internal static bool SameOwnedSpells(Dictionary<string,int> expected,WandConfig staged){
   var actual=Spells(staged);if(expected.Count!=actual.Count)return false;
   foreach(var k in expected){int c;if(!actual.TryGetValue(k.Key,out c)||c!=k.Value)return false;}
   return true;
  }
  internal WandConfig Plan(WandConfig[] originals,WandConfig candidate,int slot) {
   if(!Linked||originals==null||candidate==null||slot<0||slot>=originals.Length||originals[slot]!=null)return null;
   var c=new WandConfig[originals.Length];
   // Deep native copy preserves owned slot data and rebinds placeholder ownership. No live
   // object goes into the native planner or SlotLayout.Apply, even for pre-existing gear.
   for(int i=0;i<c.Length;i++)c[i]=i==slot?candidate.Copy():originals[i]==null?null:originals[i].Copy();
   c[slot].ApplyCurrentModeSpellReplacements();
   var expected=Spells(c[slot]);var scopes=new List<SlotData>();
   object[] args={c,slot,scopes,null,null};
   if(!(bool)plan.Invoke(null,args))return null;
   var result=args[3] as Array;var pending=args[4] as List<SlotData>;
   if(result==null||pending==null||pending.Count!=0)return null;
   int k=0;
   for(int i=0;i<c.Length;i++){
    if(c[i]==null)continue;
    if(k>=result.Length)return null;var row=result.GetValue(k++);if(row==null)return null;
    var discarded=removed.GetValue(row) as List<SlotData>;if(discarded==null||discarded.Count!=0)return null;
    apply.Invoke(row,new object[]{c[i]});
    if(i!=slot&&!Same(originals[i],c[i]))return null;
   }
   return k==result.Length&&SameOwnedSpells(expected,c[slot])?c[slot]:null;
  }
  // A shared spell (and its mirrored footprint) does not belong to this physical wand.
  // The native planner may clear those echoes on removal without losing owned spells.
  static SlotData Physical(SlotData s){
   if(s==null||s.isAllFieldSharedSpell)return null;
   return s.isSealSlot&&s.sealSlotOwner!=null&&s.sealSlotOwner.isAllFieldSharedSpell?null:s;
  }
  static bool OwnedSlotsUnchanged(SlotData[] a,SlotData[] b){
   if(a==null||b==null)return a==b;
   if(a.Length!=b.Length)return false;
   for(int i=0;i<a.Length;i++){
    var x=Physical(a[i]);var y=Physical(b[i]);
    if(x==null||y==null){if(x!=y)return false;continue;}
    if(x.isSealSlot!=y.isSealSlot)return false;
    if(x.isSealSlot){
     int from=Array.IndexOf(a,x.sealSlotOwner);
     if(from<0||from!=Array.IndexOf(b,y.sealSlotOwner))return false;
    }else if(x.id!=y.id||x.specialInt!=y.specialInt||x.mimicSpellID!=y.mimicSpellID)return false;
   }
   return true;
  }
  static bool SaleContentsUnchanged(WandConfig a,WandConfig b){
   return a!=null&&b!=null&&a.id==b.id&&OwnedSlotsUnchanged(a.normalSlots,b.normalSlots)&&
    OwnedSlotsUnchanged(a.postSlots,b.postSlots)&&OwnedSlotsUnchanged(a.transIntoPostslotData,b.transIntoPostslotData)&&
    Flags(a.normalSlotIsLock,b.normalSlotIsLock)&&Flags(a.postSlotIsLock,b.postSlotIsLock);
  }
  static NativeWands salePlanner;
  internal static bool CanRemoveWithoutSpill(PlayerMgr p,BattleData data,int slot){
   if(salePlanner==null)salePlanner=new NativeWands();
   return salePlanner.CheckSale(p,data,slot);
  }
  bool CheckSale(PlayerMgr p,BattleData data,int slot){
   if(!Linked||detach==null||detach.ReturnType!=typeof(bool)||p==null||data==null||
      slot<0||slot>=data.wandCfgs.Count||data.wandCfgs[slot]==null)return false;
   var old=data.wandCfgs.ToArray();
   // The real DropWand(false) runs both detached and remaining-equipment planners.
   // Predict spill paths on cloned configurations without applying a layout to live objects.
   object[] detached={old[slot].Copy(),false,null,null};
   if(!(bool)detach.Invoke(null,detached)||detached[2]==null||
       !(detached[3] is List<SlotData> detachedFree)||detachedFree.Count!=0||
       !(removed.GetValue(detached[2]) is List<SlotData> detachedRemoved)||detachedRemoved.Count!=0)return false;
   apply.Invoke(detached[2],new[]{detached[0]});
   if(!SaleContentsUnchanged(old[slot],(WandConfig)detached[0]))return false;
   var scratch=new WandConfig[old.Length];
   for(int i=0;i<old.Length;i++)if(i!=slot&&old[i]!=null)scratch[i]=old[i].Copy();
   object[] args={scratch,slot,new List<SlotData>(),null,null};
   if(!(bool)plan.Invoke(null,args)||!(args[3] is Array rows)||!(args[4] is List<SlotData> pending)||pending.Count!=0)return false;
   int row=0;
   for(int i=0;i<scratch.Length;i++)if(scratch[i]!=null){
    if(row>=rows.Length)return false;
    var layout=rows.GetValue(row++);
    if(layout==null||!(removed.GetValue(layout) is List<SlotData> lost)||lost.Count!=0)return false;
    apply.Invoke(layout,new object[]{scratch[i]});
    if(!SaleContentsUnchanged(old[i],scratch[i]))return false;
   }
   return row==rows.Length;
  }
  internal void Initialize(Wand target,int slot) {
   target.Initialize(slot);
   // False suppresses releasing active payloads; only the previously empty wand is hydrated.
   finish.Invoke(target,new object[]{false,false});
   target.CurrentMP=target.MaxMP;
  }
 }
}
