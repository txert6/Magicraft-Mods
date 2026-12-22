using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using BepInEx;
using BepInEx.Configuration;
using Magicraft.ChoiceShop.Direct;
using Magicraft.ChoiceShop.UnityUI;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Unity.Transforms;

namespace Jasper.Magicraft.FreeShop {
 [BepInPlugin("jasper.magicraft.independentshop","Independent Choice Shop","0.4.1")]
 public sealed partial class ChoiceShop:BaseUnityPlugin,IShopViewBindings {
  ConfigEntry<bool> enabledShop;ConfigEntry<float> distance;
  NativeCheckout native;CheckoutGuard gate;ShopWindow window;NativeTheme theme;Font normalFont;Sprite coin,coinFallback;Texture2D coinPixels;
    GameObject modal; WorldShopOrb shopOrb;World world,orbWorld;RoomController room;BattleData run;Vector2Int coords;
  sealed class OrbSite {
   public Entity Normal; public SpecialObj303EndlessStoreRefresher Endless; public Vector3 Anchor;
   public int Stage,Free;public bool Available;
   public bool Same(OrbSite x){return x!=null&&Normal==x.Normal&&ReferenceEquals(Endless,x.Endless);}
  }
  sealed class OrbPlacement {public OrbSite Site;public WorldShopOrb Body;public float Retry;}
  readonly Dictionary<RoomController,OrbPlacement> placements=new Dictionary<RoomController,OrbPlacement>();
  Entity orb;SpecialObj303EndlessStoreRefresher endlessOrb;bool endless,near,signature;
  int stage,free,revisions;string scope;float scan;string error;
  Dictionary<GoodsKind,List<Goods>> goods=new Dictionary<GoodsKind,List<Goods>>();
  Dictionary<string,Sprite> icons=new Dictionary<string,Sprite>();
  float lastWarning,placementNote;
  internal bool TransactionalSignature {get{return signature;}}
  public CheckoutGuard SharedGuard {get{return gate;}}
  public NativeTheme Theme {get{return theme;}}
  public string Scope {get{return scope;}}
  public bool CanShow {get{return ShopIsLive&&UiClear();}}
  internal bool InventoryInputClear {get{var hud=UIPlayerDataMgr.Inst;return hud&&!hud.IsDraging;}}
  internal bool ReadyForWorldEntry {get{return !modal&&CanShow&&TimeScaleMgr.Inst&&!TimeScaleMgr.Inst.GamePaused;}}
  internal Font OrbFont {get{
   var ui=UIMgr.Inst;var hud=UIPlayerDataMgr.Inst;var original=ui?ui.uiInfoSpellHover:null;
   return original&&original.text_Des?original.text_Des.font:hud&&hud.text_CoinCount?hud.text_CoinCount.font:null;
  }}
  internal string OrbHint {get{return error;}}
  internal bool ShopIsLive {get{
   var level=LevelMgr.Inst;var player=PlayerMgr.Inst;
   if(!enabledShop.Value||!near||!shopOrb||world==null||!world.IsCreated||World.DefaultGameObjectInjectionWorld!=world||level==null||player==null||run==null||
       !ReferenceEquals(player.BaData,run)||!ReferenceEquals(level.CurrentRoomCtrller,room)||coords!=level.CurrentRoomMapPos||GameMgr.InEndlessMode!=endless||
       Dist((Vector3)player.PlayerPointIgnoreZ,shopOrb.Position)>Mathf.Pow(Mathf.Clamp(distance.Value,1f,8f)+.2f,2f))return false;
   if(endless)return endlessOrb&&endlessOrb.isActiveAndEnabled&&endlessOrb.Model&&endlessOrb.Model.activeInHierarchy&&
       SpecialObj301EndlessStoreCtrller.Inst!=null&&endlessOrb.costStage==stage&&endlessOrb.freeCost==free;
   var em=world.EntityManager;return orb!=Entity.Null&&em.Exists(orb)&&em.HasComponent<SpecialObj18>(orb)&&
       em.GetComponentData<SpecialObj18>(orb).isInitialized&&em.GetComponentData<SpecialObj18>(orb).useTimer==stage;
  }}
  void Awake(){
   enabledShop=Config.Bind("Shop","Enabled",true,"Show the shop beside the refresh sphere only.");
   distance=Config.Bind("Shop","InteractDistance",5f,"Maximum range from the shop crystal while the panel is open.");
   native=new NativeCheckout(this);gate=new CheckoutGuard(native);
   try{
    string a=typeof(Item).Assembly.Location;using(var hash=SHA256.Create())using(var f=File.OpenRead(a)){
     signature=BitConverter.ToString(hash.ComputeHash(f)).Replace("-","")=="238DA63A6CFEF221A42718CBDDC3DBA2EA42033051BE1A5EE6530290A4E7422D";
    }
   }catch(Exception e){Record("Managed build signature could not be established",e);}
   if(!signature)Logger.LogWarning("Game managed hash differs; direct purchase disabled.");
   else Logger.LogInfo("Independent Choice Shop: managed game build matches verified 1.2.74.");
  }
  static bool UiClear(){
   var hud=UIPlayerDataMgr.Inst;var ui=UIMgr.Inst;
   return !GameMgr.IsMobile_Static&&hud&&ui&&EventSystem.current&&(!ui.UIMenu||!ui.UIMenu.IsOpen)&&
    (!ui.uiSetting||!ui.uiSetting.IsOpen)&&!ui.IsAnyBuildPanelOpen()&&!hud.IsBagOpen&&!hud.IsDraging;
  }
  static float Dist(Vector3 a,Vector3 b){float x=a.x-b.x,y=a.y-b.y;return x*x+y*y;}
  static RoomController RoomFor(LevelMgr level,Vector3 point){
   var loaded=level.RoomCtrllers;if(loaded==null)return null;
   RoomController best=null;float bestScore=float.MaxValue;
   foreach(var rr in loaded.Values){
    if(!rr)continue;
    var center=rr.CenterPoint;var size=rr.RoomScale;
    if(size.x<1f||size.y<1f)continue;
    float dx=Mathf.Abs(point.x-center.x),dy=Mathf.Abs(point.y-center.y);
    if(dx>size.x*.5f+.35f||dy>size.y*.5f+.35f)continue;
    float score=Dist(point,center);if(score<bestScore){bestScore=score;best=rr;}
   }
   return best;
  }
  static void AddSite(Dictionary<RoomController,OrbSite> found,RoomController parent,OrbSite next){
   if(!parent)return;OrbSite existing;
   if(!found.TryGetValue(parent,out existing)||Dist(next.Anchor,parent.CenterPoint)<Dist(existing.Anchor,parent.CenterPoint))found[parent]=next;
  }
  Dictionary<RoomController,OrbSite> Survey(World w,LevelMgr level,bool isEndless){
   var found=new Dictionary<RoomController,OrbSite>();
   if(isEndless){
    foreach(var r in FindObjectsByType<SpecialObj303EndlessStoreRefresher>(FindObjectsInactive.Include)){
     if(!r||!r.Model)continue;
     var nearby=r.GetComponentInParent<RoomController>(true);var at=r.transform.position;
     if(!nearby)nearby=RoomFor(level,at);
     AddSite(found,nearby,new OrbSite{Normal=Entity.Null,Endless=r,Anchor=at,Stage=r.costStage,Free=r.freeCost,
       Available=r.isActiveAndEnabled&&r.Model.activeInHierarchy&&SpecialObj301EndlessStoreCtrller.Inst!=null});
    }
   }else{
    var em=w.EntityManager;
    using(var query=em.CreateEntityQuery(ComponentType.ReadOnly<SpecialObj18>(),ComponentType.ReadOnly<LocalTransform>()))
    using(var targets=query.ToEntityArray(Allocator.Temp))
     foreach(var e in targets){
      var b=em.GetComponentData<SpecialObj18>(e);if(!b.isInitialized||em.HasComponent<Parent>(e)&&!em.HasComponent<LocalToWorld>(e))continue;
      var at=em.HasComponent<LocalToWorld>(e)?(Vector3)em.GetComponentData<LocalToWorld>(e).Position:(Vector3)em.GetComponentData<LocalTransform>(e).Position;
      var parent=RoomFor(level,at);
      AddSite(found,parent,new OrbSite{Normal=e,Anchor=at,Stage=b.useTimer,Available=true});
     }
   }
   return found;
  }
  void Forget(OrbPlacement p){
   if(p==null||!p.Body)return;
   var handle=p.Body;p.Body=null;
   if(ReferenceEquals(shopOrb,handle)){CloseWindow();shopOrb=null;near=false;}
   try{handle.Release();}catch(Exception e){Record("Removing own shop crystal",e);}finally{Destroy(handle.gameObject);}
  }
  void ClearPlacements(){
   CloseWindow();near=false;shopOrb=null;
   foreach(var p in placements.Values)Forget(p);placements.Clear();orbWorld=null;
  }
  void Maintain(World w,LevelMgr level,bool isEndless){
   if(!ReferenceEquals(w,orbWorld)){ClearPlacements();orbWorld=w;}
   var found=Survey(w,level,isEndless);var gone=new List<RoomController>();
   foreach(var p in placements)if(!p.Key||!found.ContainsKey(p.Key)){Forget(p.Value);gone.Add(p.Key);}
   foreach(var key in gone)placements.Remove(key);
   foreach(var kv in found){
    OrbPlacement entry;if(!placements.TryGetValue(kv.Key,out entry)){entry=new OrbPlacement();placements.Add(kv.Key,entry);}
    if(!kv.Value.Same(entry.Site)){Forget(entry);entry.Retry=0;}entry.Site=kv.Value;
    if(!entry.Body&&Time.unscaledTime>=entry.Retry){
     entry.Retry=Time.unscaledTime+.85f;
     Vector3 fixedPoint;
     if(!ShopPlacement.FindOrb(w,kv.Key,kv.Value.Anchor,out fixedPoint)){
      if(Time.unscaledTime>=placementNote&&ReferenceEquals(level.CurrentRoomCtrller,kv.Key)){placementNote=Time.unscaledTime+7f;Record("Shop crystal awaiting verified free ground in shop room "+kv.Key.MapPos,null);}continue;
     }
     // A player standing on the one verified point only postpones spawning; it never relocates the crystal.
     var player=PlayerMgr.Inst;if(player&&ReferenceEquals(level.CurrentRoomCtrller,kv.Key)&&Dist(fixedPoint,player.PlayerPointIgnoreZ)<.85f*.85f)continue;
     entry.Body=WorldShopOrb.Create(this,w,kv.Key,kv.Value.Endless,fixedPoint);
     if(entry.Body)Record("Solid shop crystal mounted at native refresh room "+kv.Key.MapPos+" fixed="+fixedPoint,null);
    }
   }
  }
  void Unbind(){
   CloseWindow();if(shopOrb)shopOrb.Bind(null);
   shopOrb=null;near=false;scope=null;
  }
  void Update(){
   try{
    if(modal&&(!window||window.IsClosed))CloseWindow();
    if(shopOrb&&!ShopIsLive&&modal)CloseWindow();
    if(Time.unscaledTime<scan)return;scan=Time.unscaledTime+.30f;
    var w=World.DefaultGameObjectInjectionWorld;var p=PlayerMgr.Inst;var l=LevelMgr.Inst;bool mode=GameMgr.InEndlessMode;
    if(!enabledShop.Value||!signature||w==null||!w.IsCreated||!l||l.RoomCtrllers==null){ClearPlacements();return;}
    // Survey every loaded native store room, independent of player radius, current room, or opening the UI.
    Maintain(w,l,mode);
    var r=l.CurrentRoomCtrller;OrbPlacement found;
    if(!p||p.BaData==null||!r||!placements.TryGetValue(r,out found)||!found.Body||!found.Site.Available){if(near||shopOrb)Unbind();return;}
    var site=found.Site;
    if(!near||w!=world||!ReferenceEquals(r,room)||l.CurrentRoomMapPos!=coords||!ReferenceEquals(p.BaData,run)||
       mode!=endless||site.Normal!=orb||!ReferenceEquals(site.Endless,endlessOrb)||stage!=site.Stage||free!=site.Free||!ReferenceEquals(shopOrb,found.Body)){
     Unbind();error=null;scope=(++revisions).ToString(System.Globalization.CultureInfo.InvariantCulture);
     world=w;room=r;coords=l.CurrentRoomMapPos;run=p.BaData;endless=mode;orb=site.Normal;endlessOrb=site.Endless;stage=site.Stage;free=site.Free;
     shopOrb=found.Body;near=true;shopOrb.Bind(scope);
    }
   }catch(Exception e){Unbind();if(Time.unscaledTime>lastWarning){Record("Store crystal validation suspended",e);lastWarning=Time.unscaledTime+5f;}}
  }
  void CloseWindow(){
   var old=window;var shell=modal;window=null;modal=null;
   ModalCleanup.Run(
      ()=>{if(old){try{old.Close();}finally{Destroy(old);}}},
      ()=>{if(shell){try{shell.SetActive(false);}finally{Destroy(shell);}}},
      null,null,e=>Record("Closing choice shop",e));
  }
  void OnDisable(){ClearPlacements();}
  void OnDestroy(){try{ClearPlacements();if(coinFallback)Destroy(coinFallback);if(coinPixels)Destroy(coinPixels);}finally{WorldShopOrb.Unlink();}}
  internal void OpenFromWorldOrb(WorldShopOrb self){
   if(!self||!ReferenceEquals(self,shopOrb)||!ReadyForWorldEntry)return;
   OpenWindow();
   if(modal)Record("Independent shop opened by native interaction in room "+coords,null);
  }
  Sprite CoinMedallion(){
   if(coinFallback)return coinFallback;
   const int size=24;coinPixels=new Texture2D(size,size,TextureFormat.RGBA32,false);coinPixels.filterMode=FilterMode.Point;
   var pix=new Color32[size*size];for(int y=0;y<size;y++)for(int x=0;x<size;x++){
    int a=x-11,b=y-11,n=a*a+b*b;pix[y*size+x]=n>112?new Color32(0,0,0,0):n>84?new Color32(121,77,40,255):n>62?new Color32(250,208,116,255):Math.Abs(a)+Math.Abs(b)<7?new Color32(253,211,107,255):new Color32(184,116,47,255);
   }
   coinPixels.SetPixels32(pix);coinPixels.Apply(false,true);
   coinFallback=Sprite.Create(coinPixels,new Rect(0,0,size,size),new Vector2(.5f,.5f),24f);return coinFallback;
  }
  bool PrepareTheme(){
   var ui=UIMgr.Inst;var hud=UIPlayerDataMgr.Inst;var effect=ui?ui.uiInfoSpellHover:null;if(!hud||!effect)return false;
   normalFont=(effect.text_Des?effect.text_Des.font:null)??(hud.text_CoinCount?hud.text_CoinCount.font:null);
   var stock=hud.pfb_UISlot?hud.pfb_UISlot.GetComponentInChildren<UISlotBag>(true):null;
   var frame=effect.spriteCommonFrame?effect.spriteCommonFrame:(effect.imageFrame?effect.imageFrame.sprite:null);
   var bag=hud.sprite_BagSpellBGDefault?hud.sprite_BagSpellBGDefault:(hud.image_BagSpellBG?hud.image_BagSpellBG.sprite:null);
   if(!coin&&hud.rtstCoinAndKey){foreach(var i in hud.rtstCoinAndKey.GetComponentsInChildren<Image>(true)){
    if(i.sprite&&(i.name.IndexOf("Coin",StringComparison.OrdinalIgnoreCase)>=0||i.sprite.name.IndexOf("Coin",StringComparison.OrdinalIgnoreCase)>=0)){coin=i.sprite;break;}
   }}
   if(!coin)foreach(var item in FindObjectsByType<ItemMono>(FindObjectsInactive.Include))if(item&&item.sprite_Coin){coin=item.sprite_Coin;break;}
   var accent=effect.spriteRareFrame?effect.spriteRareFrame:frame;
   var selected=stock&&stock.sprite_Hover?stock.sprite_Hover:accent;
   var slot=stock&&stock.sprite_Unhover?stock.sprite_Unhover:effect.spriteCommonImageFrame;
   if(!slot)slot=frame;var rim=effect.spriteEpicFrame?effect.spriteEpicFrame:accent;
   if(!coin&&effect.image_Icon&&effect.image_Icon.sprite&&effect.image_Icon.sprite.name.IndexOf("Coin",StringComparison.OrdinalIgnoreCase)>=0)coin=effect.image_Icon.sprite;
   var wandView=hud.pfb_UIWandDetail?hud.pfb_UIWandDetail.GetComponentInChildren<UIWand>(true):null;
   var wandSlot=wandView&&wandView.pfb_UISlotWand?wandView.pfb_UISlotWand:hud.uiSlotWand_Drag;
   var wandIdle=wandSlot&&wandSlot.sprite_Normal_Unhover?wandSlot.sprite_Normal_Unhover:
       wandSlot&&wandSlot.image_Slot_Normal&&wandSlot.image_Slot_Normal.sprite?wandSlot.image_Slot_Normal.sprite:slot;
   var wandHover=wandSlot&&wandSlot.sprite_Normal_Hover?wandSlot.sprite_Normal_Hover:selected;
   var potView=hud.uiPotionsCtrller&&hud.uiPotionsCtrller.pfb_UISlotPotion?
       hud.uiPotionsCtrller.pfb_UISlotPotion.GetComponentInChildren<UISlotPotion>(true):null;
   // Copy artwork references only. No original event handlers, drag logic or equipped wand is cloned or modified.
   theme=new NativeTheme{Window=bag?bag:frame,Header=rim,Slot=slot,SelectedSlot=selected,Detail=frame,Button=accent,Disabled=frame,Gold=coin?coin:CoinMedallion(),
    WandSlot=wandIdle,WandHover=wandHover,WandStrip=wandView&&wandView.image_BG?wandView.image_BG.sprite:null,
    PotionSlot=potView?potView.sprite_Unhover:null,PotionHover=potView?potView.sprite_Hover:null};
   return theme.Complete&&normalFont;
  }
  void OpenWindow(){
   if(!CanShow||modal)return;
   try{
    if(!PrepareTheme()){error="游戏界面素材暂未加载，未打开商店。";return;}
    BuildCatalogue();
    modal=new GameObject("Independent Choice Shop canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
    modal.transform.SetParent(transform,false);var canvas=modal.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=190;
    var scaler=modal.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.54f;
    window=modal.AddComponent<ShopWindow>();
    if(!window.Open(this,(RectTransform)modal.transform)){error="暂无法取得商店输入权限。";CloseWindow();return;}
    error=null;
   }catch(Exception e){error="未打开商店；详情见模组日志。";Record("Open shop failed",e);CloseWindow();}
  }
  internal void Record(string context,Exception e){if(e!=null)Logger.LogWarning(context+": "+e.GetType().Name+" "+e.Message);else Logger.LogInfo(context);}
 }
}
