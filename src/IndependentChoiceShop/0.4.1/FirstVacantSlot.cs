using System;
namespace Magicraft.ChoiceShop.Direct {
 public static class FirstVacantSlot {
  // Mirrors the original Windows PotionPickup first-empty rule, never its drop-and-replace fallback.
  public static int Find(int[] slots){
   if(slots==null)return -1;for(int i=0;i<slots.Length;i++)if(slots[i]==0)return i;return -1;
  }
  public static bool Verify(int[] before,int[] after,int item,int index){
   if(before==null||after==null||index<0||index>=before.Length||before.Length!=after.Length||item<=0||Find(before)!=index)return false;
   for(int i=0;i<before.Length;i++)if(after[i]!=(i==index?item:before[i]))return false;
   return true;
  }
 }
}
