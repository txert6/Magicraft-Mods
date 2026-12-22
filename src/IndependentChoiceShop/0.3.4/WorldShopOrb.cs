using System;
using System.Reflection;
using HarmonyLib;
using Magicraft.ChoiceShop.Direct;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Jasper.Magicraft.FreeShop {
 internal sealed class WorldShopOrb : InteractiveObj {
  const string HookId="jasper.magicraft.independentshop.worldorb";
  const float MaxReach=2.25f;
  // This ID is never passed to original UI rendering. Only the exact instance is intercepted,
  // and its body carries no SpecialObj18 or Endless store behaviors.
  const InteractiveObjType OrbType=(InteractiveObjType)0x4d43534f;
  static Harmony patch;
  static WorldShopOrb current;
  ChoiceShop owner;World world;Entity entity;OrbPolicy interaction;string scope;
  GameObject visual; SpriteRenderer sprite;Texture2D pixels;Sprite art;Text prompt;Button hit;
  Vector3 basePosition;bool released,nativeSkin;float lastFocus;
  public static bool Link(){
   if(patch!=null)return true;
   var ui=typeof(UIInteractiveObjMgr);var target=ui.GetMethod("InteractiveObjCheck",new[]{typeof(Entity)});var use=ui.GetMethod("Interact",Type.EmptyTypes);
   if(target==null||use==null)return false;
   var h=new Harmony(HookId);
   try{
    const BindingFlags b=BindingFlags.Static|BindingFlags.NonPublic;
    h.Patch(target,prefix:new HarmonyMethod(typeof(WorldShopOrb).GetMethod("NativeTarget",b)));
    h.Patch(use,prefix:new HarmonyMethod(typeof(WorldShopOrb).GetMethod("NativeUse",b)));
    patch=h;return true;
   }catch{h.UnpatchSelf();throw;}
  }
  public static void Unlink(){if(patch!=null){var h=patch;patch=null;h.UnpatchSelf();}}
  // Let original UI clear its previous candidate through its own NONE path rather than
  // displaying a label for our distinct extra type. Every other entity is left unchanged.
  static void NativeTarget(ref Entity __0){
   var self=current;if(!self||self.released)return;
   bool own=self.entity!=Entity.Null&&__0==self.entity&&World.DefaultGameObjectInjectionWorld==self.world&&self.world.IsCreated;
   if(own)__0=Entity.Null;
   try{self.interaction.Select(self.scope,own&&self.InReach(),Time.frameCount);}
   catch{self.interaction.Select(self.scope,false,Time.frameCount);}
  }
  static bool NativeUse(){
   var self=current;if(!self||self.released)return true;try{return !self.Queue();}catch{return true;}
  }
  bool Queue(){
   return interaction!=null&&interaction.Request(scope,InReach(),Time.frameCount);
  }
  bool InReach(){
   if(released||!owner||!owner.isActiveAndEnabled||scope!=owner.Scope||!owner.ReadyForWorldEntry||!UIInteractiveObjMgr.Inst||
     world==null||!world.IsCreated||World.DefaultGameObjectInjectionWorld!=world)return false;
   var player=PlayerMgr.Inst;if(!player||!player.PlayerCtrller||!player.PlayerCtrller.CanInteractive)return false;
   Vector3 a=player.PlayerPointIgnoreZ,b=basePosition;float x=a.x-b.x,y=a.y-b.y;
   return x*x+y*y<=MaxReach*MaxReach;
  }
  public static WorldShopOrb Create(ChoiceShop owner,World w,Entity normalSource,InteractiveObj other,Vector3 anchor,string scope){
   if(!Link()||w==null||!w.IsCreated||QuickCreateSystem.Inst==null||string.IsNullOrEmpty(scope)||current)return null;
   Vector3 point;if(!FindPoint(w,anchor,out point))return null;
   var go=new GameObject("Independent Choice Shop / World Orb");
   go.SetActive(false);
   try{
    go.transform.SetParent(owner.transform,false);go.transform.position=point;
    var handle=go.AddComponent<WorldShopOrb>();
    handle.owner=owner;handle.world=w;handle.scope=scope;handle.interaction=new OrbPolicy(scope);handle.basePosition=point;
    handle.interactOffset=new Vector3(0,.9f,0);
    var capsule=go.AddComponent<CapsuleCollider>();capsule.isTrigger=true;capsule.radius=.62f;capsule.height=1.30f;
    handle.BuildArt(other);
    // Only a native proximity handle: no Item, stock, price, room refresh, or ground pickup component is added.
    handle.entity=handle.RegisterDotsInteractiveObj(capsule,OrbType);
    if(handle.entity==Entity.Null)throw new InvalidOperationException("Native proximity orb could not be registered");
    if(!w.EntityManager.HasComponent<InteractiveObj_Dots>(handle.entity)||!w.EntityManager.HasComponent<InteractiveObjRef>(handle.entity))
     throw new InvalidOperationException("Missing native proximity components");
    capsule.enabled=false; // Native DOTS has its own trigger; no second GameObject collider or physics obstruction.
    current=handle;go.SetActive(true);return handle;
   }catch{var handle=go.GetComponent<WorldShopOrb>();if(handle)handle.Release();Destroy(go);throw;}
  }
  static bool FindPoint(World w,Vector3 anchor,out Vector3 result){
   var radius=.95f;var r2=radius*radius;
   var offsets=new[]{new Vector3(1.82f,.18f,0),new Vector3(-1.82f,.18f,0),new Vector3(1.60f,.95f,0),new Vector3(-1.60f,.95f,0),new Vector3(1.58f,-.72f,0),new Vector3(-1.58f,-.72f,0)};
   var em=w.EntityManager;
   using(var query=em.CreateEntityQuery(ComponentType.ReadOnly<InteractiveObj_Dots>(),ComponentType.ReadOnly<LocalToWorld>()))
   using(var nearby=query.ToEntityArray(Allocator.Temp)){
    foreach(var offset in offsets){
     var p=anchor+offset;bool clear=true;
     for(int i=0;i<nearby.Length;i++){
      Vector3 q=em.GetComponentData<LocalToWorld>(nearby[i]).Position;float x=p.x-q.x,y=p.y-q.y;if(x*x+y*y<r2){clear=false;break;}
     }
     if(clear){result=p;return true;}
    }
   }
   result=default;return false;
  }
  void BuildArt(InteractiveObj reference){
   visual=new GameObject("Merchant crystal");visual.transform.SetParent(transform,false);visual.transform.localPosition=new Vector3(0,.24f,-.025f);
   sprite=visual.AddComponent<SpriteRenderer>();sprite.sprite=CreateMedallion();sprite.sortingOrder=16;
   var endless=reference as SpecialObj303EndlessStoreRefresher;
   if(endless&&endless.Model){
    foreach(var model in endless.Model.GetComponentsInChildren<SpriteRenderer>(false)){
     if(!model||!model.sprite||model==endless.outline)continue;
     sprite.sortingLayerID=model.sortingLayerID;sprite.sortingOrder=model.sortingOrder+1;
     if(model.sprite.bounds.size.y>.2f&&model.sprite.bounds.size.y<3f){nativeSkin=true;sprite.sprite=model.sprite;}
     break;
    }
   }
   sprite.color=nativeSkin?new Color(.64f,1f,.95f):Color.white;
   var worldUi=new GameObject("Orb world interaction",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));worldUi.transform.SetParent(transform,false);
   var canvas=worldUi.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.overrideSorting=true;canvas.sortingOrder=sprite.sortingOrder+1;canvas.sortingLayerID=sprite.sortingLayerID;canvas.worldCamera=Camera.main;
   var rt=(RectTransform)worldUi.transform;rt.localPosition=new Vector3(0,.24f,-.08f);rt.sizeDelta=new Vector2(128,128);rt.localScale=Vector3.one*.0095f;
   var icon=Child(rt,"Pointer target (crystal only)",Vector2.zero,Vector2.one);
   var image=icon.gameObject.AddComponent<Image>();image.sprite=art;image.color=new Color(1,1,1,0);image.alphaHitTestMinimumThreshold=.5f;image.raycastTarget=false;
   hit=icon.gameObject.AddComponent<Button>();hit.targetGraphic=image;hit.transition=Selectable.Transition.None;hit.navigation=new Navigation{mode=Navigation.Mode.None};
   hit.onClick.AddListener(()=>{if(hit&&hit.interactable)Queue();});hit.interactable=false;
   var words=Child(rt,"Proximity cue",new Vector2(-.42f,1f),new Vector2(1.42f,1.27f));
   prompt=words.gameObject.AddComponent<Text>();prompt.font=owner.OrbFont;prompt.fontSize=17;prompt.alignment=TextAnchor.MiddleCenter;
   prompt.text="交互 · 魔导货栈";prompt.color=new Color(1f,.92f,.70f);prompt.raycastTarget=false;
   var outline=words.gameObject.AddComponent<UnityEngine.UI.Outline>();outline.effectColor=new Color(.065f,.045f,.10f,.98f);outline.effectDistance=new Vector2(1.3f,-1.3f);
   prompt.enabled=false;
  }
  static RectTransform Child(RectTransform owner,string name,Vector2 lower,Vector2 upper){
   var o=new GameObject(name,typeof(RectTransform));var r=(RectTransform)o.transform;r.SetParent(owner,false);r.anchorMin=lower;r.anchorMax=upper;r.offsetMin=r.offsetMax=Vector2.zero;return r;
  }
  Sprite CreateMedallion(){
   const int width=72,height=72;
   pixels=new Texture2D(width,height,TextureFormat.RGBA32,false);pixels.filterMode=FilterMode.Point;pixels.wrapMode=TextureWrapMode.Clamp;
   var a=new Color32[width*height];
   for(int y=0;y<height;y++)for(int x=0;x<width;x++){
    float dx=x-35.5f,dy=y-36.5f,rr=dx*dx+dy*dy;
    Color32 c=new Color32(0,0,0,0);
    float plate=dx*dx/770f+(y-10)*(y-10)/36f;
    if(plate<1)c=plate>.67f?new Color32(94,63,49,255):new Color32(141,102,60,255);
    if(Math.Abs(dx)<27&&Math.Abs(y-14)<=2)c=new Color32(226,174,96,255);
    if(rr<965)c=new Color32(81,228,212,(byte)(rr>870?28:72));
    if(rr<760)c=rr>645?new Color32(49,78,82,255):rr>555?new Color32(115,194,165,255):new Color32(24,73,89,255);
    if(rr<529){
     int shade=Mathf.Clamp((int)(110+(dy-dx)*2),34,176);
     c=new Color32((byte)(shade/3),(byte)(shade+36),(byte)(shade+49),255);
     float iris=Math.Abs(dx)*.78f+Math.Abs(dy)*.58f;if(iris<16)c=new Color32((byte)(85+shade*.55f),(byte)(133+shade*.60f),(byte)(152+shade*.55f),255);
     if(Math.Abs(dx+.31f*dy)<2.2f&&Math.Abs(dy)<17)c=new Color32(199,249,212,255);
     if(dx<-6&&dx>-16&&dy>8&&dy<15)c=new Color32(232,253,232,255);
    }
    if((Math.Abs(dx-23)+Math.Abs(dy+8)<5f)||(Math.Abs(dx+23)+Math.Abs(dy+8)<5f))c=new Color32(253,200,110,255);
    a[y*width+x]=c;
   }
   pixels.SetPixels32(a);pixels.Apply(false,false);art=Sprite.Create(pixels,new Rect(0,0,width,height),new Vector2(.5f,.5f),56f);return art;
  }
  void Update(){
   if(released||!owner||scope!=owner.Scope)return;
   bool near=InReach();bool engage=near&&interaction.Focused;
   hit.interactable=engage;hit.targetGraphic.raycastTarget=engage;prompt.enabled=engage&&prompt.font;if(prompt.enabled)prompt.text=string.IsNullOrEmpty(owner.OrbHint)?"交互 · 魔导货栈":owner.OrbHint;
   lastFocus=Mathf.MoveTowards(lastFocus,engage?1f:0f,Time.unscaledDeltaTime*6f);
   if(visual){
    visual.transform.localPosition=new Vector3(0,.24f+Mathf.Sin(Time.unscaledTime*2.3f)*.065f,-.025f);
    sprite.color=Color.Lerp(nativeSkin?new Color(.64f,1f,.95f):new Color(.92f,.97f,1f),Color.white,lastFocus);
   }
   if(interaction.Consume(scope,near,Time.frameCount))owner.OpenFromWorldOrb(this);
  }
  public void Release(){
   if(released)return;released=true;
   if(ReferenceEquals(current,this))current=null;
   if(interaction!=null)interaction.Clear();if(hit)hit.interactable=false;
   var e=entity;entity=Entity.Null;
   try{if(world!=null&&world.IsCreated&&e!=Entity.Null){
    var em=world.EntityManager;
    if(em.Exists(e)&&em.HasComponent<InteractiveObjRef>(e)&&ReferenceEquals(em.GetComponentData<InteractiveObjRef>(e).obj.Value,this))em.DestroyEntity(e);
   }}finally{if(art)Destroy(art);if(pixels)Destroy(pixels);}
  }
  void OnDestroy(){Release();}
 }
}
