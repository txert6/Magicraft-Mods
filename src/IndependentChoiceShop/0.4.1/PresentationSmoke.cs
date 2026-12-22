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
 static void TestGrid(){
  foreach(int[] dims in new int[][]{new[]{1280,720},new[]{1920,1080},new[]{3440,1440},new[]{1024,768},new[]{3840,2160}}){
   double scaler=Math.Pow(dims[0]/1280d,.46)*Math.Pow(dims[1]/720d,.54);
   float w=(float)(dims[0]/scaler),h=(float)(dims[1]/scaler);
   float scale=ShopPresentation.Scale(w,h);
   Pass(1240*scale<=w&&688*scale<=h&&scale>0,"panel fits "+dims[0]);
  }
  Pass(ShopPresentation.Columns==10&&ShopPresentation.Rows==5&&ShopPresentation.PageSize==50,"ten by five");
  Pass(ShopPresentation.Pages(50,50)==1&&ShopPresentation.Pages(51,50)==2,"fifty families per page");
  var goods=new System.Collections.Generic.List<Goods>();
  for(int i=0;i<53;i++)for(int j=5;j>0;j--)goods.Add(new Goods(GoodsKind.Spell,(i+121)*10+j,j,"同名测试","编号 "+((i+121)*10+j),i+121).Tagged("用途",i%2==0?"攻击":"辅助",i%2));
  var s=new Shelf();s.Load(goods);
  Pass(s.All.Count==53&&s.Visible.Count==53&&s.Chosen.Count==0,"flat initial state");
  for(int i=0;i<53;i++){
   Pass(s.Visible[i].First.Tier==1&&s.Visible[i].First.Family==i+121,"first-level cover, preserve first appearance");
   for(int j=0;j<5;j++)Pass(s.Visible[i].Ranks[j].Tier==j+1,"available tiers sorted");
  }
  s.Apply("1215");Pass(s.Visible.Count==1&&s.Visible[0].Ranks.Count==5&&s.Visible[0].First.Id==1211,"match by rank ID, show whole family");
  var atk=s.Options["用途"][0];s.Toggle(atk);s.Apply("");Pass(s.Visible.Count==27,"no name required");
  s.Apply("1225");Pass(s.Visible.Count==0,"query combined with purpose");
  s.Toggle(atk);s.Apply("");Pass(s.Visible.Count==53,"clear");
  s.Load(new[]{new Goods(GoodsKind.Wand,1,1,"无名","").Tagged(Shelf.Store,Shelf.Pool(4,false)).Tagged(Shelf.Boss,Shelf.Pool(4,true)).Tagged("普通格","6 格").Tagged("散射","0"),
   new Goods(GoodsKind.Wand,2,1,"无名","").Tagged(Shelf.Store,Shelf.Pool(4,false)).Tagged(Shelf.Boss,Shelf.Pool(4,true)).Tagged("普通格","6 格").Tagged("散射","1"),
   new Goods(GoodsKind.Wand,3,1,"无名","").Tagged(Shelf.Store,Shelf.Pool(1,false)).Tagged("普通格","4 格").Tagged("散射","0")});
  Pass(s.Visible.Count==3&&Shelf.Pool(1,false)=="第一大关"&&Shelf.Pool(2,false)=="第二大关"&&Shelf.Pool(4,false)=="第三大关","store bands");
  Pass(Shelf.Pool(2,true)=="第一大关"&&Shelf.Pool(4,true)=="第二大关"&&Shelf.Pool(10,true)=="第五大关","boss bands");
  Pass(Shelf.Pool(1,true)==null&&Shelf.Pool(100,false)==null&&Shelf.Pool(3,false)==null,"no fake chapter for special wands");
  s.Toggle(new Tag(Shelf.Store,"第三大关",0));s.Toggle(new Tag("普通格","6 格",0));s.Apply("");Pass(s.Visible.Count==2,"chapter and slots");
  Pass(!s.Available(new Tag("普通格","4 格",0),"")&&s.Available(new Tag(Shelf.Boss,"第二大关",0),""),"grey impossible attributes, allow switching source");
  s.Toggle(new Tag("散射","0",0));s.Apply("");Pass(s.Visible.Count==1&&s.Visible[0].First.Id==1,"chapter plus slots and spread");
  s.Toggle(new Tag(Shelf.Boss,"第二大关",0));s.Apply("");Pass(s.Visible.Count==1&&!s.Chosen.ContainsKey(Shelf.Store),"boss selection replaces store");
  Pass(OrderMath.Valid(270,90,3)&&!OrderMath.Valid(269,90,3),"total funds checked");
  Pass(!OrderMath.Valid(100,0,3)&&!OrderMath.Valid(100,5,0)&&!OrderMath.Valid(100,5,-1),"reject free and invalid quantities");
  Pass(OrderMath.Max(long.MaxValue,1)==99&&!OrderMath.Valid(long.MaxValue,1,100)&&!OrderMath.Valid(300,9007199254740991L,99),"bound huge numbers");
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
