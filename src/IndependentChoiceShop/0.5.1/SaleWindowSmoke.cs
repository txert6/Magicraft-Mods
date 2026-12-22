// Exercise the actual production sell/order window handlers. Only Unity rendering and game data are simulated.
using System;
using System.Collections.Generic;
using Magicraft.ChoiceShop.Direct;
using UnityEngine;using UnityEngine.UI;
namespace UnityEngine {
 public class Object {public static implicit operator bool(Object x){return x!=null;}}
 public sealed class GameObject:Object {public bool activeSelf=true;public T AddComponent<T>() where T:new(){return new T();}public void SetActive(bool x){activeSelf=x;}}
 public sealed class RectTransform:Object {public GameObject gameObject=new GameObject();public void SetAsLastSibling(){}public T GetComponent<T>() where T:new(){return new T();}public T GetComponentInChildren<T>() where T:new(){return new T();}}
 public enum TextAnchor {MiddleLeft,MiddleCenter,MiddleRight}public struct Color{} public static class Debug{public static void LogWarning(string msg){}}
}
namespace UnityEngine.UI {
 public class Selectable {public enum Transition{None}}
 public struct Navigation{public enum Mode{None}public Mode mode;}
 public class Image {public bool raycastTarget;}
 public class Text{}
 public class Button {public Image targetGraphic;public bool interactable=true;public Selectable.Transition transition;public Navigation navigation;}
 public class InputField {public class Event{public void AddListener(Action<string> x){}}public Event onValueChanged=new Event();public enum ContentType {IntegerNumber}public ContentType contentType;public int characterLimit;public Image targetGraphic;public Text textComponent;public Func<string,int,char,char> onValidateInput;public string text="";public void SetTextWithoutNotify(string x){text=x;}}
}
namespace Magicraft.ChoiceShop.UnityUI {
 public enum TextRole{Title,Action,CellPrice,Body}
 public class ITextRun {public string Value;public Color Ink;}
 public class Key{public Button Button=new Button();public ITextRun Text=new ITextRun();public void Primary(){}}
 public class Visual {public object Gold;}
 public struct WalletData{public bool Known,Endless;public long Gold;}
 class Host:ISaleBindings{public int sales,totalHeld=5,reads;public GoodsKind kind=GoodsKind.Potion;public string RecentRefusal="";public WalletData state=new WalletData{Known=true,Gold=100};
  public IList<Goods> OwnedItems(GoodsKind k){reads++;return new List<Goods>{NewGood(),new Goods(GoodsKind.Relic,88,1,"relic","test"){Owned=2},null};}
  public Goods NewGood(){return new Goods(kind,30,1,"p","bag"){Owned=totalHeld,WandSlot=1};}
  public WalletData Wallet(){return state;}public object IconFor(Goods g){return null;}
  public void NotifyUiAfterConfirmed(Goods g,DeliveryKind d){}public Live Inspect(Quote q){throw new Exception("sale used buy adapter");}
  public Quote SaleOffer(Goods g){return new Quote("ctx",g.Kind,g.Id,g.Tier,"sell:"+totalHeld,9,PayKind.Gold,true,true,false,g.Kind==GoodsKind.Wand?"杖身 +5\n已装法术 +4\n合计 +9":"");}
  public SaleReceipt Sell(Goods g,Quote q,int qty){sales++;totalHeld-=qty;state.Gold+=qty*9;return new SaleReceipt(qty,qty*9);}
 }
 class FakeGate {public bool IsLocked;public void Cancel(){}public Intent Arm(Quote q,DeliveryKind d){throw new Exception("sale armed buy");}public Outcome Buy(Intent i){throw new Exception("sale triggered buy");}public Outcome Reconcile(){throw new Exception();}}
 public sealed partial class ShopWindow {
  Host h=new Host(); Visual art=new Visual();FakeGate gate=new FakeGate();
  Goods selected;Quote quote;bool closed,busy;RectTransform side;
  GoodsKind tab=GoodsKind.Potion;Shelf shelf=new Shelf();ITextRun availability=new ITextRun();Key buy=new Key();
  static Color Teal,Gold,Ivory,Mint,Muted,Bad,Edge,Back,Line,Well;
  string status;Dictionary<string,Action> actions=new Dictionary<string,Action>();
  class TestHook{internal static int n;}
  bool ScopeOk(){return !closed;}bool Interactive(){return ScopeOk()&&!ordering&&!busy;}Quote PriceFor(Goods x){return h.SaleOffer(x);}
  void Switch(GoodsKind k){tab=k;ReloadOwned();}void BuildSidebar(){}void Totals(){}void RefreshPrices(){}void QuoteState(){}void HideTooltip(){}void ResetSelection(){}
  void Rebuild(bool retain=false){selected=h.NewGood();quote=PriceFor(selected);}
  class Reader {public ReaderRail Rail=new ReaderRail();public string shown;public void Show(string x){shown=x;}}
  class ReaderRail {public RectTransform Outer=new RectTransform();}
  Reader MakeReader(RectTransform p,string name,int y,int ht,int w){return new Reader();}
  void Status(string s,Color c){status=s;}
  RectTransform At(RectTransform p,string n,float x,float y,float w,float height){return new RectTransform();}
  RectTransform Panel(RectTransform p,string n,float x,float y,float w,float ht,Color a,Color b,int z=1){return new RectTransform();}
  Image Plate(RectTransform r,Color c){return new Image();} void Divider(RectTransform p,float x,float y,float w){}
  RectTransform Shade(string s,Action a){return new RectTransform();}
  ITextRun Label(RectTransform p,string t,int font,Color c,float x,float y,float w,float ht,TextAnchor anchor=TextAnchor.MiddleLeft,TextRole role=TextRole.Body){return new ITextRun{Value=t};}
  Key ButtonAt(RectTransform p,string title,float x,float y,float w,float ht,Action a,int font=16){actions[title]=a;return new Key();}
  Image Art(RectTransform p,string name,float x,float y,float size,object sprite){return new Image();}void SetArt(Image i,object sprite){}void Close(){closed=true;}
  static void Check(bool pass,string info){if(!pass)throw new Exception(info);TestHook.n++;}
  public static void Main(){var shop=new ShopWindow();shop.Run();Console.WriteLine("Sell window: "+TestHook.n+" event assertions (actual order/confirm/cancel handlers; no game or save).");}
  void Run(){
   Check(Sales.CategoryCount==3&&Sales.CategoryAt(0)==GoodsKind.Spell&&Sales.CategoryAt(1)==GoodsKind.Wand&&Sales.CategoryAt(2)==GoodsKind.Potion,"only three navigation tabs");
   Check(Sales.VisibleOwned(h,GoodsKind.Relic).Count==0&&h.reads==0,"no relic inventory request");
   Check(Sales.VisibleOwned(h,GoodsKind.Potion).Count==1,"misconfigured seller cannot inject a relic row");
   BuildOrder();Check(!order.gameObject.activeSelf,"dialog initially hidden");SetSelling(true);
   var prior=selected;selected=new Goods(GoodsKind.Relic,88,1,"relic","test"){Owned=2};quote=h.SaleOffer(selected);
   Check(!SaleValid(quote,1),"legacy relic quote cannot open a confirmation");BeginOrder();Check(!ordering&&!order.gameObject.activeSelf&&h.sales==0,"legacy relic cannot enter order dialog");
   selected=prior;quote=PriceFor(prior);
   Check(selling&&selected.Owned==5&&h.sales==0,"enter is read-only");BeginOrder();Check(ordering&&order.gameObject.activeSelf&&confirm.Text.Value=="确认出售","actual order entry");
   Check(orderGrade.Value.Contains("5")&&unit.Value.Contains("9")&&total.Value.Contains("+9")&&remaining.Value.Contains("109"),"initial preview");Change(1);OrderState();Check(total.Value.Contains("+18")&&remaining.Value.Contains("118")&&h.sales==0,"quantity preview without mutation");
   actions["取消"]();Check(!ordering&&!order.gameObject.activeSelf&&h.state.Gold==100&&h.totalHeld==5,"cancel");actions["确认购买"]();Check(h.sales==0,"late click rejected");BeginOrder();Change(1);OrderState();h.state.Gold=101;
   actions["确认购买"]();Check(h.sales==0&&ordering&&remaining.Value.Contains("119"),"changed balance requires refreshed confirmation");
   actions["确认购买"]();Check(!ordering&&h.sales==1&&h.state.Gold==119&&h.totalHeld==3&&status.Contains("+18"),"sale after second confirmation");
   actions["确认购买"]();Check(h.sales==1&&h.state.Gold==119,"double click does not resell");
   h.totalHeld=1;SetSelling(true);Check(selected.Owned==1,"click sell to refresh");BeginOrder();h.totalHeld=0;actions["确认购买"]();Check(h.sales==1&&!confirm.Button.interactable,"stale holdings cannot commit");
   actions["取消"]();h.totalHeld=4;SetSelling(true);BeginOrder();countBox.SetTextWithoutNotify("0");OrderState();Check(!confirm.Button.interactable,"zero disabled");countBox.SetTextWithoutNotify("99");OrderState();Check(!confirm.Button.interactable,"over stock disabled");CancelOrder();SetSelling(false);Check(!selling&&h.sales==1,"return to buy no stray sale");
   h.kind=GoodsKind.Wand;h.totalHeld=1;SetSelling(true);Switch(GoodsKind.Wand);BeginOrder();
   Check(ordering&&!quantityControls.gameObject.activeSelf&&orderBreakdown.Rail.Outer.gameObject.activeSelf,"show breakdown in confirmation instead of wand bulk quantity");
   Check(orderBreakdown.shown.Contains("杖身")&&orderBreakdown.shown.Contains("已装法术")&&orderBreakdown.shown.Contains("合计"),"per-part quote shown");
   countBox.SetTextWithoutNotify("99");Check(Quantity()==1,"one specific wand only");
   CancelOrder();SetSelling(false);h.kind=GoodsKind.Potion;h.totalHeld=1;SetSelling(true);Switch(GoodsKind.Potion);BeginOrder();Check(quantityControls.gameObject.activeSelf&&!orderBreakdown.Rail.Outer.gameObject.activeSelf,"regular quantity still visible for potions");}
 }
}