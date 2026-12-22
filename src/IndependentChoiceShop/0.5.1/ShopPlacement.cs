using Unity.Collections;
using Unity.Entities;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;
namespace Jasper.Magicraft.FreeShop {
 internal static class ShopPlacement {
  static readonly Vector3[] OrbOffsets={
   new Vector3(1.83f,.20f,0),new Vector3(-1.83f,.20f,0),new Vector3(1.65f,.94f,0),new Vector3(-1.65f,.94f,0),
   new Vector3(1.65f,-.84f,0),new Vector3(-1.65f,-.84f,0),new Vector3(0,1.87f,0),new Vector3(0,-1.87f,0),
   new Vector3(2.45f,.26f,0),new Vector3(-2.45f,.26f,0)
  };
  static readonly Vector3[] DropOffsets={
   new Vector3(.71f,-.61f,0),new Vector3(-.71f,-.61f,0),new Vector3(.86f,.3f,0),new Vector3(-.86f,.30f,0),
   new Vector3(0,.93f,0),new Vector3(0,-.93f,0),new Vector3(1.22f,.14f,0),new Vector3(-1.22f,.14f,0)
  };
  static float FlatSq(Vector3 a,Vector3 b){float x=a.x-b.x,y=a.y-b.y;return x*x+y*y;}
  static bool Ground(Vector3 p){return Tool2D.PointOnNavMeshNearPlane(p,GameConst.navAreaMaskGround);}
  static bool Physics(World w,out PhysicsWorldSingleton physics){
   using(var q=w.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<PhysicsWorldSingleton>()))
    if(q.CalculateEntityCount()==1){physics=q.GetSingleton<PhysicsWorldSingleton>();return true;}
   physics=default;return false;
  }
  static bool OpenSpace(PhysicsWorldSingleton physics,Vector3 p,float radius,uint blockerBits){
   var filter=new CollisionFilter{BelongsTo=GameConst.Layer_Player,CollidesWith=blockerBits,GroupIndex=0};
   var hits=new NativeList<DistanceHit>(Allocator.Temp);try{
    return !physics.OverlapSphere(p,radius,ref hits,filter,QueryInteraction.IgnoreTriggers);
   }finally{hits.Dispose();}
  }
  static bool DoorClear(EntityManager em,RoomController r,Vector3 p,float clearance){
   var lists=new[]{r.accessEttList,r.doorEttList};
   foreach(var list in lists)if(list!=null)foreach(var e in list)if(em.Exists(e)){
    if(em.HasComponent<LocalToWorld>(e)){if(FlatSq(p,em.GetComponentData<LocalToWorld>(e).Position)<clearance*clearance)return false;}
    else if(em.HasComponent<LocalTransform>(e)&&FlatSq(p,em.GetComponentData<LocalTransform>(e).Position)<clearance*clearance)return false;
   }return true;
  }
  static bool Within(RoomController room,Vector3 p,float margin){
   var center=room.CenterPoint;var size=room.RoomScale;
   return size.x>2*margin&&size.y>2*margin&&Mathf.Abs(p.x-center.x)<=size.x*.5f-margin&&Mathf.Abs(p.y-center.y)<=size.y*.5f-margin;
  }
  internal static bool FindOrb(World w,RoomController room,Vector3 anchor,out Vector3 point){
   point=default;PhysicsWorldSingleton physics;if(!Physics(w,out physics))return false;
   var em=w.EntityManager;
   var dx=Vector3.right*.70f;var dy=Vector3.up*.70f;
   using(var q=em.CreateEntityQuery(ComponentType.ReadOnly<InteractiveObj_Dots>(),ComponentType.ReadOnly<LocalToWorld>()))
   using(var items=q.ToEntityArray(Allocator.Temp)){
    foreach(var off in OrbOffsets){
     var p=anchor+off; bool occupied=false;
     if(!Within(room,p,.82f)||!DoorClear(em,room,p,1.76f)||!Ground(p)||!Ground(p+dx)||!Ground(p-dx)||!Ground(p+dy)||!Ground(p-dy))continue;
     for(int i=0;i<items.Length;i++)if(FlatSq(p,em.GetComponentData<LocalToWorld>(items[i]).Position)<1.04f*1.04f){occupied=true;break;}
     if(occupied||!OpenSpace(physics,p,.72f,GameConst.Layer_Wall|GameConst.Layer_Cliff|GameConst.Layer_Destructible|GameConst.Layer_InteractiveObj))continue;
     point=p;return true;
    }
   }
   return false;
  }
  internal static bool FindDrop(World w,RoomController room,Vector3 player,out Vector3 point){
   point=default;PhysicsWorldSingleton physics;if(!room||!Physics(w,out physics))return false;
   foreach(var off in DropOffsets){
    var p=player+off;
    if(Within(room,p,.25f)&&DoorClear(w.EntityManager,room,p,.58f)&&Ground(p)&&
       OpenSpace(physics,p,.24f,GameConst.Layer_Wall|GameConst.Layer_Cliff|GameConst.Layer_Destructible|GameConst.Layer_InteractiveObj|GameConst.Layer_Item)){
     point=p;return true;
    }
   }
   return false;
  }
 }
}