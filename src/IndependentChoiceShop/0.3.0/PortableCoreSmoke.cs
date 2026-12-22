using System;
using Magicraft.ChoiceShop.Direct;
class Smoke {
 sealed class Fake : INativeShop {
  public Quote q; public int balance=140, capacity=4, bag, calls;
  public bool noReply, atomic=true; public Receipt saved;
  public Live Read(Quote unused){return new Live(q,bag<capacity,balance>=q.Gold,atomic);}
  public Receipt CommitOnce(Guid id,Quote shown){
   calls++; if(saved!=null&&saved.Token==id)return saved;
   if(!atomic||bag>=capacity||balance<q.Gold||q.Gold!=shown.Gold||q.Context!=shown.Context||q.PricingToken!=shown.PricingToken)return saved=new Receipt(id,CommitCode.RejectedWithoutMutation,true,null,0,0,true);
   bag++;balance-=(int)q.Gold;saved=new Receipt(id,CommitCode.Purchased,true,q,1,q.Gold,true);
   if(noReply)throw new InvalidOperationException();return saved;
  }
  public Receipt Reconcile(Guid id,Quote unused){return saved!=null&&saved.Token==id?saved:null;}
 }
 static int checks; static void ok(bool v){checks++;if(!v)throw new Exception("check #"+checks);}
 static Quote Q(string c="run/ordinary/room1/orb1/0",int n=28,string revision="v0",PayKind currency=PayKind.Gold,bool exact=true,bool zero=false,GoodsKind kind=GoodsKind.Spell){return new Quote(c,kind,3,1,revision,n,currency,true,exact,zero);}
 static void Main(){
  var h=new Fake();h.q=Q();var g=new CheckoutGuard(h);var i=g.Arm(h.q);
  ok(g.Buy(i).Result==ResultCode.Purchased);ok(h.balance==112&&h.bag==1);ok(g.Buy(i).Gate==GateCode.InvalidIntent);ok(h.calls==1);
  i=g.Arm(h.q);h.q=Q(revision:"discount-change");ok(g.Buy(i).Gate==GateCode.PriceChanged);ok(h.calls==1);i=g.Arm(h.q);h.q=Q(c:"run/endless/room1/orb1/0");ok(g.Buy(i).Gate==GateCode.ContextChanged);
  h.q=Q();h.balance=10;ok(g.Buy(g.Arm(h.q)).Gate==GateCode.NoFunds);h.balance=140;h.capacity=1;ok(g.Buy(g.Arm(h.q)).Gate==GateCode.NoRoom);h.capacity=4;
  h.q=Q(n:0);ok(g.Buy(g.Arm(h.q)).Gate==GateCode.InvalidPrice);h.q=Q(currency:PayKind.Other);ok(g.Buy(g.Arm(h.q)).Gate==GateCode.UnsupportedCurrency);
  h.q=Q(kind:GoodsKind.Unsupported);ok(g.Buy(g.Arm(h.q)).Gate==GateCode.ItemChanged);h.q=Q(exact:false);ok(g.Buy(g.Arm(h.q)).Gate==GateCode.InvalidPrice);
  h.q=Q();h.atomic=false;ok(g.Buy(g.Arm(h.q)).Gate==GateCode.NoAtomicRoute);h.atomic=true;h.noReply=true;i=g.Arm(h.q);
  ok(g.Buy(i).Result==ResultCode.InDoubt);ok(g.IsLocked&&g.Arm(h.q)==null);ok(h.balance==112&&h.bag==2);ok(g.Buy(i).Result==ResultCode.InDoubt);
  ok(g.Reconcile().Result==ResultCode.Purchased);ok(!g.IsLocked&&h.calls==2);ok(g.Reconcile().Gate==GateCode.InvalidIntent);
  h.noReply=false;i=g.Arm(h.q);g.Cancel();ok(g.Buy(i).Gate==GateCode.InvalidIntent);
  Console.WriteLine("C# smoke passed: "+checks+" checks (standalone fake host, not Magicraft).");
 }
}
