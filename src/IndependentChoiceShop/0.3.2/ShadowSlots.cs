using System;
using System.Collections.Generic;

namespace Magicraft.ChoiceShop.Direct {
 public static class ShadowSlots {
  sealed class RefEq<T>:IEqualityComparer<T> where T:class{
   public bool Equals(T x,T y){return ReferenceEquals(x,y);}
   public int GetHashCode(T x){return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(x);}
  }
  static bool Legal<T>(T[] a,Func<T,bool> seal,Func<T,T> owner,Func<T,int> width) where T:class {
   for(int i=0;i<a.Length;){
    var x=a[i];if(x==null){i++;continue;}if(seal(x))return false;
    int w=width(x);if(w<1||w>a.Length-i)return false;
    for(int j=i+1;j<i+w;j++)if(a[j]==null||!seal(a[j])||!ReferenceEquals(owner(a[j]),x))return false;
    i+=w;
   }
   return true;
  }
  // Preserves old anchor references and intrinsic state, using an offline array only to
  // model positions. Original sealed markers are never written or reused with a new owner.
  public static T[] Rebind<T>(T[] owned,T[] copied,T[] planned,T newItem,Func<T,bool> seal,Func<T,T> owner,Func<T,int> width,Func<T,T> newSeal) where T:class {
   if(owned==null||copied==null||planned==null||newItem==null||owned.Length!=copied.Length||owned.Length!=planned.Length||
      !Legal(owned,seal,owner,width)||!Legal(copied,seal,owner,width)||!Legal(planned,seal,owner,width)||seal(newItem))return null;
   var map=new Dictionary<T,T>(new RefEq<T>());
   var oldOrder=new List<T>();
   for(int i=0;i<owned.Length;i++){
    if(owned[i]==null||seal(owned[i]))continue;
    if(copied[i]==null||seal(copied[i])||ReferenceEquals(owned[i],copied[i])||map.ContainsKey(copied[i]))return null;
    map.Add(copied[i],owned[i]);oldOrder.Add(owned[i]);
   }
   int at=0,added=0;
   var res=new T[planned.Length];
   for(int i=0;i<res.Length;i++){
    T x=planned[i],item;if(x==null)continue;
    if(seal(x)){
     var host=owner(x);if(!ReferenceEquals(host,newItem)&&!map.TryGetValue(host,out host))return null;
     res[i]=newSeal(host);if(res[i]==null||!seal(res[i])||!ReferenceEquals(owner(res[i]),host))return null;
    }else if(ReferenceEquals(x,newItem)){if(++added!=1)return null;res[i]=newItem;}
    else if(!map.TryGetValue(x,out item)||at>=oldOrder.Count||!ReferenceEquals(item,oldOrder[at++]))return null;
    else res[i]=item;
   }
   return added==1&&at==oldOrder.Count&&Legal(res,seal,owner,width)?res:null;
  }
 }
}
