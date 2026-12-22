using Magicraft.ChoiceShop.Direct;
namespace Jasper.Magicraft.FreeShop {
 internal static class NativeBagShadow {
  internal static int Find(SlotData[] bag,bool[] flags,SlotData s,out bool pushes){
   pushes=false;int width=s.GetFinalSlotCost();if(width<=0||width>bag.Length)return -1;
   for(int i=0;i<=bag.Length-width;i++)if(bag[i]==null&&SlotDataArrayExtend.Bag_CanSetSpell(bag,flags,s,i))return i;
   for(int i=0;i<bag.Length;i++)if(bag[i]==null&&SlotDataArrayExtend.Bag_CanSetSlotWithPush(bag,flags,s,i)){pushes=true;return i;}
   return -1;
  }
  internal static SlotData[] Plan(SlotData[] owned,SlotData purchased,int index,bool pushes){
   if(!pushes){
    var res=(SlotData[])owned.Clone();SlotDataArrayExtend.Bag_SetSlot(res,new bool[res.Length],purchased,index);
    return StagedInsertion.Verify(owned,res,index,purchased,purchased.GetFinalSlotCost(),s=>s.isSealSlot,s=>s.sealSlotOwner)?res:null;
   }
   var before=SlotDataArrayExtend.Bag_DeepCopy(owned);var plan=(SlotData[])before.Clone();
   SlotDataArrayExtend.Bag_SetSlotWithPush(plan,new bool[plan.Length],purchased,index);
   return ShadowSlots.Rebind(owned,before,plan,purchased,s=>s.isSealSlot,s=>s.sealSlotOwner,s=>s.GetFinalSlotCost(),s=>new SlotData{sealSlotOwner=s});
  }
 }
}
