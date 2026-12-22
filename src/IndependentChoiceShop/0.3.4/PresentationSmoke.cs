using System;
using Magicraft.ChoiceShop.Direct;
using Magicraft.ChoiceShop.UnityUI;
static class PresentationSmoke {
 static int assertions;
 static void Pass(bool value,string test){assertions++;if(!value){Console.Error.WriteLine("FAILED: "+test);Environment.Exit(1);}}
 static Quote Q(long money=17,int id=411,int level=5,GoodsKind k=GoodsKind.Spell,string where="A",string key="v1",
    PayKind pay=PayKind.Gold,bool offered=true,bool exact=true,bool zero=false){
  return new Quote(where,k,id,level,key,money,pay,offered,exact,zero);
 }
 static void TestPress(){
  var a=new object();var b=new object();var p=new PointerPreviewLatch<object>();
  Pass(!p.Active&&!p.End(a)&&!p.Cancel(),"idle has no preview");p.Begin(a);
  Pass(p.Active&&!p.ReleaseIfIdle(true),"preview survives a held physical press");
  Pass(!p.End(b)&&p.Active,"unrelated pointer-up cannot hide another slot");
  Pass(p.End(a)&&!p.Active,"release over own slot hides preview");
  p.Begin(a);Pass(p.ReleaseIfIdle(false)&&!p.Active,"physical release outside slot clears preview");
  p.Begin(a);p.Begin(b);Pass(p.Active&&!p.End(a)&&p.End(b),"new preview cannot be canceled by old press");
  p.Begin(a);Pass(p.Cancel()&&!p.End(a)&&!p.Active,"focus loss navigation and window disposal cancel old press");
  p.Begin(null);Pass(!p.Active,"missing slot cannot trigger a preview");
  p.Begin(b);Pass(!p.ReleaseIfIdle(true)&&p.End(b)&&!p.ReleaseIfIdle(false),"right-up plus polling is idempotent");
 }
 static void TestQuotes(){
  var q=Q();var identical=Q();
  Pass(ShopPresentation.Bound(q,GoodsKind.Spell,411,5,"A"),"same exact native scope and tier");
  Pass(!ShopPresentation.Bound(Q(18,411,6),GoodsKind.Spell,411,5,"A"),"wrong level cannot be selected");
  Pass(!ShopPresentation.Bound(Q(17,412),GoodsKind.Spell,411,5,"A"),"wrong item cannot be armed in UI");
  Pass(!ShopPresentation.Bound(Q(17,411,5,GoodsKind.Wand),GoodsKind.Spell,411,5,"A"),"cross category quote refused");
  Pass(!ShopPresentation.Bound(Q(key:""),GoodsKind.Spell,411,5,"A"),"no quote token");
  Pass(!ShopPresentation.Bound(Q(where:"B"),GoodsKind.Spell,411,5,"A"),"previous room quote");
  Pass(!ShopPresentation.Bound(Q(pay:PayKind.Other),GoodsKind.Spell,411,5,"A"),"not gold");
  Pass(!ShopPresentation.Bound(Q(offered:false),GoodsKind.Spell,411,5,"A"),"not for sale");
  Pass(!ShopPresentation.Bound(Q(exact:false),GoodsKind.Spell,411,5,"A"),"inexact quote");
  Pass(!ShopPresentation.Bound(Q(-1),GoodsKind.Spell,411,5,"A"),"negative quote");
  Pass(!ShopPresentation.Bound(Q(0),GoodsKind.Spell,411,5,"A"),"nonverified zero");
  Pass(ShopPresentation.Bound(Q(0,zero:true),GoodsKind.Spell,411,5,"A"),"verified zero preserved at interface");
  Pass(!ShopPresentation.Bound(Q(9007199254740992L),GoodsKind.Spell,411,5,"A"),"out of range");
  Pass(ShopPresentation.Selectable(q,identical,true),"visible exact quote selects");
  Pass(!ShopPresentation.Selectable(q,Q(19),true),"changed gold must be displayed before selection");
  Pass(!ShopPresentation.Selectable(q,Q(key:"v2"),true),"changed edition token needs reselect");
  Pass(!ShopPresentation.Selectable(q,null,false),"unavailable quote cannot reuse displayed price");
  Pass(ShopPresentation.Selectable(null,null,false),"a preview-only item may be highlighted without purchase");
  Pass(!ShopPresentation.Selectable(null,q,true),"cannot select unseen newly available price");
  Pass(ShopPresentation.State(q,null)==PriceState.Stale,"missing live quote");
  Pass(ShopPresentation.State(q,new Live(Q(where:"B"),true,true,true))==PriceState.Stale,"stale context wins");
  Pass(ShopPresentation.State(q,new Live(identical,true,true,false))==PriceState.Unavailable,"no direct route");
  Pass(ShopPresentation.State(q,new Live(identical,false,true,true))==PriceState.Full,"inventory blocked");
  Pass(ShopPresentation.State(q,new Live(identical,true,false,true))==PriceState.Short,"gold blocked");
  Pass(ShopPresentation.State(q,new Live(identical,true,true,true))==PriceState.Ready,"all gates support an armed action");
 }
 static int CountForResolution(int width,int height){
  double scaler=Math.Pow(width/1280d,.46)*Math.Pow(height/720d,.54);
  var scaledW=width/scaler;var scaledH=height/scaler;
  return ShopPresentation.Columns((float)(scaledW*.924*.948*.683),(float)(scaledH*.916*.943*.622*.449));
 }
 static void TestGrid(){
  Pass(CountForResolution(1280,720)==5,"coordinate layout 720p");
  Pass(CountForResolution(1920,1080)==5,"coordinate layout 1080p");
  Pass(CountForResolution(3440,1440)==5,"coordinate layout 21:9");
  Pass(CountForResolution(1024,768)>=4,"coordinate layout 4:3");
  Pass(ShopPresentation.Columns(340f,110f)==3,"narrow fallback");
  Pass(ShopPresentation.Columns(529f,180f)==4,"four columns at a medium width");
  Pass(ShopPresentation.Columns(680f,140f)==4,"four columns at a medium height");
  Pass(ShopPresentation.Columns(730f,165f)==5,"five columns when room permits");
  Pass(ShopPresentation.Pages(0,10)==1&&ShopPresentation.Pages(10,10)==1&&ShopPresentation.Pages(11,10)==2,"empty, exact, spill pages");
  Pass(ShopPresentation.Pages(Int32.MaxValue,10)==214748365,"paginate without integer overflow");
  Pass(ShopPresentation.Page(-1,2)==0&&ShopPresentation.Page(9,2)==1,"lower and upper scroll bounds");
  Pass(ShopPresentation.Matches("火球","法术 #411 5级","火球")&&ShopPresentation.Matches("","SPELL #411","#411"),"localized and id search");
  Pass(ShopPresentation.Matches("火球",null,"   ")&&!ShopPresentation.Matches("火球","法术 #411","冰枪"),"empty query and miss");
  Pass(ShopPresentation.GoldText(1329)=="1,329","currency digits readable");
  Pass(ShopPresentation.Tier(6)=="6级"&&ShopPresentation.Tier(25)=="25级","literal tiers do not coerce endless ranks");
  Pass(ShopPresentation.Capacity(-1)=="—"&&ShopPresentation.Capacity(0)=="0","unknown != full");
  Pass(ShopPresentation.Delivered(GoodsKind.Wand)!=(ShopPresentation.Delivered(GoodsKind.Potion)),"category specific receipt");
 }
 static void Main(){TestPress();TestQuotes();TestGrid();Console.WriteLine("Presentation: {0} assertions passed",assertions);}
}
