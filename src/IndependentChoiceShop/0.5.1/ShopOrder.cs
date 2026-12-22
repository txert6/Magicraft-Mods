using System;
using UnityEngine;
using UnityEngine.UI;
using Magicraft.ChoiceShop.Direct;
namespace Magicraft.ChoiceShop.UnityUI {
 public sealed partial class ShopWindow {
  RectTransform order,orderDialog,quantityControls;
  Reader orderBreakdown;
  Key confirm,minus,plus,maximum,ten;
  ITextRun orderName,orderGrade,unit,total,remaining,orderNote;
  Image orderIcon;
  InputField countBox;
  bool ordering;
  Quote orderQuote;
  DeliveryKind firstDelivery;
  void BuildOrder(){
   order=Shade("确认订单",CancelOrder);
   var dialog=orderDialog=Panel(order,"购买数量",354,141,532,406,Edge,Back,3);
   var stop=dialog.gameObject.AddComponent<Button>();stop.targetGraphic=dialog.GetComponent<Image>();stop.targetGraphic.raycastTarget=true;
   stop.transition=Selectable.Transition.None;stop.navigation=new Navigation{mode=Navigation.Mode.None};
   orderTitle=Label(dialog,"选择数量",23,Gold,26,15,270,43,TextAnchor.MiddleLeft,TextRole.Title);
   Divider(dialog,25,64,482);
   Panel(dialog,"Item",26,81,66,66,Line,Well);
   orderIcon=Art(dialog,"商品",31,86,56,null);
   orderName=Label(dialog,"",20,Ivory,106,79,217,39);
   orderGrade=Label(dialog,"",16,Muted,106,114,253,31);
   unit=Label(dialog,"",17,Gold,327,85,173,53,TextAnchor.MiddleRight,TextRole.CellPrice);
   quantityControls=At(dialog,"数量选择",0,0,532,225);
   Label(quantityControls,"数量",18,Ivory,29,166,80,44);
   minus=ButtonAt(quantityControls,"－",107,166,50,44,()=>Change(-1),21);
   var box=Panel(quantityControls,"数量输入",165,166,108,44,Edge,Well);
   Label(box,"",22,Ivory,5,1,98,42,TextAnchor.MiddleCenter,TextRole.Action);
   var tx=box.GetComponentInChildren<Text>();var target=box.GetComponent<Image>();target.raycastTarget=true;
   countBox=box.gameObject.AddComponent<InputField>();countBox.targetGraphic=target;countBox.textComponent=tx;
   countBox.contentType=InputField.ContentType.IntegerNumber;countBox.characterLimit=2;countBox.onValueChanged.AddListener(_=>{if(ordering)OrderState();});
   countBox.onValidateInput=(s,i,c)=>c>='0'&&c<='9'?c:'\0';
   plus=ButtonAt(quantityControls,"＋",281,166,50,44,()=>Change(1),21);
   ten=ButtonAt(quantityControls,"+10",340,166,66,44,()=>Change(10));
   maximum=ButtonAt(quantityControls,"最大",415,166,89,44,()=>Change(OrderMath.Limit));
   orderBreakdown=MakeReader(dialog,"回收明细",151,78,484);
   Divider(dialog,25,231,482);
   Art(dialog,"Coin",28,253,27,art.Gold);
   total=Label(dialog,"",20,Gold,66,245,220,42,TextAnchor.MiddleLeft,TextRole.CellPrice);
   remaining=Label(dialog,"",16,Muted,286,245,217,42,TextAnchor.MiddleRight);
   orderNote=Label(dialog,"",15,Muted,23,284,486,46,TextAnchor.MiddleCenter,TextRole.Body);
   ButtonAt(dialog,"取消",27,338,177,45,CancelOrder,18);
   confirm=ButtonAt(dialog,"确认购买",219,338,284,45,Purchase,19);confirm.Primary();
   order.gameObject.SetActive(false);
  }
  int Quantity(){if(selling&&selected!=null&&selected.Kind==GoodsKind.Wand)return 1;int count;return int.TryParse(countBox.text,out count)?count:0;}
  void Change(int delta){
   if(!ordering)return;int max=selling?Sales.Maximum(selected.Owned,orderQuote.Gold,h.Wallet().Gold):OrderMath.Max(h.Wallet().Gold,orderQuote.Gold);
   countBox.text=Math.Max(1,Math.Min(max,Quantity()+delta)).ToString();
  }
  void BeginOrder(){
   if(!Interactive()||selected==null||gate.IsLocked||quote==null)return;
   if(selling){
    if(!SaleValid(quote,1)){SaleState();Status("可售数量或价格已变，请重新选择。",Bad);return;}
   }else{
    var live=h.Inspect(quote);
    if(ShopPresentation.State(quote,live)!=PriceState.Ready){QuoteState();Status("请核对最新报价和空位。",Bad);return;}
    firstDelivery=live.Delivery;
   }
   HideTooltip();ordering=true;orderQuote=quote;
   bool bundled=selling&&selected.Kind==GoodsKind.Wand;
   orderTitle.Value=bundled?"确认法杖回收":selling?"选择出售数量":"选择购买数量";
   quantityControls.gameObject.SetActive(!bundled);
   orderBreakdown.Rail.Outer.gameObject.SetActive(bundled);
   if(bundled)orderBreakdown.Show(quote.Disclosure);
   confirm.Text.Value=selling?"确认出售":"确认购买";
   order.gameObject.SetActive(true);order.SetAsLastSibling();
   orderName.Value=selected.Name;SetArt(orderIcon,h.IconFor(selected));
   orderGrade.Value=selling?Sales.Origin(selected)+"  ·  可售 "+selected.Owned+"件":ShopPresentation.Kind(tab)+(tab==GoodsKind.Spell?"   ·   "+ShopPresentation.Tier(selected.Tier):"");
   unit.Value=(selling?"回收价  ":"单价  ")+ShopPresentation.GoldText(quote.Gold);countBox.SetTextWithoutNotify("1");OrderState();
  }
  void CancelOrder(){
   if(!ordering||busy)return;
   ordering=false;order.gameObject.SetActive(false);orderQuote=null;gate.Cancel();QuoteState();
  }
  void OrderState(){
   if(!ordering||busy)return;
   if(selling){SaleOrderState();return;}
   int qty=Quantity();var wallet=h.Wallet();long cost=orderQuote.Gold;
   int max=OrderMath.Max(wallet.Gold,cost);
   bool valid=OrderMath.Valid(wallet.Gold,cost,qty)&&wallet.Known;
   long amount=qty<1||qty>OrderMath.Limit?0:qty*cost;
   total.Value="总价  "+ShopPresentation.GoldText(amount);
   remaining.Value=valid?"余额  "+ShopPresentation.GoldText(wallet.Gold-amount):"持有  "+ShopPresentation.GoldText(wallet.Gold);
   var live=h.Inspect(orderQuote);
   bool ready=ShopPresentation.State(orderQuote,live)==PriceState.Ready&&!gate.IsLocked&&live.Delivery==firstDelivery;
   confirm.Button.interactable=valid&&ready;
   minus.Button.interactable=qty>1;plus.Button.interactable=maximum.Button.interactable=ten.Button.interactable=qty<max;
   orderNote.Ink=valid&&ready?Muted:Bad;
   orderNote.Value=qty<=0?"请输入 1 至 99 的整数":!valid?"金币不足，当前最多可买 "+max+" 件":!ready?"报价或送达位置已变，请取消后重新选择":
      firstDelivery==DeliveryKind.Floor?"栏位已满，商品将掉在脚边。没有安全落点时停止。":
      qty>1?"优先"+ShopPresentation.Destination(tab)+"，放不下的掉在脚边。\n按实际交付件数扣款。":ShopPresentation.Destination(tab);
  }
  // Each confirmed unit takes a new native receipt. Never reuse a token or proceed on a stale quote.
  void Purchase(){
   if(!ordering||busy||!ScopeOk()||selected==null||orderQuote==null||gate.IsLocked)return;
   if(selling){ConfirmSale();return;}
   int qty=Quantity();var w=h.Wallet();var shown=orderQuote;var goods=selected;
   if(!w.Known||!OrderMath.Valid(w.Gold,shown.Gold,qty)||!ShopPresentation.Same(shown,PriceFor(goods))){OrderState();return;}
   busy=true;ordering=false;confirm.Button.interactable=false;
   int completed=0,ground=0;bool hudOK=true;
   try{
    for(int i=0;i<qty;i++){
     if(!ScopeOk()||gate.IsLocked)break;
     var state=h.Inspect(shown);
     if(ShopPresentation.State(shown,state)!=PriceState.Ready||(i==0&&state.Delivery!=firstDelivery))break;
     var ticket=gate.Arm(shown,state.Delivery);if(ticket==null)break;
     var result=gate.Buy(ticket);if(result.Result!=ResultCode.Purchased)break;
     completed++;if(result.Delivery==DeliveryKind.Floor)ground++;
     try{h.NotifyUiAfterConfirmed(goods,result.Delivery);}catch{hudOK=false;break;}
    }
   }catch(Exception e){Debug.LogWarning("[Independent Choice Shop] Checkout stopped: "+e);}
   finally{busy=false;orderQuote=null;gate.Cancel();if(order)order.gameObject.SetActive(false);}
   if(closed)return;
   string receiptText="已购 "+completed+" / "+qty+" 件   ·   扣除 "+ShopPresentation.GoldText(completed*shown.Gold)+" 金币";
   if(ground>0)receiptText+="   ·   "+ground+" 件在脚边";
   if(gate.IsLocked)Status("已核实 "+completed+" 件，另有一笔待核对。已暂停购买。",Bad);
   else if(!hudOK)Status(receiptText+"   ·   界面刷新失败",Bad);
   else if(completed!=qty)Status(receiptText+"   ·   "+(completed==0&&!string.IsNullOrEmpty(h.RecentRefusal)?h.RecentRefusal:"报价或空间变化，剩余未扣款。"),Bad);
   else Status(receiptText,Mint);
   Totals();RefreshPrices();QuoteState();
  }
  void CheckReceipt(){
   if(!Interactive()||!gate.IsLocked)return;
   var r=gate.Reconcile();
   if(r.Result==ResultCode.InDoubt){Status("仍无法核实此笔交易，不会重试扣款。",Bad);return;}
   ResetSelection();Totals();
   Status(r.Result==ResultCode.Purchased?"已核实上一笔交易成功，没有重复扣款。":"已核实上一笔未成交，无扣款。",Mint);
  }
 }
}
