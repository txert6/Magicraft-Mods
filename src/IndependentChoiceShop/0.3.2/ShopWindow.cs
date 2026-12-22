// UGUI host. Only this window buys; cards, previews, filters and page changes never execute transactions.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Magicraft.ChoiceShop.Direct;
namespace Magicraft.ChoiceShop.UnityUI {
 public sealed class ShopWindow:MonoBehaviour {
  IShopViewBindings h; NativeTheme art; IDisposable latch; CheckoutGuard gate; string scope,query="",lastTotals="";
  RectTransform root,panel,grid,paper,footer; GameObject tooltip,before,focusBack; EventSystem openingSystem; CanvasGroup baseGroup;
  ITextRun totals,pageInfo,title,excerpt,buyLabel,notice,category; Image hero; Button buy,info,repeat,prev,next;
  sealed class PriceRow {public Goods Item;public Quote Shown;public Image Coin;public ITextRun Label;}
  List<PriceRow> rows=new List<PriceRow>();
  void RefreshPrices(){foreach(var row in rows){var q=h.QuoteFor(row.Item);bool known=Bound(q,row.Item,scope);row.Coin.enabled=known;row.Label.Value=known?q.Gold.ToString():"待核实";row.Shown=known?q:null;}}
  List<Goods> list=new List<Goods>();List<GameObject> cards=new List<GameObject>();Goods current;Quote quote;Intent ticket;
  GoodsKind tab=GoodsKind.Spell;int page; const int Step=8;float due;bool closed,built,bought,doubt;
  static RectTransform Box(RectTransform p,string name,float x,float y,float X,float Y,Sprite bg=null) {
   var o=new GameObject(name,typeof(RectTransform));var r=(RectTransform)o.transform;r.SetParent(p,false);
   r.anchorMin=new Vector2(x,y);r.anchorMax=new Vector2(X,Y);r.offsetMin=r.offsetMax=Vector2.zero;
   if(bg){var i=o.AddComponent<Image>();i.sprite=bg;i.type=bg.border.sqrMagnitude>0?Image.Type.Sliced:Image.Type.Simple;i.raycastTarget=false;}return r;
  }
  static void Matte(RectTransform r,Color color,float margin){
   var ground=Box(r,"Opaque color layer",0,0,1,1);ground.offsetMin=new Vector2(margin,margin);ground.offsetMax=new Vector2(-margin,-margin);
   var g=ground.gameObject.AddComponent<Image>();g.color=color;g.raycastTarget=false;ground.SetAsFirstSibling();
  }
  ITextRun L(RectTransform p,string v,TextRole role,TextAnchor a,int size,float x,float y,float X,float Y){
   var holder=Box(p,"Label",x,y,X,Y);var l=h.AddText(holder,role,a,size);if(l==null)throw new InvalidOperationException("Native text is unavailable");l.Value=v;return l;
  }
  Button B(RectTransform p,string text,Action action,float x,float y,float X,float Y,out ITextRun label){
   var r=Box(p,text,x,y,X,Y,art.Button);var im=r.GetComponent<Image>();im.raycastTarget=true;
   var b=r.gameObject.AddComponent<Button>();b.targetGraphic=im;b.onClick.AddListener(()=>{if(!closed)action();});label=L(r,text,TextRole.Action,TextAnchor.MiddleCenter,15,.03f,.02f,.97f,.98f);return b;
  }
  public bool IsClosed {get{return closed;}} public bool Open(IShopViewBindings bindings,RectTransform modalRoot){
   if(built||closed||bindings==null||!modalRoot||!bindings.CanShow||bindings.Theme==null||!bindings.Theme.Complete||bindings.SharedGuard==null||string.IsNullOrEmpty(bindings.Scope))return false;
   h=bindings;art=h.Theme;gate=h.SharedGuard;scope=h.Scope;
   try {latch=h.AcquireMenuInput(this);if(latch==null)return false;var es=EventSystem.current;openingSystem=es;if(es)before=es.currentSelectedGameObject;
    root=Box(modalRoot,"Choice shop modal",0,0,1,1);var shade=root.gameObject.AddComponent<Image>();shade.color=new Color(.06f,.04f,.08f,.79f);shade.raycastTarget=true;
    panel=Box(root,"Merchant counter",.035f,.035f,.965f,.965f,art.Window);Matte(panel,new Color(.12f,.082f,.15f,.93f),9);baseGroup=panel.gameObject.AddComponent<CanvasGroup>();
    var head=Box(panel,"Title plate",.025f,.85f,.975f,.97f,art.Header);
    L(head,"魔导货栈",TextRole.Title,TextAnchor.MiddleLeft,30,.035f,.05f,.43f,.95f);
    totals=L(head,"",TextRole.Body,TextAnchor.MiddleRight,17,.41f,.05f,.82f,.95f);ITextRun unused;
    var closeBtn=B(head,"关闭",Close,.85f,.16f,.98f,.84f,out unused);
    var nav=Box(panel,"Shop categories",.035f,.75f,.965f,.84f);
    B(nav,"法术",()=>Switch(GoodsKind.Spell),0,0,.14f,1,out unused);
    B(nav,"法杖",()=>Switch(GoodsKind.Wand),.15f,0,.29f,1,out unused);B(nav,"药水",()=>Switch(GoodsKind.Potion),.30f,0,.44f,1,out unused);
    category=L(nav,"",TextRole.Caption,TextAnchor.MiddleCenter,14,.45f,0,.63f,1);
    h.AddSearch(Box(nav,"Find an item",.65f,.05f,.99f,.95f),Search);
    grid=Box(panel,"Catalog slots",.035f,.20f,.625f,.735f);paper=Box(panel,"Item folio",.645f,.20f,.965f,.735f,art.Detail);Matte(paper,new Color(.16f,.104f,.19f,.88f),8);
    hero=Box(paper,"Original icon",.05f,.68f,.27f,.94f).gameObject.AddComponent<Image>();hero.preserveAspect=true;hero.raycastTarget=false;
    title=L(paper,"",TextRole.Item,TextAnchor.MiddleLeft,20,.29f,.68f,.94f,.94f);excerpt=L(paper,"",TextRole.Body,TextAnchor.UpperLeft,15,.06f,.38f,.94f,.64f);
    info=B(paper,"完整效果",()=>Show(current,EventSystem.current?EventSystem.current.currentSelectedGameObject:null),.06f,.227f,.94f,.36f,out unused);
    buy=B(paper,"请选择",Purchase,.06f,.05f,.94f,.20f,out buyLabel);
    footer=Box(panel,"Ledger",.035f,.04f,.965f,.177f);
    prev=B(footer,"上一页",()=>Page(-1),0,.4f,.14f,.97f,out unused);pageInfo=L(footer,"",TextRole.Caption,TextAnchor.MiddleCenter,14,.14f,.4f,.32f,.97f);
    next=B(footer,"下一页",()=>Page(1),.32f,.4f,.46f,.97f,out unused);repeat=B(footer,"重新选购",()=>{if(current!=null)Pick(current,false);},.73f,.4f,1,.97f,out unused);
    B(footer,"核对交易",CheckReceipt,.50f,.4f,.71f,.97f,out unused);
    notice=L(footer,"左键选择，右键查看效果；只有购买按钮会扣费。",TextRole.Caption,TextAnchor.MiddleLeft,14,0,0,1,.39f);
    built=true;ResetProduct();Rebuild();Totals();if(es)es.SetSelectedGameObject(closeBtn.gameObject);return true;
   }catch{Close();return false;}
  }
  bool ScopeOk(){return built&&!closed&&h.CanShow&&scope==h.Scope;}
  bool Interactive(){return ScopeOk()&&!tooltip;}
  void Totals(){var v=h.WalletAndBag()??"";if(v!=lastTotals){lastTotals=v;totals.Value=v;}}
  void ResetProduct(){gate.Cancel();current=null;quote=null;ticket=null;bought=false;title.Value="请选择商品";excerpt.Value="右键可查看完整效果。";hero.enabled=false;info.interactable=false;repeat.interactable=false;BuyState("请选择",false);}
  void BuyState(string msg,bool on){buyLabel.Value=msg;buy.interactable=on;buy.GetComponent<Image>().sprite=on?art.Button:art.Disabled;}
  void Switch(GoodsKind k){if(!Interactive())return;tab=k;page=0;ResetProduct();Rebuild();}
  void Search(string v){if(!Interactive())return;query=(v??"").Trim();page=0;ResetProduct();Rebuild();}
  void Page(int d){if(!Interactive())return;page+=d;ResetProduct();Rebuild();}
  static bool Exact(Quote q){return q!=null&&q.Exact&&q.Currency==PayKind.Gold&&q.ForSale&&q.Gold>=0&&q.Gold<=9007199254740991L&&(q.Gold>0||q.VerifiedZero);}
  static bool Bound(Quote q,Goods x,string scope){return Exact(q)&&x!=null&&q.ItemId==x.Id&&q.Tier==x.Tier&&q.Kind==x.Kind&&q.Context==scope&&!string.IsNullOrEmpty(q.PricingToken);}
  static bool Same(Quote a,Quote b){return a!=null&&b!=null&&a.SameGoods(b)&&a.Context==b.Context&&a.PricingToken==b.PricingToken&&a.Gold==b.Gold&&a.Currency==b.Currency&&a.Exact==b.Exact&&a.VerifiedZero==b.VerifiedZero&&a.ForSale==b.ForSale;}
  void Rebuild(){
   rows.Clear();
   list.Clear();var all=h.Catalog(tab);if(all!=null)foreach(var x in all)if(x!=null&&x.Id>0&&x.Kind==tab&&(x.Name+" "+x.Group).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)list.Add(x);
   int count=Math.Max(1,(list.Count+Step-1)/Step);page=Mathf.Clamp(page,0,count-1);pageInfo.Value=(page+1)+" / "+count;prev.interactable=page>0;next.interactable=page+1<count;
   category.Value=(tab==GoodsKind.Spell?"法术":tab==GoodsKind.Wand?"法杖":"药水")+" · "+list.Count; if(list.Count==0){notice.Value="没有匹配的商品。";}
   foreach(var g in cards)if(g){g.SetActive(false);Destroy(g);}cards.Clear();
   for(int i=Step*page;i<Math.Min(list.Count,Step*(page+1));i++){
    var x=list[i];int n=i%Step,c=n%4,r=n/4;
    var slot=Box(grid,"Offer "+x.Id,c*.25f+.004f,(1-r)*.5f+.014f,(c+1)*.25f-.004f,(2-r)*.5f-.014f,x.Matches(current)?art.SelectedSlot:art.Slot);
    cards.Add(slot.gameObject);var im=slot.GetComponent<Image>();im.raycastTarget=true;var b=slot.gameObject.AddComponent<ShopCardButton>();b.targetGraphic=im;
    b.onClick.AddListener(()=>Pick(x,true));b.Preview=()=>Show(x,slot.gameObject);
    var rim=h.RarityFrame(x);if(rim)Box(slot,"Native rarity frame",.24f,.48f,.76f,.95f,rim).GetComponent<Image>().preserveAspect=true;var icon=h.IconFor(x);if(icon){var ii=Box(slot,"Game sprite",.27f,.52f,.73f,.92f).gameObject.AddComponent<Image>();ii.sprite=icon;ii.raycastTarget=false;ii.preserveAspect=true;}
    L(slot,x.Name,TextRole.Item,TextAnchor.MiddleCenter,15,.025f,.25f,.975f,.48f);
    var coin=Box(slot,"Gold",.10f,.05f,.28f,.222f,art.Gold).GetComponent<Image>();coin.preserveAspect=true;
    var label=L(slot,"",TextRole.Caption,TextAnchor.MiddleCenter,14,.28f,.03f,.97f,.24f);rows.Add(new PriceRow{Item=x,Coin=coin,Label=label});
   }
   RefreshPrices();
  }
  void Pick(Goods x,bool highlight){
   if(x==null||!Interactive())return;
   var selected=rows.Find(r=>r.Item.Matches(x));var now=h.QuoteFor(x);
   if(selected!=null&&selected.Shown!=null&&!Same(selected.Shown,now)){ResetProduct();RefreshPrices();notice.Value="价格已变化，请看新价后重新选择。";return;}
   gate.Cancel();current=x;bought=false;quote=now;ticket=Bound(quote,x,scope)?gate.Arm(quote):null;
   hero.sprite=h.IconFor(x);hero.enabled=hero.sprite!=null;title.Value=x.Name;var s=h.Description(x)??"";excerpt.Value=s.Length>40?s.Substring(0,40)+"…":(s.Length==0?"暂无可核实说明。":s);
   info.interactable=true;repeat.interactable=false;if(highlight){for(int n=0;n<cards.Count;n++)cards[n].GetComponent<Image>().sprite=list[page*Step+n].Matches(x)?art.SelectedSlot:art.Slot;}
   QuoteState();
  }
  void QuoteState(){
   if(current==null)return;if(bought){BuyState(DeliveredTo(current.Kind),false);return;}if(gate.IsLocked||doubt){BuyState("交易待核对",false);return;}
   if(!Bound(quote,current,scope)){BuyState("当前不可直购",false);return;}
   var live=h.Inspect(quote);if(live==null||!Bound(live.Quote,current,scope)||!Same(quote,live.Quote)){gate.Cancel();ticket=null;repeat.interactable=true;BuyState("报价已变化，重新选择",false);return;}
   if(!live.CanCommit){BuyState("直购尚未接入",false);return;}if(!live.HasRoom){BuyState(current.Kind==GoodsKind.Potion?"药水栏已满":current.Kind==GoodsKind.Wand?"无可用法杖槽":"背包无法排位",false);return;}if(!live.HasFunds){BuyState("金币不足",false);return;}
   BuyState("购买 · "+quote.Gold+" 金币",ticket!=null);
  }
  void CheckReceipt(){
   if(!Interactive())return;if(!gate.IsLocked){notice.Value="没有需要核对的交易。";return;}
   var r=gate.Reconcile();if(r.Result==ResultCode.InDoubt){notice.Value="仍无法核实，未重试扣款。";return;}
   doubt=false;ResetProduct();RefreshPrices();Totals();notice.Value=r.Result==ResultCode.Purchased?"已核实上笔交易成功；没有重复扣款。":"已核实上笔未成交，无扣款。";
  }
  static string DeliveredTo(GoodsKind k){return k==GoodsKind.Spell?"已入背包":k==GoodsKind.Wand?"已入法杖栏":"已入药水栏";} void Purchase(){
   if(!Interactive()||current==null||ticket==null||bought)return;var old=ticket;ticket=null;BuyState("正在核对",false);var result=gate.Buy(old);
   if(result.Result==ResultCode.Purchased){bought=true;string location=DeliveredTo(current.Kind);BuyState(location,false);repeat.interactable=true;notice.Value=current.Name+" "+location+"，扣除 "+quote.Gold+" 金币。";
    try{Totals();h.NotifyUiAfterConfirmed(current);}catch{notice.Value="成交已确认；界面刷新失败，请勿重复购买。";}}
   else if(result.Result==ResultCode.InDoubt){doubt=true;BuyState("交易待核对",false);notice.Value="无法确认这笔交易；不会重复扣款。";}
   else{notice.Value=h.RecentRefusal??"没有确认成交，请核对最新报价或库存。";repeat.interactable=true;QuoteState();}
  }
  void Show(Goods x,GameObject opener){
   if(x==null||!Interactive())return;focusBack=opener;baseGroup.interactable=false;baseGroup.blocksRaycasts=false;
   var box=Box(root,"Original effect",.12f,.12f,.88f,.88f,art.Detail);Matte(box,new Color(.13f,.09f,.17f,.97f),9);tooltip=box.gameObject;box.GetComponent<Image>().raycastTarget=true;
   L(box,x.Name,TextRole.Title,TextAnchor.MiddleLeft,25,.075f,.78f,.92f,.94f);
   var viewport=Box(box,"Scroll viewport",.075f,.24f,.925f,.76f);viewport.gameObject.AddComponent<RectMask2D>();var hit=viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
   var content=Box(viewport,"Text block",0,1,1,1);content.pivot=new Vector2(.5f,1);var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();
   layout.childControlHeight=true;layout.childControlWidth=true;layout.childForceExpandHeight=false;layout.childForceExpandWidth=true;
   var fitter=content.gameObject.AddComponent<ContentSizeFitter>();fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
   var msg=h.Description(x);var t=h.AddText(Box(content,"Description",0,0,1,1),TextRole.Body,TextAnchor.UpperLeft,20);var descriptionText=string.IsNullOrEmpty(msg)?"暂无可核实说明。":msg;t.Value=descriptionText;
   var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=36;Canvas.ForceUpdateCanvases();t.Value=descriptionText;scroll.verticalNormalizedPosition=1f;
   ITextRun unused;var back=B(box,"返回商店",Hide,.27f,.04f,.73f,.18f,out unused);if(EventSystem.current)EventSystem.current.SetSelectedGameObject(back.gameObject);
  }
  void Hide(){if(!tooltip)return;tooltip.SetActive(false);Destroy(tooltip);tooltip=null;baseGroup.interactable=true;baseGroup.blocksRaycasts=true;if(focusBack&&EventSystem.current)EventSystem.current.SetSelectedGameObject(focusBack);}
  void Update(){
   if(!built||closed)return;try{if(!ScopeOk()){Close();return;}if(Input.GetKeyDown(KeyCode.Escape)){if(tooltip)Hide();else Close();return;}
    if(Time.unscaledTime>=due){due=Time.unscaledTime+.35f;Totals();if(!tooltip){RefreshPrices();QuoteState();}}
   }catch{Close();}
  }
  public void Close(){
   if(closed)return;closed=true;
   var activePause=latch;latch=null;
   var closingRoot=root;root=null;
   var es=openingSystem;var prior=before;openingSystem=null;before=null;
   ModalCleanup.Run(
       ()=>{if(gate!=null&&activePause!=null)gate.Cancel();},
       ()=>{if(closingRoot){try{closingRoot.gameObject.SetActive(false);}finally{Destroy(closingRoot.gameObject);}}},
       ()=>{if(es&&EventSystem.current==es){
        var selected=es.currentSelectedGameObject;
        if(!selected||(closingRoot&&selected.transform.IsChildOf(closingRoot))){
         es.SetSelectedGameObject(prior&&prior.activeInHierarchy?prior:null);
        }
       }},
       ()=>{if(activePause!=null)activePause.Dispose();},
       e=>Debug.LogWarning("[Independent Choice Shop] Close cleanup: "+e.Message));
  }
  void OnDisable(){if(built||latch!=null)Close();}
  void OnDestroy(){Close();}
 }
}