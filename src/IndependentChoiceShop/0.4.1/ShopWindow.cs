using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Magicraft.ChoiceShop.Direct;
namespace Magicraft.ChoiceShop.UnityUI {
 public sealed partial class ShopWindow:MonoBehaviour {
  IShopViewBindings h;NativeTheme art;IDisposable latch;CheckoutGuard gate;string scope,query="";
  RectTransform root,panel,left,grid,idle,details,tierDivider,preview;
  Sprite emblem,orbEmblem;Texture2D emblemPixels,ballPixels;
  GameObject before;EventSystem openingSystem;
  ITextRun walletGold,mode,spaces,pageInfo,found,selectionName,selectionType,price,availability,notice,previewName,hint;
  Image selectedIcon,previewIcon;
  Rail tierRail;Reader reader,longReader,previewReader;
  Key buy,receipt,prev,next,filter,clear;InputField search;
  readonly Key[] tabs=new Key[3];
  sealed class Cell {
   internal Family Item;internal Image Frame,Face;internal bool Over;
  }
  sealed class Rank {
   internal Goods Item;internal Quote Offer;internal Key Row;internal ITextRun Cost;internal Image Coin;
  }
  readonly List<Rank> ranks=new List<Rank>();
  readonly List<Cell> cells=new List<Cell>();
  readonly Shelf shelf=new Shelf();
  Family chosenFamily;Goods selected;Quote quote;
  readonly PointerPreviewLatch<Cell> previewPress=new PointerPreviewLatch<Cell>();
  GoodsKind tab=GoodsKind.Spell;int page;
  bool closed,built,busy;float due;
  public bool IsClosed {get{return closed;}}
  bool ScopeOk(){return built&&!closed&&h.CanShow&&scope==h.Scope;}
  bool Interactive(){return ScopeOk()&&!busy&&!ordering&&!drawer;}
  public bool Open(IShopViewBindings bindings,RectTransform modalRoot){
   if(built||closed||bindings==null||!modalRoot||!bindings.CanShow||bindings.Theme==null||!bindings.Theme.Complete||
      bindings.SharedGuard==null||string.IsNullOrEmpty(bindings.Scope))return false;
   h=bindings;art=h.Theme;gate=h.SharedGuard;scope=h.Scope;
   try {
    latch=h.AcquireMenuInput(this);if(latch==null)return false;
    openingSystem=EventSystem.current;if(openingSystem){before=openingSystem.currentSelectedGameObject;openingSystem.SetSelectedGameObject(null);}
    root=Full(modalRoot,"Choice shop modal");Fill(root,new Color(.027f,.019f,.049f,.80f),null,true);
    CreateLayout();built=true;Switch(GoodsKind.Spell);Totals();return true;
   }catch(Exception e){Debug.LogWarning("[Independent Choice Shop] Build UI: "+e);Close();return false;}
  }
  static void Erase(RectTransform rect){if(rect){rect.gameObject.SetActive(false);Destroy(rect.gameObject);}}
  static void Empty(RectTransform parent){for(int i=parent.childCount-1;i>=0;i--)Erase((RectTransform)parent.GetChild(i));}
  void Status(string s,Color c){notice.Value=s;notice.Ink=c;}
  void Totals(){
   var w=h.Wallet();walletGold.Value=w.Known?ShopPresentation.GoldText(w.Gold):"—";
   mode.Value=w.Endless?"无尽模式":"普通冒险";
   spaces.Ink=Muted;spaces.Value=gate.IsLocked?"":("空位     法术  "+ShopPresentation.Capacity(w.Spells)+"      法杖  "+ShopPresentation.Capacity(w.Wands)+"      药水  "+ShopPresentation.Capacity(w.Potions));
   receipt.Rect.gameObject.SetActive(gate.IsLocked);
  }
  void Switch(GoodsKind kind){
   if(!Interactive())return;
   tab=kind;query="";if(search)search.SetTextWithoutNotify("");
   for(int i=0;i<3;i++)tabs[i].Light((int)kind==i);
   shelf.Load(h.Catalog(kind));page=0;Rebuild();
  }
  void Search(string text){
   if(!Interactive()||query==text)return;query=text??"";page=0;Rebuild();
  }
  void ClearAll(){
   if(!Interactive())return;shelf.Chosen.Clear();query="";if(search)search.SetTextWithoutNotify("");page=0;Rebuild();
  }
  int Pages{get{return ShopPresentation.Pages(shelf.Visible.Count,ShopPresentation.PageSize);}}
  void Turn(int delta){
   if(!Interactive())return;page=ShopPresentation.Page(page+delta,Pages);Rebuild();
  }
  void Rebuild(){
   previewPress.Cancel();ResetReader();ResetSelection();cells.Clear();Empty(grid);
   shelf.Apply(query);int pages=Pages;page=ShopPresentation.Page(page,pages);
   int start=page*ShopPresentation.PageSize,stop=Math.Min(shelf.Visible.Count,start+ShopPresentation.PageSize);
   for(int n=start;n<stop;n++)Card(shelf.Visible[n],n-start);
   bool filtered=shelf.Chosen.Count!=0;
   found.Value=(filtered?shelf.Caption():"全部"+ShopPresentation.Kind(tab))+"   ·   "+shelf.Visible.Count+" 种";
   filter.Light(filtered);filter.Text.Value=filtered?"筛选 ("+shelf.Chosen.Count+")":"筛选";
   clear.Button.interactable=filtered||query.Length>0;
   if(start>=stop){
    Label(grid,"没有符合条件的商品",23,Gold,20,146,800,44,TextAnchor.MiddleCenter);
    ButtonAt(grid,"清空筛选和搜索",335,216,170,40,ClearAll);
   }
   pageInfo.Value=(page+1)+"  /  "+pages;prev.Button.interactable=page>0;next.Button.interactable=page+1<pages;
   Hint(null);Status(tab==GoodsKind.Spell?"点图标展开等级和单价，选定后再购买。":"点图标查看属性和单价，购买前可选择数量。",Muted);
   if(gate.IsLocked)Status("上一笔交易待核对，已暂停购买。",Bad);
  }
  void Hint(Cell c){
   if(c==null){hint.Value="左键选中   ·   按住右键预览效果";hint.Ink=Muted;return;}
   var x=c.Item.First;
   hint.Value=x.Name+"   ·   "+(x.Kind==GoodsKind.Wand?x.Summary.Split('\n')[0]:x.Summary);
   hint.Ink=Mint;
  }
  void Card(Family f,int n){
   var x=f.First;int col=n%ShopPresentation.Columns,row=n/ShopPresentation.Columns;
   var r=At(grid,"商品 "+x.Name,4+col*84,4+row*84,76,76);
   var frame=Plate(r,Line,true);var face=Plate(Full(r,"Tile",2),Dark);
   var native=At(r,"Square slot",3,3,70,70);
   var square=Full(native,"Original slot");
   var fitter=square.gameObject.AddComponent<AspectRatioFitter>();fitter.aspectMode=AspectRatioFitter.AspectMode.FitInParent;fitter.aspectRatio=1;
   Sprite slot=x.Kind==GoodsKind.Potion&&art.PotionSlot?art.PotionSlot:art.WandSlot;
   var rim=h.RarityFrame(x);
   if(rim)Art(r,"品质",5,5,66,rim);
   else {var tile=Fill(square,new Color(1,1,1,.85f),slot);tile.preserveAspect=true;}
   var icon=h.IconFor(x);
   if(icon)Art(r,"商品图标",10,10,56,icon);else Label(r,x.Name,14,Ivory,6,7,64,62,TextAnchor.MiddleCenter,TextRole.Body);
   var button=r.gameObject.AddComponent<ShopCardButton>();var cell=new Cell{Item=f,Frame=frame,Face=face};
   Bind(button,face,()=>Pick(f));button.PreviewDown=()=>ShowInline(cell);button.PreviewUp=()=>EndInline(cell);
   button.Enter=()=>{if(Interactive()){cell.Over=true;Paint(cell);Hint(cell);}};
   button.Leave=()=>{cell.Over=false;if(!closed&&frame){Paint(cell);Hint(null);}};
   cells.Add(cell);
  }
  void Paint(Cell c){
   bool on=c.Item==chosenFamily;c.Frame.color=on?Mint:c.Over?Gold:Line;c.Face.color=on?Teal:c.Over?RGB(0x624050):Dark;
  }
  void ResetSelection(){
   gate.Cancel();chosenFamily=null;selected=null;quote=null;ranks.Clear();Empty(tierRail.Content);
   idle.gameObject.SetActive(true);details.gameObject.SetActive(false);
   foreach(var c in cells)if(c.Frame)Paint(c);
  }
  void Pick(Family f){
   if(!Interactive()||previewPress.Active||!cells.Exists(c=>c.Item==f))return;
   bool deselect=chosenFamily==f;ResetSelection();if(deselect)return;
   chosenFamily=f;idle.gameObject.SetActive(false);details.gameObject.SetActive(true);
   bool spell=tab==GoodsKind.Spell;
   tierRail.Outer.gameObject.SetActive(spell);tierDivider.gameObject.SetActive(spell);
   reader.Rail.Outer.gameObject.SetActive(spell);longReader.Rail.Outer.gameObject.SetActive(!spell);
   foreach(var c in cells)Paint(c);
   foreach(var x in f.Ranks){
    var rank=new Rank{Item=x};
    if(spell){
     var row=ButtonAt(tierRail.Content,"等级 "+x.Tier,0,ranks.Count*45,276,40,()=>SelectRank(rank),16);
     rank.Row=row;row.Text.Value="";
     Art(row.Rect,"Spell",8,4,32,h.IconFor(x));
     Label(row.Rect,ShopPresentation.Tier(x.Tier),17,Ivory,53,0,75,40);
     rank.Coin=Art(row.Rect,"Coin",137,9,22,art.Gold);
     rank.Cost=Label(row.Rect,"",16,Gold,165,0,105,40,TextAnchor.MiddleLeft,TextRole.CellPrice);
    }
    ranks.Add(rank);
   }
   tierRail.Resize(ranks.Count*45-5);RefreshPrices();SelectRank(ranks[0]);
  }
  Quote PriceFor(Goods x){
   var q=h.QuoteFor(x);return ShopPresentation.Bound(q,x.Kind,x.Id,x.Tier,scope)&&q.Gold>0?q:null;
  }
  void RefreshPrices(){
   foreach(var r in ranks){
    var nextPrice=PriceFor(r.Item);
    if(ShopPresentation.Same(nextPrice,r.Offer))continue;
    r.Offer=nextPrice;
    if(r.Row!=null){r.Coin.enabled=r.Offer!=null;r.Cost.Value=r.Offer==null?"无报价":ShopPresentation.GoldText(r.Offer.Gold);}
   }
  }
  void SelectRank(Rank r){
   if(!Interactive()||!ranks.Contains(r))return;
   gate.Cancel();selected=r.Item;quote=r.Offer;
   foreach(var tier in ranks)if(tier.Row!=null)tier.Row.Light(tier==r);
   SetArt(selectedIcon,h.IconFor(selected));selectionName.Value=selected.Name;
   bool spell=selected.Kind==GoodsKind.Spell;
   selectionType.Value=spell?ShopPresentation.Tier(selected.Tier)+"  ·  "+selected.Summary:tab==GoodsKind.Wand?"法杖  ·  #"+selected.Id:selected.Summary;
   (spell?reader:longReader).Show(h.Description(selected));
   Status(spell&&ranks.Count>4?"在左侧滚动选择等级，最高可选 "+ranks[ranks.Count-1].Item.Tier+" 级。":"点击购买选择数量，确认后才扣金币。",Muted);QuoteState();
  }
  void QuoteState(){
   if(selected==null||ordering)return;
   price.Value=quote==null?"无金币售价":ShopPresentation.GoldText(quote.Gold)+" 金币";
   var live=quote==null?null:h.Inspect(quote);var s=ShopPresentation.State(quote,live);
   bool ok=s==PriceState.Ready&&!gate.IsLocked;
   availability.Ink=ok?Mint:Bad;
   availability.Value=gate.IsLocked?"待核对":quote==null?"暂无报价":s==PriceState.Stale?"请重新选择":s==PriceState.Full?"空间不足":
     s==PriceState.Short?"金币不足":s==PriceState.Unavailable?"暂不可用":live.Delivery==DeliveryKind.Floor?"掉在脚边":ShopPresentation.Destination(tab);
   buy.Button.interactable=ok;buy.Text.Value=ok?"购买":"暂不可购买";
  }
  void ShowInline(Cell c){
   if(!Interactive()||!cells.Contains(c))return;
   previewPress.Begin(c);var x=chosenFamily==c.Item?selected:c.Item.First;
   preview.gameObject.SetActive(true);SetArt(previewIcon,h.IconFor(x));
   previewName.Value=x.Name+(x.Kind==GoodsKind.Spell?" · "+ShopPresentation.Tier(x.Tier):"");
   previewReader.Show(h.Description(x));
  }
  void ResetReader(){if(preview)preview.gameObject.SetActive(false);}
  void EndInline(Cell cell){if(previewPress.End(cell))ResetReader();}
  void EndInlineIfIdle(){
   if(!previewPress.Active)return;
   bool down;var mouse=Mouse.current;
   if(mouse!=null)down=mouse.rightButton.isPressed;
   else{try{down=Input.GetMouseButton(1);}catch(InvalidOperationException){return;}}
   if(previewPress.ReleaseIfIdle(down))ResetReader();
  }
  static bool EscapePressed(){
   var keyboard=Keyboard.current;if(keyboard!=null)return keyboard.escapeKey.wasPressedThisFrame;
   try{return Input.GetKeyDown(KeyCode.Escape);}catch(InvalidOperationException){return false;}
  }
  void OnApplicationFocus(bool focused){if(!focused&&built&&!closed&&previewPress.Cancel())ResetReader();}
  void Update(){
   if(!built||closed)return;
   try{
    if(!ScopeOk()){Close();return;}
    if(EscapePressed()){
     if(ordering)CancelOrder();else if(drawer)FinishFilters();else Close();return;
    }
    EndInlineIfIdle();
    if(Time.unscaledTime>=due){
     due=Time.unscaledTime+.36f;Fit();Totals();
     if(ordering)OrderState();else{RefreshPrices();QuoteState();}
    }
   }catch(Exception e){Debug.LogWarning("[Independent Choice Shop] Update UI: "+e);Close();}
  }
  public void Close(){
   if(closed)return;closed=true;previewPress.Cancel();
   var activePause=latch;latch=null;var closingRoot=root;root=null;
   var es=openingSystem;var prior=before;openingSystem=null;before=null;
   ModalCleanup.Run(
     ()=>{if(gate!=null&&activePause!=null)gate.Cancel();},
     ()=>{if(closingRoot){try{closingRoot.gameObject.SetActive(false);}finally{Destroy(closingRoot.gameObject);}}},
     ()=>{if(es&&EventSystem.current==es){
      var focus=es.currentSelectedGameObject;
      if(!focus||(closingRoot&&focus.transform.IsChildOf(closingRoot)))es.SetSelectedGameObject(prior&&prior.activeInHierarchy?prior:null);
     }},
     ()=>{if(activePause!=null)activePause.Dispose();},
     e=>Debug.LogWarning("[Independent Choice Shop] Close cleanup: "+e.Message));
   foreach(var obj in new UnityEngine.Object[]{bevel,trim,emblem,orbEmblem,emblemPixels,ballPixels})if(obj)Destroy(obj);
  }
  void OnDisable(){if(built||latch!=null)Close();}
  void OnDestroy(){Close();}
 }
}
