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
 [BepInPlugin("jasper.magicraft.independentshop","Independent Choice Shop","0.3.4")]
 public sealed partial class ChoiceShop:BaseUnityPlugin,IShopViewBindings {
  ConfigEntry<bool> enabledShop;ConfigEntry<float> distance;
  NativeCheckout native;CheckoutGuard gate;ShopWindow window;NativeTheme theme;Font normalFont;Sprite coin,coinFallback;Texture2D coinPixels;
  GameObject modal; WorldShopOrb shopOrb;World world;RoomController room;BattleData run;Vector2Int coords;Vector3 anchor;
  Entity orb;SpecialObj303EndlessStoreRefresher endlessOrb;bool endless,near,signature;
  int stage,free,revisions;string scope;float scan;string error;
  Dictionary<GoodsKind,List<Goods>> goods=new Dictionary<GoodsKind,List<Goods>>();
  Dictionary<string,Sprite> icons=new Dictionary<string,Sprite>();
  float lastWarning,orbRetry;
  internal bool TransactionalSignature {get{return signature;}}
  public CheckoutGuard SharedGuard {get{return gate;}}
  public NativeTheme Theme {get{return theme;}}
  public string Scope {get{return scope;}}
  public bool CanShow {get{return ShopIsLive&&UiClear();}}
  internal bool ReadyForWorldEntry {get{return !modal&&CanShow&&TimeScaleMgr.Inst&&!TimeScaleMgr.Inst.GamePaused;}}
  internal Font OrbFont {get{
   var ui=UIMgr.Inst;var hud=UIPlayerDataMgr.Inst;var original=ui?ui.uiInfoSpellHover:null;
   return original&&original.text_Des?original.text_Des.font:hud&&hud.text_CoinCount?hud.text_CoinCount.font:null;
  }}
  internal string OrbHint {get{return error;}}
  internal bool ShopIsLive {get{
   var level=LevelMgr.Inst;var player=PlayerMgr.Inst;
   if(!enabledShop.Value||!near||world==null||!world.IsCreated||World.DefaultGameObjectInjectionWorld!=world||level==null||player==null||run==null||
       !ReferenceEquals(player.BaData,run)||!ReferenceEquals(level.CurrentRoomCtrller,room)||coords!=level.CurrentRoomMapPos||GameMgr.InEndlessMode!=endless||
       Dist((Vector3)player.PlayerPointIgnoreZ,anchor)>Mathf.Pow(Mathf.Clamp(distance.Value,1f,8f)+.2f,2f))return false;
   if(endless)return endlessOrb&&endlessOrb.isActiveAndEnabled&&endlessOrb.Model&&endlessOrb.Model.activeInHierarchy&&
       SpecialObj301EndlessStoreCtrller.Inst!=null&&endlessOrb.costStage==stage&&endlessOrb.freeCost==free;
   var em=world.EntityManager;return orb!=Entity.Null&&em.Exists(orb)&&em.HasComponent<SpecialObj18>(orb)&&
       em.GetComponentData<SpecialObj18>(orb).isInitialized&&em.GetComponentData<SpecialObj18>(orb).useTimer==stage;
  }}
  void Awake(){
   enabledShop=Config.Bind("Shop","Enabled",true,"Show the shop beside the refresh sphere only.");
   distance=Config.Bind("Shop","InteractDistance",5f,"Maximum range from the refresh sphere.");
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
    (!ui.uiSetting||!ui.uiSetting.IsOpen)&&!ui.IsAnyBuildPanelOpen()&&!hud.IsBagOpen;
  }
  static float Dist(Vector3 a,Vector3 b){float x=a.x-b.x,y=a.y-b.y;return x*x+y*y;}
  bool Locate(World w,PlayerMgr p,bool isEndless,out Entity no,out SpecialObj303EndlessStoreRefresher en,out Vector3 pos,out int stage,out int free){
   no=Entity.Null;en=null;pos=default;stage=free=0;float best=Mathf.Pow(Mathf.Clamp(distance.Value,1f,8f),2f);
   var point=(Vector3)p.PlayerPointIgnoreZ;
   if(isEndless){
    if(!SpecialObj301EndlessStoreCtrller.Inst)return false;
    foreach(var r in FindObjectsByType<SpecialObj303EndlessStoreRefresher>()){
     if(!r||!r.isActiveAndEnabled||!r.Model||!r.Model.activeInHierarchy)continue;float d=Dist(r.transform.position,point);
     if(d>=best)continue;best=d;en=r;pos=r.transform.position;stage=r.costStage;free=r.freeCost;
    }return en;
   }
   var em=w.EntityManager;
   using(var query=em.CreateEntityQuery(ComponentType.ReadOnly<SpecialObj18>(),ComponentType.ReadOnly<LocalTransform>()))
   using(var candidates=query.ToEntityArray(Allocator.Temp))
    foreach(var r in candidates){
     var b=em.GetComponentData<SpecialObj18>(r);if(!b.isInitialized||em.HasComponent<Parent>(r)&&!em.HasComponent<LocalToWorld>(r))continue;
     var q=em.HasComponent<LocalToWorld>(r)?(Vector3)em.GetComponentData<LocalToWorld>(r).Position:(Vector3)em.GetComponentData<LocalTransform>(r).Position;
     float d=Dist(q,point);if(d>=best)continue;best=d;no=r;pos=q;stage=b.useTimer;
    }
   return no!=Entity.Null;
  }
  void Update(){
   try{
    if(modal&&(!window||window.IsClosed))CloseWindow();
    if(Time.unscaledTime<scan)return;scan=Time.unscaledTime+.24f;
    var w=World.DefaultGameObjectInjectionWorld;var p=PlayerMgr.Inst;var l=LevelMgr.Inst;bool mode=GameMgr.InEndlessMode;
    Entity no=Entity.Null;SpecialObj303EndlessStoreRefresher en=null;Vector3 at=default;int s=0,f=0;
    bool ok=enabledShop.Value&&w!=null&&w.IsCreated&&p&&l&&l.CurrentRoomCtrller!=null&&p.BaData!=null&&Locate(w,p,mode,out no,out en,out at,out s,out f);
    if(!ok){CloseWindow();DropOrb();near=false;return;}
    if(!near||w!=world||!ReferenceEquals(l.CurrentRoomCtrller,room)||l.CurrentRoomMapPos!=coords||!ReferenceEquals(p.BaData,run)||mode!=endless||no!=orb||!ReferenceEquals(en,endlessOrb)||stage!=s||free!=f){
     CloseWindow();DropOrb();error=null;scope=(++revisions).ToString(System.Globalization.CultureInfo.InvariantCulture);world=w;room=l.CurrentRoomCtrller;coords=l.CurrentRoomMapPos;run=p.BaData;endless=mode;orb=no;endlessOrb=en;stage=s;free=f;
    }
    anchor=at;near=true;
    if(signature&&!shopOrb&&!modal&&Time.unscaledTime>=orbRetry&&OrbFont){
     orbRetry=Time.unscaledTime+1.2f;
     shopOrb=WorldShopOrb.Create(this,w,no,en,anchor,scope);
    }
   }catch(Exception e){near=false;CloseWindow();DropOrb();if(Time.unscaledTime>lastWarning){Record("Shop sphere lookup suspended",e);lastWarning=Time.unscaledTime+5f;}}

  }
  void CloseWindow(){
   var old=window;var shell=modal;window=null;modal=null;
   ModalCleanup.Run(
      ()=>{if(old){try{old.Close();}finally{Destroy(old);}}},
      ()=>{if(shell){try{shell.SetActive(false);}finally{Destroy(shell);}}},
      null,null,e=>Record("Closing choice shop",e));
  }
  void DropOrb(){var old=shopOrb;shopOrb=null;if(old){try{old.Release();}catch(Exception e){Record("Removing own shop orb",e);}finally{Destroy(old.gameObject);}}}
  void OnDisable(){CloseWindow();DropOrb();}
  void OnDestroy(){try{CloseWindow();DropOrb();if(coinFallback)Destroy(coinFallback);if(coinPixels)Destroy(coinPixels);}finally{WorldShopOrb.Unlink();}}
  internal void OpenFromWorldOrb(WorldShopOrb self){
   if(!self||!ReferenceEquals(self,shopOrb)||!ReadyForWorldEntry)return;
   OpenWindow();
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
