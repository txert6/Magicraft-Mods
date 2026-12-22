using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Magicraft.ChoiceShop.Direct;
namespace Magicraft.ChoiceShop.UnityUI {
 public sealed partial class ShopWindow {
  static readonly Color Back=RGB(0x211c30),Well=RGB(0x151425),Line=RGB(0x58455a),Edge=RGB(0xae8055),Gold=RGB(0xffd68a),
   Ivory=RGB(0xffeed6),Muted=RGB(0xc1b5ca),Mint=RGB(0x89f4d5),Bad=RGB(0xff9689),Teal=RGB(0x22565b),Dark=RGB(0x32283f);
  static Color RGB(int x){return new Color32((byte)(x>>16),(byte)(x>>8),(byte)x,255);}
  static RectTransform Node(RectTransform p,string name){
   var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;r.SetParent(p,false);return r;
  }
  static RectTransform At(RectTransform p,string name,float x,float y,float w,float ht){
   var r=Node(p,name);r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.sizeDelta=new Vector2(w,ht);r.anchoredPosition=new Vector2(x,-y);return r;
  }
  static RectTransform Full(RectTransform p,string name,float inset=0){
   var r=Node(p,name);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=Vector2.one*inset;r.offsetMax=-r.offsetMin;return r;
  }
  static Image Fill(RectTransform r,Color c,Sprite sprite=null,bool hit=false){
   var i=r.gameObject.AddComponent<Image>();i.sprite=sprite;i.color=c;i.raycastTarget=hit;return i;
  }
  static Image Stripe(RectTransform p,float x,float y,float w,float ht,Color c){
   return Fill(At(p,"Inlay",x,y,w,ht),c);
  }
  static Image Art(RectTransform p,string name,float x,float y,float size,Sprite s){
   var rect=At(p,name,x,y,size,size);
   var i=Fill(rect,Color.white,s);i.preserveAspect=true;i.enabled=s;return i;
  }
  static void SetArt(Image image,Sprite s){image.sprite=s;image.enabled=s;}
  static void Diamond(RectTransform p,float x,float y,float size,Color c){
   var r=At(p,"Lozenge",x,y,size,size);r.pivot=Vector2.one*.5f;r.localRotation=Quaternion.Euler(0,0,45);
   Fill(r,c);
  }
  static void Divider(RectTransform p,float x,float y,float w){
   Stripe(p,x,y,w,1,Line);Diamond(p,x+w/2,y,10,Back);Diamond(p,x+w/2,y,6,Edge);
   Diamond(p,x+w/2-12,y,3,Edge);Diamond(p,x+w/2+12,y,3,Edge);
  }
  // An eight-sided brass rim, inlaid corners and a recessed inner plate.
  Sprite bevel;
  Texture2D trim;
  void MakeTrim(){
   trim=new Texture2D(32,32,TextureFormat.RGBA32,false);trim.filterMode=FilterMode.Point;trim.wrapMode=TextureWrapMode.Clamp;
   var pix=new Color32[1024];
   for(int y=0;y<32;y++)for(int x=0;x<32;x++){
    int dx=Math.Min(x,31-x),dy=Math.Min(y,31-y);
    if(dx+dy>=6)pix[32*y+x]=new Color32(255,255,255,255);
   }
   trim.SetPixels32(pix);trim.Apply(false,true);
   bevel=Sprite.Create(trim,new Rect(0,0,32,32),Vector2.one*.5f,100f,0,SpriteMeshType.FullRect,new Vector4(9,9,9,9));
  }
  Image Plate(RectTransform r,Color color,bool hit=false){
   var img=Fill(r,color,bevel,hit);img.type=Image.Type.Sliced;return img;
  }
  RectTransform Panel(RectTransform p,string name,float x,float y,float w,float ht,Color rim,Color inner,float border=2){
   var box=At(p,name,x,y,w,ht);Plate(box,rim);Plate(Full(box,"Enamel",border),inner);return box;
  }
  ITextRun Label(RectTransform p,string text,int size,Color color,float x,float y,float w,float ht,
        TextAnchor align=TextAnchor.MiddleLeft,TextRole role=TextRole.CellTitle){
   var label=h.AddText(At(p,"Text",x,y,w,ht),role,align,size);label.Ink=color;label.Value=text;return label;
  }
  static ColorBlock Tint(){
   var c=ColorBlock.defaultColorBlock;c.highlightedColor=new Color(1.35f,1.35f,1.35f);
   c.selectedColor=Color.white;c.pressedColor=new Color(.72f,.8f,.85f);c.disabledColor=new Color(.65f,.65f,.7f,.62f);c.fadeDuration=.08f;return c;
  }
  static void Bind(Button b,Image target,Action onClick){
   b.targetGraphic=target;b.colors=Tint();b.navigation=new Navigation{mode=Navigation.Mode.None};
   b.onClick.AddListener(()=>{if(b&&b.isActiveAndEnabled&&b.IsInteractable())onClick();});
  }
  sealed class Key {
   internal Button Button;internal Image Edge,Face;internal ITextRun Text;
   internal RectTransform Rect{get{return (RectTransform)Button.transform;}}
   internal void Light(bool on){
    Edge.color=on?Mint:Line;Face.color=on?Teal:Dark;Text.Ink=on?Mint:Ivory;
   }
   internal void Primary(){Edge.color=Gold;Face.color=RGB(0x865028);Text.Ink=RGB(0xffefbc);}
  }
  Key ButtonAt(RectTransform p,string title,float x,float y,float w,float ht,Action onClick,int size=17){
   var rect=At(p,title,x,y,w,ht);var key=new Key();
   key.Edge=Plate(rect,Line,true);key.Face=Plate(Full(rect,"Face",2),Dark);
   key.Button=rect.gameObject.AddComponent<Button>();Bind(key.Button,key.Face,()=>{if(!closed&&!busy)onClick();});
   key.Text=Label(rect,title,size,Ivory,2,0,w-4,ht,TextAnchor.MiddleCenter,TextRole.Action);return key;
  }
  sealed class Rail {
   internal RectTransform Outer,Content;internal ScrollRect Scroll;
   internal void Resize(float ht){
    Content.sizeDelta=new Vector2(0,Mathf.Max(Outer.rect.height,ht));
    Content.anchoredPosition=Vector2.zero;Scroll.StopMovement();
   }
  }
  Rail ScrollAt(RectTransform p,string name,float x,float y,float w,float ht){
   var outer=At(p,name,x,y,w,ht);var vp=At(outer,"Viewport",0,0,w-14,ht);
   vp.gameObject.AddComponent<RectMask2D>();Fill(vp,Color.clear,null,true);
   var content=Node(vp,"Choices");content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(0,1);content.sizeDelta=Vector2.zero;
   var scroll=outer.gameObject.AddComponent<ScrollRect>();scroll.viewport=vp;scroll.content=content;scroll.horizontal=false;
   scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=45;scroll.inertia=false;
   var track=At(outer,"Track",w-9,0,9,ht);Fill(track,Dark,null,true);
   var bar=track.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;bar.navigation=new Navigation{mode=Navigation.Mode.None};
   var handle=Full(Full(track,"Groove",1),"Handle");bar.handleRect=handle;bar.targetGraphic=Fill(handle,Edge,null,true);
   scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
   return new Rail{Outer=outer,Content=content,Scroll=scroll};
  }
  sealed class Reader {
   internal Rail Rail;internal ITextRun Body;
   internal void Show(string text){
    Rail.Outer.gameObject.SetActive(true);Body.Value=text;Body.Reflow();
    LayoutRebuilder.ForceRebuildLayoutImmediate(Rail.Content);Rail.Content.anchoredPosition=Vector2.zero;Rail.Scroll.StopMovement();
   }
  }
  Reader MakeReader(RectTransform p,string name,int y,int ht,int width=286){
   var rail=ScrollAt(p,name,19,y,width,ht);var content=rail.Content;
   var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.childControlHeight=layout.childControlWidth=true;
   layout.childForceExpandHeight=false;layout.childForceExpandWidth=true;layout.padding=new RectOffset(2,3,1,4);
   var fit=content.gameObject.AddComponent<ContentSizeFitter>();fit.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
   var body=h.AddText(Full(content,"Description"),TextRole.Body,TextAnchor.UpperLeft,16);body.Ink=Ivory;
   return new Reader{Rail=rail,Body=body};
  }
  void Fit(){
   var r=root.rect;float extra=drawer?SideShift:0f;
   float scale=ShopPresentation.FitWithSidebar(r.width,r.height,extra);
   if(scale>.001f){
    panel.localScale=Vector3.one*scale;panel.anchoredPosition=new Vector2(-extra*scale*.5f,0);
    if(order){order.offsetMax=new Vector2(extra,0);orderDialog.anchoredPosition=new Vector2(354+extra*.5f,-141);}
   }
  }
  void CreateLayout(){
   MakeTrim();
   panel=Panel(root,"魔导货栈",0,0,1240,688,Edge,Back,3);panel.anchorMin=panel.anchorMax=panel.pivot=Vector2.one*.5f;panel.anchoredPosition=Vector2.zero;Fit();
   Plate(Full(panel,"Filigree",7),Line);Plate(Full(panel,"Interior",8),Back);
   Plate(At(panel,"Head",10,10,1220,67),RGB(0x30273f));
   Stripe(panel,10,77,1220,2,Edge);
   foreach(float x in new float[]{10,1230})foreach(float y in new float[]{10,678}){
    Diamond(panel,x,y,12,Edge);Diamond(panel,x,y,7,Back);Diamond(panel,x,y,3,Mint);
   }
   Diamond(panel,51,44,31,Edge);Diamond(panel,51,44,27,Well);
   Diamond(panel,51,44,16,Teal);Diamond(panel,51,44,9,Mint);Diamond(panel,51,44,4,Ivory);
   Label(panel,"魔导货栈",29,Gold,79,15,138,55,TextAnchor.MiddleLeft,TextRole.Title);
   buyingTab=ButtonAt(panel,"购买模式",224,22,84,43,()=>SetSelling(false),18);buyingTab.Text.Value="购买";
   sellingTab=ButtonAt(panel,"出售",312,22,84,43,()=>SetSelling(true),18);
   sellingTab.Button.interactable=h is ISaleBindings;
   Stripe(panel,411,27,1,33,Edge);
   for(int i=0;i<tabs.Length;i++){
    var kind=Sales.CategoryAt(i);
    tabs[i]=ButtonAt(panel,ShopPresentation.Kind(kind),427+98*i,22,91,43,()=>Switch(kind),20);
   }
   mode=Label(panel,"",15,Muted,818,20,112,48,TextAnchor.MiddleRight);
   Panel(panel,"Purse",947,22,161,43,Line,Well);
   Art(panel,"Coin",960,30,27,art.Gold);
   walletGold=Label(panel,"",18,Gold,995,22,104,43,TextAnchor.MiddleLeft,TextRole.CellPrice);
   ButtonAt(panel,"关闭",1126,22,90,43,()=>{if(Interactive())Close();});
   left=Panel(panel,"商品详情",24,98,322,524,Edge,Well);
   var shelfBack=Panel(panel,"货架",362,151,853,424,Line,Well);
   grid=At(shelfBack,"平铺商品",6,2,840,420);
   found=Label(panel,"",18,Gold,367,91,360,48);
   filter=ButtonAt(panel,"筛选",747,95,107,40,ToggleFilters);
   clear=ButtonAt(panel,"清空",862,95,74,40,ClearAll,16);
   Panel(panel,"Find",948,94,266,42,Line,Well);
   var searchHost=At(panel,"搜索",951,97,260,36);h.AddSearch(searchHost,Search);search=searchHost.GetComponent<InputField>();
   hint=Label(panel,"",16,Muted,366,581,512,45);
   prev=ButtonAt(panel,"上一页",913,585,92,37,()=>Turn(-1),16);
   pageInfo=Label(panel,"",17,Gold,1008,583,108,41,TextAnchor.MiddleCenter);
   next=ButtonAt(panel,"下一页",1121,585,92,37,()=>Turn(1),16);
   Divider(panel,26,634,1188);
   notice=Label(panel,"",16,Mint,31,640,759,34);
   spaces=Label(panel,"",15,Muted,793,640,409,34,TextAnchor.MiddleRight);
   BuildDetails();BuildOrder();BuildTooltip();
  }
  void BuildDetails(){
   idle=At(left,"未选择",0,0,322,524);
   Divider(idle,45,82,232);
   // The same original counter drawing appears on the empty ledger and in the room.
   emblem=CounterArt.Make(false,out emblemPixels);
   var ball=CounterArt.Make(true,out ballPixels);orbEmblem=ball;
   Art(idle,"Pedestal",81,96,160,emblem);Art(idle,"Orb",81,96,160,ball);
   idleTitle=Label(idle,"挑选商品",24,Gold,6,266,310,42,TextAnchor.MiddleCenter,TextRole.Title);
   Divider(idle,52,323,218);
   Label(idle,"悬停查看效果\n左键选中商品",17,Muted,8,340,306,70,TextAnchor.MiddleCenter,TextRole.Body);
   idleAction=Label(idle,"点购买后选择数量",16,Mint,8,419,306,40,TextAnchor.MiddleCenter);
   details=At(left,"已选择",0,0,322,524);
   Panel(details,"Icon socket",18,17,73,73,Line,Dark);
   selectedIcon=Art(details,"当前图标",23,22,63,null);
   selectionName=Label(details,"",21,Gold,102,15,201,43);
   selectionType=Label(details,"",15,Muted,102,55,201,30);
   Divider(details,19,101,284);
   tierRail=ScrollAt(details,"等级与价格",15,115,292,175);
   reader=MakeReader(details,"商品说明",309,94);
   longReader=MakeReader(details,"属性",119,284);
   tierDivider=At(details,"等级分隔",19,298,284,3);Divider(tierDivider,0,0,284);
   Divider(details,19,414,284);
   Art(details,"Price",21,429,24,art.Gold);
   price=Label(details,"",18,Gold,51,421,125,39,TextAnchor.MiddleLeft,TextRole.CellPrice);
   availability=Label(details,"",15,Muted,177,421,124,39,TextAnchor.MiddleRight);
   buy=ButtonAt(details,"购买",18,463,286,43,BeginOrder,19);buy.Primary();
   receipt=ButtonAt(panel,"核对交易",1082,640,131,33,CheckReceipt,16);
  }
 }
}
