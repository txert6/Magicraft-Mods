using System;
namespace Magicraft.ChoiceShop.Direct {
 // Compare full before/after layouts before replacing the game's authoritative bag.
 // The adapter supplies the native placeholder-owner reader; tests supply a data-only slot.
 public static class StagedInsertion {
  public static bool Verify<T>(T[] before,T[] after,int index,T inserted,int width,Func<T,bool> isMarker,Func<T,T> owner) where T:class {
   if(before==null||after==null||inserted==null||isMarker==null||owner==null||before.Length!=after.Length||
       width<=0||index<0||width>before.Length-index||isMarker(inserted))return false;
   for(int i=0;i<before.Length;i++){
    if(i==index){if(before[i]!=null||!ReferenceEquals(after[i],inserted))return false;}
    else if(i>index&&i<index+width){if(before[i]!=null||after[i]==null||!isMarker(after[i])||!ReferenceEquals(owner(after[i]),inserted))return false;}
    else if(!ReferenceEquals(before[i],after[i]))return false;
   }
   return true;
  }
 }
}
