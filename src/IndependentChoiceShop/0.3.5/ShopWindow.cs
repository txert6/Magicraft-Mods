// Native wand-slot artwork and a docked read-only preview. Only the explicit checkout button buys.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Magicraft.ChoiceShop.Direct;
namespace Magicraft.ChoiceShop.UnityUI {
 public sealed class ShopWindow:MonoBehaviour {
  static readonly Color Back=new Color(.075f,.063f,.084f,.98f), Well=new Color(.085f,.071f,.10f,.94f);
  static readonly Color Line=new Color(.63f,.48f,.33f,.62f), Gold=new Color(1f,.86f,.53f), Muted=new Color(.79f,.73f,.69f);
  static readonly Color PreviewColor=new Color(.64f,.90f,1f), Bad=new Color(1f,.55f,.50f);
  static readonly Color Dark=new Color(.20f,.16f,.21f,.95f), Ready=new Color(.60f,.90f,.65f);
  IShopViewBindings h;NativeTheme art;IDisposable latch;CheckoutGuard gate;string scope,query="";
  RectTransform root,grid,readerArea;GameObject before;EventSystem openingSystem;
  ITextRun walletGold,mode,spaceSpell,spaceWand,spacePotion,pageInfo,found,selectionName,selectionType,price,availability,notice,readerTitle,readerBody;
  Image selectedIcon,selectedFrame,readerIcon,readerFrame,priceCoin; ScrollRect readerScroll; RectTransform readerContent;
  Button buy,repeat,receipt,prev,next;ITextRun buyLabel;
  readonly Dictionary<GoodsKind,Button> tabs=new Dictionary<GoodsKind,Button>();
  sealed class Cell {
   public Goods Item;public Quote Shown;public Image Tile,Coin,PreviewPip;public ITextRun Price;
   public Sprite Idle,Hover;
  }
  readonly List<Cell> cells=new List<Cell>(); readonly List<Goods> list=new List<Goods>();readonly List<GameObject> cardRoots=new List<GameObject>();
  Goods selected,previewed; Quote quote;Intent ticket;
  readonly PointerPreviewLatch<Cell> previewPress=new PointerPreviewLatch<Cell>(); GoodsKind tab=GoodsKind.Spell;int page,columns;
  bool closed,built,delivered,doubt,readerNeedsReflow;float due;
  static RectTransform Box(RectTransform parent,string name,float x,float y,float x1,float y1) {
   var o=new GameObject(name,typeof(RectTransform));var r=(RectTransform)o.transform;r.SetParent(parent,false);
   r.anchorMin=new Vector2(x,y);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;return r;
  }
  static Image ImageAt(RectTransform parent,string name,float x,float y,float x1,float y1,Sprite sprite=null,Color? color=null,bool raycast=false){
   var rect=Box(parent,name,x,y,x1,y1);var image=rect.gameObject.AddComponent<Image>();SetSprite(image,sprite);
   image.raycastTarget=raycast;image.color=color??Color.white;return image;
  }
  static void SetSprite(Image image,Sprite sprite){
   image.sprite=sprite;image.type=sprite&&sprite.border.sqrMagnitude>0?Image.Type.Sliced:Image.Type.Simple;
  }
  static Image Appear(RectTransform parent,string name,float x,float y,float x1,float y1,Sprite sprite=null,Color? color=null){
   var i=ImageAt(parent,name,x,y,x1,y1,sprite,color);i.type=Image.Type.Simple;i.preserveAspect=true;return i;
  }
  static RectTransform Square(RectTransform p,string name,float x,float y,float x1,float y1,float limit){
   var holder=Box(p,name,x,y,x1,y1);var r=Box(holder,"Square",.5f,.5f,.5f,.5f);
   // Separate parent from the aspect-fitted visual so text size doesn't distort the native slot.
   var a=r.gameObject.AddComponent<AspectRatioFitter>();a.aspectMode=AspectRatioFitter.AspectMode.FitInParent;a.aspectRatio=1;
   if(limit>0){var edge=Box(r,"Safe inset",limit,limit,1-limit,1-limit);return edge;}return r;
  }
  static void Rule(RectTransform r,string name,float x,float y,float x1,float y1){
   ImageAt(r,name,x,y,x1,y1,null,Line);
  }
  ITextRun L(RectTransform p,string text,TextRole role,TextAnchor align,int size,float x,float y,float x1,float y1){
   var v=h.AddText(Box(p,"Localized text",x,y,x1,y1),role,align,size);
   if(v==null)throw new InvalidOperationException("Native text is unavailable");v.Value=text;return v;
  }
  Button B(RectTransform p,string text,Action onClick,float x,float y,float x1,float y1,out ITextRun label){
   var hit=ImageAt(p,text,x,y,x1,y1,art.Button,Color.white,true);
   var b=hit.gameObject.AddComponent<Button>();b.targetGraphic=hit;b.colors=Colors();
   b.onClick.AddListener(()=>{if(!closed)onClick();});
   label=L((RectTransform)hit.transform,text,TextRole.Action,TextAnchor.MiddleCenter,15,.055f,.025f,.945f,.975f);
   return b;
  }
  static ColorBlock Colors(){var c=ColorBlock.defaultColorBlock;c.normalColor=Color.white;c.highlightedColor=new Color(1f,.98f,.75f);c.selectedColor=c.highlightedColor;c.pressedColor=new Color(.83f,.70f,.56f);c.disabledColor=new Color(.66f,.64f,.66f);c.fadeDuration=.07f;return c;}
  public bool IsClosed {get{return closed;}}
  public bool Open(IShopViewBindings bindings,RectTransform modalRoot){
   if(built||closed||bindings==null||!modalRoot||!bindings.CanShow||bindings.Theme==null||!bindings.Theme.Complete||
      bindings.SharedGuard==null||string.IsNullOrEmpty(bindings.Scope))return false;
   h=bindings;art=h.Theme;gate=h.SharedGuard;scope=h.Scope;
   try {
    latch=h.AcquireMenuInput(this);if(latch==null)return false;
    var es=EventSystem.current;openingSystem=es;if(es)before=es.currentSelectedGameObject;
    root=Box(modalRoot,"Choice shop modal",0,0,1,1);ImageAt(root,"Input shield",0,0,1,1,null,new Color(.035f,.029f,.040f,.76f),true);
    var panel=Box(root,"Native inventory counter",.038f,.042f,.962f,.958f);
    ImageAt(panel,"Opaque inventory backing",0,0,1,1,null,Back);ImageAt(panel,"Native inventory art",0,0,1,1,art.Window);
    var content=Box(panel,"Shop content",.026f,.031f,.974f,.974f);
    ImageAt(content,"Shop content backing",0,0,1,1,null,new Color(.09f,.075f,.112f,.88f));
    var head=Box(content,"Shop heading",.025f,.861f,.975f,.985f);
    ImageAt(head,"Inventory frame",0,0,1,1,art.Header,null);
    L(head,"魔导货栈",TextRole.Title,TextAnchor.MiddleLeft,29,.026f,.17f,.42f,.87f);
    mode=L(head,"",TextRole.Caption,TextAnchor.MiddleLeft,14,.32f,.13f,.59f,.86f);
    var purse=Box(head,"Coin balance",.626f,.15f,.842f,.85f);
    ImageAt(purse,"Balance well",0,0,1,1,null,Well);
    Appear(purse,"Native coin",.055f,.18f,.32f,.82f,art.Gold);
    walletGold=L(purse,"",TextRole.Action,TextAnchor.MiddleLeft,16,.33f,.04f,.99f,.96f);walletGold.Ink=Gold;
    ITextRun unused;var close=B(head,"关闭",Close,.87f,.17f,.98f,.83f,out unused);
    var nav=Box(content,"Shelf tabs and search",.025f,.763f,.975f,.847f);
    tabs[GoodsKind.Spell]=B(nav,"法术",()=>Switch(GoodsKind.Spell),0,0,.104f,1,out unused);
    tabs[GoodsKind.Wand]=B(nav,"法杖",()=>Switch(GoodsKind.Wand),.112f,0,.216f,1,out unused);
    tabs[GoodsKind.Potion]=B(nav,"药水",()=>Switch(GoodsKind.Potion),.224f,0,.328f,1,out unused);
    found=L(nav,"",TextRole.Caption,TextAnchor.MiddleLeft,14,.354f,0,.583f,1);
    h.AddSearch(Box(nav,"Search current category",.59f,0,1,1),Search);
    var shelf=Box(content,"Wand-style catalogue",.025f,.124f,.708f,.746f);
    var headline=Box(shelf,"Catalogue navigation",0,.868f,1,1);
    L(headline,"货架",TextRole.Action,TextAnchor.MiddleLeft,17,.015f,.04f,.22f,.96f);
    L(headline,"左键选货 · 按住右键看效果",TextRole.Caption,TextAnchor.MiddleLeft,14,.136f,.04f,.60f,.96f);
    prev=B(headline,"上页",()=>Page(-1),.715f,.075f,.782f,.925f,out unused);
    pageInfo=L(headline,"",TextRole.Caption,TextAnchor.MiddleCenter,14,.785f,0,.900f,1);
    next=B(headline,"下页",()=>Page(1),.903f,.075f,.970f,.925f,out unused);
    grid=Box(shelf,"Wand-slot strips",0,.414f,1,.863f);
    // The shared preview rail remains attached to the catalogue, without hiding or moving any slot.
    readerArea=Box(shelf,"Inline preview immediately below slots",0,0,1,.402f);
    ImageAt(readerArea,"Preview backing",0,0,1,1,null,Well);Rule(readerArea,"Preview top rule",.014f,.976f,.986f,.988f);
    var readerHeader=Box(readerArea,"Inline preview heading",.023f,.704f,.975f,.948f);
    var bit=Square(readerHeader,"Compact native preview icon",0,0,.092f,1,.01f);
    readerFrame=Appear(bit,"Native level frame",0,0,1,1);readerIcon=Appear(bit,"Original preview sprite",.11f,.10f,.89f,.90f);
    readerTitle=L(readerHeader,"效果预览",TextRole.Action,TextAnchor.MiddleLeft,16,.098f,.02f,.995f,.98f);readerTitle.Ink=PreviewColor;
    BuildReader(Box(readerArea,"Full effect and attributes viewport",.033f,.085f,.974f,.676f));
    var checkout=Box(content,"Inventory and checkout",.722f,.124f,.975f,.746f);
    ImageAt(checkout,"Native information frame",0,0,1,1,art.Detail);ImageAt(checkout,"Checkout backing",.027f,.033f,.973f,.967f,null,Well);
    L(checkout,"购买",TextRole.Title,TextAnchor.MiddleLeft,20,.075f,.855f,.60f,.958f);
    var medallion=Square(checkout,"Selected native item icon",.059f,.615f,.37f,.843f,.015f);
    Appear(medallion,"Native item slot",0,0,1,1,art.WandSlot); selectedFrame=Appear(medallion,"Selected rarity",.08f,.08f,.92f,.92f);
    selectedIcon=Appear(medallion,"Selected original sprite",.13f,.13f,.87f,.87f);
    selectionType=L(checkout,"",TextRole.Caption,TextAnchor.MiddleLeft,13,.385f,.761f,.94f,.84f);
    selectionName=L(checkout,"",TextRole.Item,TextAnchor.MiddleLeft,17,.385f,.615f,.94f,.756f);
    Rule(checkout,"Selection divider",.075f,.596f,.925f,.601f);
    var amount=Box(checkout,"Purchase price",.075f,.506f,.925f,.582f);
    priceCoin=Appear(amount,"Gold",.006f,.12f,.13f,.88f,art.Gold);
    price=L(amount,"",TextRole.Action,TextAnchor.MiddleLeft,17,.155f,0,1,1);
    availability=L(checkout,"",TextRole.Caption,TextAnchor.MiddleLeft,14,.075f,.425f,.925f,.502f);
    L(checkout,"剩余位置",TextRole.Caption,TextAnchor.MiddleLeft,13,.075f,.347f,.925f,.411f);
    spaceSpell=L(checkout,"",TextRole.Caption,TextAnchor.MiddleLeft,13,.075f,.264f,.40f,.342f);
    spaceWand=L(checkout,"",TextRole.Caption,TextAnchor.MiddleCenter,13,.38f,.264f,.66f,.342f);
    spacePotion=L(checkout,"",TextRole.Caption,TextAnchor.MiddleRight,13,.64f,.264f,.925f,.342f);
    buy=B(checkout,"购买",Purchase,.075f,.129f,.925f,.246f,out buyLabel);
    repeat=B(checkout,"重新选购",()=>{if(selected!=null)Pick(selected);},.075f,.038f,.461f,.116f,out unused);
    receipt=B(checkout,"核对交易",CheckReceipt,.49f,.038f,.925f,.116f,out unused);
    var footer=Box(content,"Checkout status",.025f,.022f,.975f,.108f);Rule(footer,"Status divider",0,.970f,1,.998f);
    notice=L(footer,"",TextRole.Caption,TextAnchor.MiddleLeft,15,.013f,.03f,.986f,.96f);
    built=true;Canvas.ForceUpdateCanvases();columns=CurrentColumns();ResetSelection();ResetReader();Rebuild();Totals();
    Status(gate.IsLocked?"上一笔交易待核对，确认前不允许再次扣款。":"左键选中，按住右键在货架下看效果，再用「购买」确认。",gate.IsLocked?Bad:Muted);
    if(es)es.SetSelectedGameObject(close.gameObject);return true;
   }catch(Exception e){Debug.LogWarning("[Independent Choice Shop] Build UI: "+e.Message);Close();return false;}
  }
  void BuildReader(RectTransform outer){
   var viewport=Box(outer,"Preview viewport",0,0,.972f,1);
   viewport.gameObject.AddComponent<RectMask2D>();var hit=viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
   readerContent=Box(viewport,"Native description contents",0,1,1,1);readerContent.pivot=new Vector2(.5f,1f);
   var layout=readerContent.gameObject.AddComponent<VerticalLayoutGroup>();layout.childControlHeight=true;layout.childControlWidth=true;layout.childForceExpandHeight=false;
   layout.childForceExpandWidth=true;layout.padding=new RectOffset(0,8,1,4);
   var fitter=readerContent.gameObject.AddComponent<ContentSizeFitter>();fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
   readerBody=L(readerContent,"",TextRole.Body,TextAnchor.UpperLeft,15,0,0,1,1);
   readerScroll=outer.gameObject.AddComponent<ScrollRect>();readerScroll.viewport=viewport;readerScroll.content=readerContent;readerScroll.horizontal=false;
   readerScroll.movementType=ScrollRect.MovementType.Clamped;readerScroll.scrollSensitivity=26f;readerScroll.inertia=false;
   var track=ImageAt(outer,"Scroll track",.981f,0,1,1,null,Dark);var bar=track.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;
   var slide=Box((RectTransform)track.transform,"Scroll sliding area",.19f,.025f,.81f,.975f);
   var handle=ImageAt(slide,"Scroll thumb",0,0,1,1,null,Line,true);bar.handleRect=(RectTransform)handle.transform;bar.targetGraphic=handle;
   readerScroll.verticalScrollbar=bar;readerScroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
  }
  int CurrentColumns(){return ShopPresentation.Columns(grid.rect.width, grid.rect.height);}
  void Status(string message,Color color){notice.Value=message;notice.Ink=color;}
  bool ScopeOk(){return built&&!closed&&h.CanShow&&scope==h.Scope;}
  bool Interactive(){return ScopeOk();}
  void Totals(){
   var w=h.Wallet();
   walletGold.Value=w.Known?ShopPresentation.GoldText(w.Gold):"—";
   mode.Value=w.Known?(w.Endless?"无尽模式":"普通冒险"):"";
   spaceSpell.Value="法术 "+ShopPresentation.Capacity(w.Spells);
   spaceWand.Value="法杖 "+ShopPresentation.Capacity(w.Wands);
   spacePotion.Value="药水 "+ShopPresentation.Capacity(w.Potions);
   receipt.interactable=gate.IsLocked;
  }
  void ClearArt(Image icon,Image rim){
   icon.enabled=false;icon.sprite=null;rim.enabled=false;rim.sprite=null;
  }
  void ItemArt(Goods x,Image icon,Image rim){
   var sp=h.IconFor(x);icon.sprite=sp;icon.enabled=sp;var frame=h.RarityFrame(x);rim.sprite=frame;rim.enabled=frame;
  }
  void ResetSelection(){
   gate.Cancel();selected=null;quote=null;ticket=null;delivered=false;
   selectionName.Value="尚未选择商品";selectionType.Value="左键选中"; ClearArt(selectedIcon,selectedFrame);
   price.Value="—"; price.Ink=Muted;priceCoin.enabled=false;
   Availability("选中商品后显示实时价格。",Muted);repeat.interactable=false;BuyState("购买",false);
  }
  void ResetReader(){
   previewPress.Cancel();previewed=null;ClearArt(readerIcon,readerFrame);
   readerTitle.Value="效果预览";readerBody.Value="按住任一格子的右键，即可在这里看效果和属性。松开后收起，不改变当前待购物品。";
   readerNeedsReflow=true;
  }
  void RefreshReaderLayout(){
   if(!readerContent||!readerScroll||!readerNeedsReflow)return;readerNeedsReflow=false;
   Canvas.ForceUpdateCanvases();readerBody.Reflow();
   LayoutRebuilder.ForceRebuildLayoutImmediate(readerContent);readerScroll.StopMovement();readerScroll.verticalNormalizedPosition=1f;
  }
  void BuyState(string label,bool state){
   buyLabel.Value=label;buyLabel.Ink=state?Gold:Muted;buy.interactable=state;
   SetSprite((Image)buy.targetGraphic,state?art.Button:art.Disabled);
  }
  void Availability(string message,Color color){availability.Value=message;availability.Ink=color;}
  void Switch(GoodsKind k){if(!Interactive()||tab==k)return;tab=k;page=0;ResetSelection();ResetReader();Rebuild();}
  void Search(string v){if(!Interactive())return;query=(v??"").Trim();page=0;ResetSelection();ResetReader();Rebuild();}
  void Page(int delta){if(!Interactive())return;page+=delta;ResetSelection();ResetReader();Rebuild();}
  void RefreshPrices(){
   var w=h.Wallet();
   foreach(var row in cells){
    var q=h.QuoteFor(row.Item);bool known=ShopPresentation.Bound(q,row.Item.Kind,row.Item.Id,row.Item.Tier,scope);
    bool shortGold=known&&w.Known&&q.Gold>w.Gold;row.Coin.enabled=known;row.Shown=known?q:null;
    row.Price.Ink=shortGold?Bad:known?Gold:Muted;row.Price.Value=known?ShopPresentation.GoldText(q.Gold):"不可购买";
   }
  }
  void Decorate(){
   foreach(var r in cells){
    bool aim=r.Item.Matches(selected), see=r.Item.Matches(previewed);
    SetSprite(r.Tile,aim?r.Hover:r.Idle);r.PreviewPip.enabled=see;
   }
   foreach(var kv in tabs)SetSprite((Image)kv.Value.targetGraphic,kv.Key==tab?art.Header:art.Button);
  }
  void Rebuild(){
   cells.Clear();list.Clear();var all=h.Catalog(tab);
   if(all!=null)foreach(var x in all)if(x!=null&&x.Id>0&&x.Kind==tab&&ShopPresentation.Matches(x.Name,x.Group,query))list.Add(x);
   int step=columns*2;int pages=ShopPresentation.Pages(list.Count,step);page=ShopPresentation.Page(page,pages);
   prev.interactable=page>0;next.interactable=page+1<pages;pageInfo.Value=(page+1)+" / "+pages;
   found.Value=ShopPresentation.Kind(tab)+" · "+list.Count+" 件";
   foreach(var r in cardRoots)if(r){r.SetActive(false);Destroy(r);}cardRoots.Clear();
   for(int band=0;band<2;band++){
    float y=band==0?.512f:.011f,Y=band==0?.990f:.489f;
    var rail=ImageAt(grid,"Original wand track",.009f,y,.991f,Y,null,Dark);
    cardRoots.Add(rail.gameObject);
    if(art.WandStrip)ImageAt((RectTransform)rail.transform,"Native wand background",0,0,1,1,art.WandStrip);
   }
   for(int i=step*page;i<Math.Min(list.Count,step*(page+1));i++)MakeCell(list[i],i%step);
   if(list.Count==0){
    var empty=Box(grid,"Empty catalogue",.03f,.32f,.97f,.69f);cardRoots.Add(empty.gameObject);
    ImageAt(empty,"Readable empty state",0,0,1,1,null,Well);
    L(empty,"没有匹配的商品",TextRole.Item,TextAnchor.MiddleCenter,17,0,0,1,1);
   }
   Decorate();RefreshPrices();
  }
  void MakeCell(Goods x,int index){
   float pitch=.966f/columns, x0=.017f+(index%columns)*pitch, y=index<columns?.510f:.010f;
   var slot=Box(grid,"Offer "+x.Id,x0+.003f,y,x0+pitch-.003f,y+.478f);cardRoots.Add(slot.gameObject);
   var hit=slot.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
   var square=Square(slot,"Original slot square",.11f,.335f,.89f,.980f,.003f);
   Sprite idle=x.Kind==GoodsKind.Potion&&art.PotionSlot?art.PotionSlot:art.WandSlot, hover=x.Kind==GoodsKind.Potion&&art.PotionHover?art.PotionHover:art.WandHover;
   var tile=Appear(square,"Native normal slot",0,0,1,1,idle);
   var rim=h.RarityFrame(x);if(rim)Appear(square,"Native rarity layer",.075f,.075f,.925f,.925f,rim);
   var icon=h.IconFor(x);if(icon)Appear(square,"Unaltered game icon",.13f,.13f,.87f,.87f,icon);
   if(x.Kind==GoodsKind.Spell){
    var badge=ImageAt(slot,"Visible spell level",.63f,.72f,.985f,.965f,null,Well);
    var level=L((RectTransform)badge.transform,ShopPresentation.Tier(x.Tier),TextRole.Caption,TextAnchor.MiddleCenter,12,0,0,1,1);level.Ink=Gold;
   }
   var pip=ImageAt(slot,"Preview marker",.090f,.290f,.910f,.315f,null,PreviewColor);pip.enabled=false;
   L(slot,x.Name,TextRole.CellTitle,TextAnchor.MiddleCenter,13,.006f,.144f,.994f,.322f);
   var coin=Appear(slot,"Coin",.112f,.005f,.27f,.147f,art.Gold);
   var value=L(slot,"",TextRole.CellPrice,TextAnchor.MiddleCenter,12,.256f,0,.992f,.145f);
   var button=slot.gameObject.AddComponent<ShopCardButton>();button.targetGraphic=tile;button.colors=Colors();
   var cell=new Cell{Tile=tile,Idle=idle,Hover=hover,Item=x,Coin=coin,Price=value,PreviewPip=pip};
   button.onClick.AddListener(()=>Pick(x));button.PreviewDown=()=>ShowInline(cell);button.PreviewUp=()=>EndInline(cell);
   cells.Add(cell);
  }
  void ShowInline(Cell cell){
   if(cell==null||cell.Item==null||!Interactive())return;
   var x=cell.Item;previewPress.Begin(cell);
   previewed=x;readerTitle.Value="效果预览  ·  "+x.Name+(x.Kind==GoodsKind.Spell?"   ["+ShopPresentation.Tier(x.Tier)+"]":"");
   ItemArt(x,readerIcon,readerFrame);
   var details=h.Description(x);readerBody.Value=string.IsNullOrWhiteSpace(details)?"游戏没有返回可核实的描述。":details;
   readerNeedsReflow=true;Decorate();
  }
  void EndInline(Cell cell){if(previewPress.End(cell)){ResetReader();Decorate();}}
  void EndInlineIfIdle(){
   if(!previewPress.Active)return;
   bool down;
   var mouse=Mouse.current;
   if(mouse!=null)down=mouse.rightButton.isPressed;
   else{try{down=Input.GetMouseButton(1);}catch(InvalidOperationException){return;}}
   if(previewPress.ReleaseIfIdle(down)){ResetReader();Decorate();}
  }
  static bool EscapePressed(){
   var keyboard=Keyboard.current;
   if(keyboard!=null)return keyboard.escapeKey.wasPressedThisFrame;
   try{return Input.GetKeyDown(KeyCode.Escape);}catch(InvalidOperationException){return false;}
  }
  void OnApplicationFocus(bool focused){if(!focused&&built&&!closed&&previewPress.Cancel()){ResetReader();Decorate();}}
  void Pick(Goods x){
   if(x==null||!Interactive())return;
   var chosen=cells.Find(r=>r.Item.Matches(x));var now=h.QuoteFor(x);
   if(chosen==null)return;
   bool valid=ShopPresentation.Bound(now,x.Kind,x.Id,x.Tier,scope);
   if(!ShopPresentation.Selectable(chosen.Shown,now,valid)){
    ResetSelection();Decorate();RefreshPrices();Status("报价已变更，请查看新价后再左键选中。",Bad);return;
   }
   gate.Cancel();selected=x;delivered=false;quote=now;var liveQuote=valid?h.Inspect(quote):null;ticket=liveQuote!=null?gate.Arm(quote,liveQuote.Delivery):null;
   ItemArt(x,selectedIcon,selectedFrame);selectionName.Value=x.Name;
   selectionType.Value=ShopPresentation.Kind(x.Kind)+(x.Kind==GoodsKind.Spell?" · "+ShopPresentation.Tier(x.Tier):"");
   priceCoin.enabled=valid;price.Value=valid?ShopPresentation.GoldText(quote.Gold)+" 金币":"无金币售价";price.Ink=valid?Gold:Muted;
   repeat.interactable=false;Decorate();Status("已选中「"+x.Name+"」。",Muted);QuoteState();
  }
  void QuoteState(){
   if(selected==null)return;
   if(delivered)return;
   if(gate.IsLocked||doubt){Availability("上一笔交易待核对。",Bad);BuyState("暂停购买",false);return;}
   if(!ShopPresentation.Bound(quote,selected.Kind,selected.Id,selected.Tier,scope)){
    Availability("此商品当前没有可用的金币报价。",Muted);BuyState("不可购买",false);return;
   }
   var live=h.Inspect(quote);var state=ShopPresentation.State(quote,live);
   if(state==PriceState.Stale||(ticket!=null&&live!=null&&live.HasRoom&&live.CanCommit&&live.Delivery!=ticket.Delivery)){gate.Cancel();ticket=null;repeat.interactable=true;price.Value="报价已变更";price.Ink=Bad;priceCoin.enabled=false;Availability("请重新选择，核对价格或送达位置。",Bad);BuyState("需要重新报价",false);return;}
   if(state==PriceState.Unavailable){Availability("直购暂不可用。",Bad);BuyState("不可购买",false);return;}
   if(state==PriceState.Full){
    Availability("库存放不下，脚边没有安全掉落点。",Bad);
    BuyState("空间不足",false);return;
   }
   if(state==PriceState.Short){Availability("金币不足。",Bad);BuyState("金币不足",false);return;}
   if(ticket==null){Availability("请重新选购以确认价格。",Muted);BuyState("未确认当前报价",false);return;}
   bool floor=live.Delivery==DeliveryKind.Floor;
   Availability(floor?"相应栏已满 · 掉在脚边":"可购买 · "+ShopPresentation.Destination(selected.Kind),floor?Gold:Ready);
   BuyState(floor?"购买并掉在脚边":"购买",true);
  }
  void CheckReceipt(){
   if(!Interactive()||!gate.IsLocked)return;
   var r=gate.Reconcile();
   if(r.Result==ResultCode.InDoubt){Status("仍无法核实此笔交易，不会重试扣款。",Bad);return;}
   doubt=false;ResetSelection();Decorate();RefreshPrices();Totals();
   Status(r.Result==ResultCode.Purchased?"已核实上一笔交易成功，没有重复扣款。":"已核实上一笔未成交，无扣款。",Ready);
  }
  void Purchase(){
   if(!Interactive()||selected==null||ticket==null||delivered)return;
   var old=ticket;ticket=null;BuyState("正在核对",false);var result=gate.Buy(old);
   if(result.Result==ResultCode.Purchased){
    delivered=true;string where=result.Delivery==DeliveryKind.Floor?"已掉在脚边":ShopPresentation.Delivered(selected.Kind);
    Availability(where,Ready);BuyState(where,false);repeat.interactable=true;
    Status("「"+selected.Name+"」"+where+"，扣除 "+ShopPresentation.GoldText(quote.Gold)+" 金币。",Ready);
    try{Totals();RefreshPrices();h.NotifyUiAfterConfirmed(selected,result.Delivery);}catch{Status("已确认成交。界面刷新失败，请勿重复购买。",Bad);}
   }else if(result.Result==ResultCode.InDoubt){doubt=true;Availability("上一笔交易待核对。",Bad);BuyState("暂停购买",false);Status("无法确认交易，请用「核对交易」，不要重复扣款。",Bad);Totals();}
   else{Status(h.RecentRefusal??"没有确认成交，请核对报价或剩余位置。",Bad);repeat.interactable=true;QuoteState();}
  }
  void Update(){
   if(!built||closed)return;
   try{
    if(!ScopeOk()){Close();return;}
    if(EscapePressed()){Close();return;}
    // Unity may lose the original pointer-up when it is released outside the slot or window.
    EndInlineIfIdle();
    if(Time.unscaledTime>=due){
     due=Time.unscaledTime+.38f;int fitted=CurrentColumns();
     if(fitted!=columns&&grid.rect.width>=1f){
      int itemIndex=page*columns*2;columns=fitted;page=itemIndex/(columns*2);ResetSelection();ResetReader();Rebuild();
     }
     Totals();RefreshPrices();QuoteState();
    }
    RefreshReaderLayout();
   }catch(Exception e){Debug.LogWarning("[Independent Choice Shop] Update UI: "+e.Message);Close();}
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
  }
  void OnDisable(){if(built||latch!=null)Close();}
  void OnDestroy(){Close();}
 }
}
