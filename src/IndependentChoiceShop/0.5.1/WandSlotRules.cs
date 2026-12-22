using System;
namespace Magicraft.ChoiceShop.Direct {
 public enum PublishResult { Unchanged, Committed, Uncertain }
 public static class WandSlotRules {
  public static int FirstVacant<T>(T[] configs,bool[] valid) where T:class {
   if(configs==null||valid==null||configs.Length!=valid.Length)return -1;
   // The native next-wand search returns the first blank entry. Do not skip a broken
   // blank placeholder and silently equip a different slot or fall back to the active wand.
   for(int i=0;i<configs.Length;i++)if(configs[i]==null)return valid[i]?i:-1;
   return -1;
  }
  public static bool ExactlyOne<T>(T[] before,T[] after,T item,int slot) where T:class {
   if(before==null||after==null||item==null||before.Length!=after.Length||slot<0||slot>=before.Length||before[slot]!=null)return false;
   for(int i=0;i<before.Length;i++)if(!ReferenceEquals(after[i],i==slot?item:before[i])||ReferenceEquals(before[i],item))return false;
   return true;
  }
  // The callbacks are run synchronously on the caller's Unity main thread. The undo
  // callback must only restore the two values this transaction owns; never refund via native +coin.
  public static PublishResult Bind(Func<bool> ready,Action publish,Func<bool> owns,Action initialize,
      Func<bool> hydrated,Action undo,Func<bool> restored,Action clearView) {
   if(!ready())return PublishResult.Unchanged;
   try{
    publish(); if(!owns())return PublishResult.Uncertain;
    initialize(); if(owns()&&hydrated())return PublishResult.Committed;
   }catch{ /* Verify authoritative state before attempting restoration. */ }
   try{
    if(!owns())return PublishResult.Uncertain;
    undo();if(!restored())return PublishResult.Uncertain;
    clearView();return restored()?PublishResult.Unchanged:PublishResult.Uncertain;
   }catch{return PublishResult.Uncertain;}
  }
 }
}
