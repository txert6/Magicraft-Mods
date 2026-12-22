using System;
using Magicraft.ChoiceShop.Direct;
using Magicraft.ChoiceShop.UnityUI;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
namespace Jasper.Magicraft.FreeShop {
 // Uses the native Item prefab, not the native purchase, drag, existing-item drop or shelf routines.
 // Holding the new exact entity before commitment lets us verify or clean up this transaction alone.
 internal static class NativeOverflow {
  internal static bool Ready(ChoiceShop shop){World w;Entity e;Vector3 p;Vector2Int c;return TryPlan(shop,out w,out e,out p,out c);}
  static bool TryPlan(ChoiceShop shop,out World w,out Entity prefab,out Vector3 point,out Vector2Int roomId){
   w=World.DefaultGameObjectInjectionWorld;prefab=Entity.Null;point=default;roomId=default;
   if(w==null||!w.IsCreated||!shop.ShopIsLive||!shop.InventoryInputClear)return false;
   var l=LevelMgr.Inst;var p=PlayerMgr.Inst;if(!l||!p||!l.CurrentRoomCtrller)return false;
   roomId=l.CurrentRoomMapPos;
   var em=w.EntityManager;
   using(var maps=em.CreateEntityQuery(ComponentType.ReadOnly<AllMixedEtt>())){
    if(maps.CalculateEntityCount()!=1)return false;
    var source=maps.GetSingleton<AllMixedEtt>();FixedString128Bytes key="Item";
    if(!source.map.IsCreated||!source.map.TryGetValue(key,out prefab)||!em.Exists(prefab)||!em.HasComponent<Item>(prefab)||
       !em.HasComponent<LocalTransform>(prefab)||!em.HasComponent<InteractiveObj_Dots>(prefab))return false;
   }
   return ShopPlacement.FindDrop(w,l.CurrentRoomCtrller,p.PlayerPointIgnoreZ,out point);
  }
  internal static DropWrite Commit(ChoiceShop shop,Goods x,Func<bool> before,Action debit) {
   World w;Entity prefab;Vector3 point;Vector2Int room;
   if(x==null||!TryPlan(shop,out w,out prefab,out point,out room)||!before())return DropWrite.Unchanged;
   var em=w.EntityManager;var created=Entity.Null;bool attemptedMake=false;
   try {
    ItemType kind=x.Kind==GoodsKind.Spell?ItemType.Spell:x.Kind==GoodsKind.Potion?ItemType.Potion:ItemType.Wand;
    WandConfig wand=null;
    if(x.Kind==GoodsKind.Wand){
     WandConfig original;
     if(!WandConfig.dic.TryGetValue(x.Id,out original)||original==null||!em.HasComponent<WandConfigComponent>(prefab))return DropWrite.Unchanged;
     wand=original.Copy();wand.ApplyCurrentModeSpellReplacements();
     if(ReferenceEquals(wand,original)||wand.id!=x.Id)return DropWrite.Unchanged;
    }
    // Remain synchronous on the game thread, with a disabled newly-instantiated object until validation.
    attemptedMake=true;created=em.Instantiate(prefab);
    if(created==Entity.Null||!em.Exists(created)||created==prefab)return DropWrite.Uncertain;
    em.SetEnabled(created,false);
    var state=em.GetComponentData<Item>(created);
    if(state.isInitialized)throw new InvalidOperationException("Ground item prefab already initialized");
    state.info=new ItemInfo(kind,x.Id,1);state.belongRoomMapPos=room;state.isCoin=false;state.isStore=false;
    state.isEndlessNormalStoreItem=false;state.isEndlessPickMoreFreeItem=false;state.onPick=false;
    state.onRefresh=false;state.onUpdatePrice=false;state.priceFactor=1f;
    var pose=em.GetComponentData<LocalTransform>(created);pose.Position=point;
    em.SetComponentData(created,pose);em.SetComponentData(created,state);
    if(wand!=null){
     var payload=em.GetComponentObject<WandConfigComponent>(created);
     var sourcePayload=em.GetComponentObject<WandConfigComponent>(prefab);
     if(payload==null||ReferenceEquals(payload,sourcePayload))throw new InvalidOperationException("Native wand payload is unexpectedly shared");
     payload.cfg=wand;
     if(!ReferenceEquals(em.GetComponentObject<WandConfigComponent>(created).cfg,wand))throw new InvalidOperationException("Wand drop could not be read back");
    }
    var check=em.GetComponentData<Item>(created);var actual=em.GetComponentData<LocalTransform>(created);
    if(check.isStore||check.isCoin||check.onPick||check.info.id!=x.Id||check.info.type!=kind||check.belongRoomMapPos!=room||
       math.distancesq(actual.Position,point)>.00001f||!before())return Remove(em,created);
    em.SetEnabled(created,true);
    // Fresh entity is fully configured; no calls between reading the current safety condition and debiting the authoritative wallet.
    if(!em.Exists(created)||!em.IsEnabled(created)||!before())return Remove(em,created);
    debit();return DropWrite.Dropped;
   }catch(Exception e){
    shop.Record("Overflow checkout failed before receipt",e);
    if(created!=Entity.Null&&created!=prefab)return Remove(em,created);
    // Instantiation may have partly executed; do not assume no drop and do not repeat or charge.
    return attemptedMake?DropWrite.Uncertain:DropWrite.Unchanged;
   }
  }
  static DropWrite Remove(EntityManager em,Entity e){
   try{if(em.Exists(e)){em.SetEnabled(e,false);em.DestroyEntity(e);}return em.Exists(e)?DropWrite.Uncertain:DropWrite.Unchanged;}
   catch{return DropWrite.Uncertain;}
  }
 }
}