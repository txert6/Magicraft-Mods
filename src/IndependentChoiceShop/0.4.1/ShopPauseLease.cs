using System;
namespace Magicraft.ChoiceShop.UnityUI {
 public sealed class ShopPauseLease : IDisposable {
  Action release;
  ShopPauseLease(Action callback){release=callback;}
  public static ShopPauseLease Acquire(Action request,Func<bool> active,Action release){
   if(request==null||active==null||release==null)throw new ArgumentNullException();
   var owned=new ShopPauseLease(release);
   try{
    request();
    if(active())return owned;
    owned.Dispose();return null;
   }catch{owned.Dispose();throw;}
  }
  public void Dispose(){var callback=release;release=null;if(callback!=null)callback();}
 }
 public static class ModalCleanup {
  public static void Run(Action cancel,Action hide,Action restore,Action release,Action<Exception> log){
   try{Attempt(cancel,log);Attempt(hide,log);Attempt(restore,log);}
   finally{Attempt(release,log);}
  }
  static void Attempt(Action a,Action<Exception> log){
   if(a==null)return;
   try{a();}
   catch(Exception e){if(log!=null)try{log(e);}catch{ /* Cannot hold pause on a logging failure. */ }}
  }
 }
}