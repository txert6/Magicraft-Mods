// Exercise the compiled hover and filter handlers without Unity, any game state, or a real purchase.
using System;
using System.Collections.Generic;
using Magicraft.ChoiceShop.Direct;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace UnityEngine {
 public class Object {public static implicit operator bool(Object a){return a!=null;}}
 public class MonoBehaviour:Object {public bool isActiveAndEnabled=true;}
 public class CanvasGroup {public bool interactable=true,blocksRaycasts=true;}
 public struct Vector2 {public float x,y;public static Vector2 zero;public Vector2(float x,float y){this.x=x;this.y=y;}}
 public class Rect {public float xMin=0,yMax=0,width,height;}
 public enum TextAnchor {MiddleLeft,MiddleRight,MiddleCenter}
 public class GameObject {
  public bool activeSelf=true;
  Dictionary<Type,object> components=new Dictionary<Type,object>();
  public T AddComponent<T>()where T:new(){var c=new T();components[typeof(T)]=c;return c;}
  public T GetComponent<T>()where T:new(){return components.ContainsKey(typeof(T))?(T)components[typeof(T)]:AddComponent<T>();}
  public void SetActive(bool active){activeSelf=active;}
 }
 public class RectTransform:Object {
  public Rect rect=new Rect();public GameObject gameObject=new GameObject();
  public enum Axis{Vertical}
  public Vector2 anchorMin,anchorMax,pivot,sizeDelta,anchoredPosition;
  public void SetAsLastSibling(){}
  public void SetSizeWithCurrentAnchors(Axis a,float h){rect.height=h;}
  public T GetComponent<T>()where T:new(){return gameObject.GetComponent<T>();}
  public T[] GetComponentsInChildren<T>(bool all){return new T[0];}
 }
 public static class RectTransformUtility {
  public static bool ScreenPointToLocalPointInRectangle(RectTransform p,Vector2 v,object cam,out Vector2 pos){pos=new Vector2(v.x,-v.y);return true;}
 }
 public static class Mathf {
  public static float Ceil(float x){return (float)Math.Ceiling(x);}
  public static float Clamp(float x,float lo,float hi){return Math.Min(hi,Math.Max(lo,x));}
  public static float Round(float x){return (float)Math.Round(x);}
 }
 public static class Debug {public static void LogWarning(string s){throw new Exception(s);}}
 public struct Color {public Color(float r,float g,float b,float a){}}
}
namespace UnityEngine.EventSystems {
 public class PointerEventData {public Vector2 position;}
 public interface IPointerMoveHandler {void OnPointerMove(PointerEventData e);}
 public interface IPointerEnterHandler {void OnPointerEnter(PointerEventData e);}
 public interface IPointerExitHandler {void OnPointerExit(PointerEventData e);}
 public interface IScrollHandler {void OnScroll(PointerEventData e);}
}
namespace UnityEngine.UI {
 public class Graphic:Object {public bool raycastTarget;public Color color;}
 public class Image:Graphic {public bool enabled;}
 public class Selectable {
  public bool IsActive(){return true;}public bool interactable=true;
  public enum Transition {None}
  public Transition transition;
 }
 public class Button:Selectable {}
}
namespace Magicraft.ChoiceShop.UnityUI {
 class ITextRun {public string Value;public Color Ink;}
 enum TextRole {Action,CellPrice,Title}
 public sealed partial class ShopWindow {
  class Cell{public Image Frame=new Image();public bool Over;}
  class Reader {
   public Rail Rail=new Rail();public string text;
   public void Show(string s){text=s;Rail.Content.rect.height=s.Length>100?630:46;}
  }
  class Rail {
   public RectTransform Outer=new RectTransform(),Content=new RectTransform();
   public ScrollRect Scroll=new ScrollRect();
   public void Resize(float h){Content.rect.height=h;}
  }
  class ScrollRect {
   public RectTransform viewport=new RectTransform(),verticalScrollbar=new RectTransform();
   public int Scrolls;public void OnScroll(PointerEventData e){Scrolls++;}
  }
  class Key {public Button Button=new Button();public Image Edge=new Image(),Face=new Image();public ITextRun Text=new ITextRun();public bool Lit;public void Light(bool on){Lit=on;}}
  class View {
   public object Gold=new object();public bool Endless=false;public View Wallet(){return this;}
   public object IconFor(Goods x){return x;}
   public string Description(Goods x){return x.Name+x.Tier+(x.Kind==GoodsKind.Wand?new string('x',160):"");}
  }
  View h=new View(),art=new View();
  RectTransform panel=new RectTransform();
  Color Gold,Mint,Line,Back,Edge,Well,Dark,Bad,Muted;
  ITextRun hint=new ITextRun();bool closed=false,built=true,ordering;
  Goods selected;Quote quote;
  GoodsKind tab=GoodsKind.Spell;
  int page,rebuilds;string query="";
  Shelf shelf=new Shelf();Key filter=new Key();
  void Erase(RectTransform r){r.gameObject.SetActive(false);}
  bool Interactive(){return !closed&&!ordering;}
  void Paint(Cell c){}void Hint(Cell c){}
  RectTransform Panel(RectTransform p,string n,int x,int y,int w,int height,Color c,Color d,int border=2){
   var r=new RectTransform();r.rect.width=w;r.rect.height=height;return r;
  }
  RectTransform At(RectTransform p,string n,int x,int y,int w,int height){return new RectTransform();}
  void Plate(RectTransform r,Color c){}void Divider(RectTransform p,int x,int y,int w){}
  void Stripe(RectTransform p,int x,int y,int w,int h,Color c){}
  Image Art(RectTransform p,string name,int x,int y,int w,object icon){return new Image();}
  void SetArt(Image i,object o){}
  ITextRun Label(RectTransform p,string n,int sz,Color c,int x,int y,int w,int h,TextAnchor a=TextAnchor.MiddleLeft,TextRole role=TextRole.CellPrice){return new ITextRun();}
  Reader MakeReader(RectTransform r,string n,int y,int h,int w){return new Reader();}
  RectTransform Node(RectTransform p,string s){return new RectTransform();}
  Quote PriceFor(Goods x){return new Quote("test",x.Kind,x.Id,x.Tier,"price",42*x.Tier,PayKind.Gold,true,true);}
  Color RGB(int n){return new Color();}
  RectTransform Full(RectTransform p,string n,int inset=0){return new RectTransform();}
  Image Fill(RectTransform r,Color c,object o,bool on){return new Image();}
  void Bind(Button b,Image i,Action a){}
  Key ButtonAt(RectTransform p,string n,int x,int y,int w,int height,Action a,int size=15){return new Key();}
  Rail ScrollAt(RectTransform p,string n,int x,int y,int w,int height){return new Rail();}
  void Fit(){}
  void Rebuild(bool retain){rebuilds++;shelf.Apply(query);RefreshSidebar();}
  static void Ensure(bool ok,string reason){if(!ok)throw new Exception(reason);}
  void Run(){
   panel.rect.width=1240;panel.rect.height=688;BuildTooltip();
   Ensure(!tip.gameObject.activeSelf&&!tip.GetComponent<CanvasGroup>().blocksRaycasts,"starts hidden and passes clicks");
   selected=new Goods(GoodsKind.Spell,4113,3,"火球","",411);quote=PriceFor(selected);
   var original=selected;var originalQuote=quote;
   var wand=new Goods(GoodsKind.Wand,21,1,"水晶杖","");
   var potion=new Goods(GoodsKind.Potion,1,1,"圣水","");
   var rank=new Goods(GoodsKind.Spell,4115,5,"火球","",411);
   var r1=new RectTransform();var r2=new RectTransform();var r3=new RectTransform();
   HookHover(r1,wand,new Cell());HookHover(r2,potion,new Cell());HookHover(r3,rank);
   var a=r1.GetComponent<ShopHover>();var b=r2.GetComponent<ShopHover>();var c=r3.GetComponent<ShopHover>();
   var e=new PointerEventData{position=new Vector2(511,276)};
   a.OnPointerEnter(e);
   Ensure(tip.gameObject.activeSelf&&previewItem==wand&&tipReader.text.StartsWith("水晶杖")&&tipCost.Value=="42","hover wand without button");
   Ensure(tip.anchoredPosition.x>511&&tip.rect.height==569,"right-hand capped tooltip");
   r1.GetComponent<ShopCardButton>().OnScroll(e);
   Ensure(tipReader.Rail.Scroll.Scrolls==1,"shelf wheel scrolls long effect");
   e.position=new Vector2(1210,550);a.OnPointerMove(e);
   Ensure(tip.anchoredPosition.x+tip.rect.width<1210,"tooltip follows and flips");
   b.OnPointerEnter(e);a.OnPointerExit(e);
   Ensure(tip.gameObject.activeSelf&&previewItem==potion&&tipReader.text=="圣水1","newer preview survives stale exit");
   b.OnPointerExit(e);Ensure(!tip.gameObject.activeSelf&&previewItem==null,"hide on leave");
   c.OnPointerEnter(e);Ensure(tipReader.text=="火球5"&&tipCost.Value=="210","rank-specific tooltip");
   Ensure(selected==original&&quote==originalQuote&&selected.Tier==3,"preview never replaces order");
   OnApplicationFocus(false);Ensure(!tip.gameObject.activeSelf,"lost focus clears preview");
   c.OnPointerExit(e);ordering=true;a.OnPointerEnter(e);Ensure(!tip.gameObject.activeSelf,"no hover during confirmation");a.OnPointerExit(e);ordering=false;
   var attack=selected.Tagged("用途","攻击");var passive=new Goods(GoodsKind.Spell,2111,1,"增益","",211).Tagged("用途","被动");
   shelf.Load(new[]{attack,passive});Ensure(!drawer&&shelf.Visible.Count==2,"flat initial view");
   ToggleFilters();var tag=attack.Tags[0];page=1;ToggleTag(tag);
   Ensure(page==0&&drawer&&rebuilds==1&&shelf.Visible.Count==1&&chips[tag].Lit,"immediate filter without closing sidebar");
   ToggleTag(tag);Ensure(drawer&&rebuilds==2&&shelf.Visible.Count==2,"toggle off shows all");
   ToggleTag(tag);ToggleFilters();Ensure(!drawer&&shelf.Visible.Count==1,"collapse keeps results");
   ToggleFilters();ClearTags();Ensure(drawer&&shelf.Visible.Count==2,"reset in place");
   Console.WriteLine("Hover simulation passed: independent wand, potion and exact rank, pointer, scrolling, cancellation and live sidebar.");
  }
  public static void Main(){new ShopWindow().Run();}
 }
}
