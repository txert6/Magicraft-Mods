// Magicraft direct shop -- portable transaction boundary; deliberately NO Unity bindings.
// A game adapter is NOT supplied until native price/transfer/receipt semantics can be verified.
using System;
namespace Magicraft.ChoiceShop.Direct {
  public enum GoodsKind { Spell, Wand, Potion, Relic, Unsupported }
  public enum DeliveryKind { Inventory, Floor }
  public enum PayKind { Gold, Other, Unknown }
  public enum CommitCode { Purchased, RejectedWithoutMutation, Unknown }
  public enum ResultCode { Purchased, RetryWithFreshQuote, Gated, InDoubt }
  public sealed class Quote {
    public readonly string Context, PricingToken, Disclosure;
    public readonly GoodsKind Kind;
    public readonly int ItemId, Tier;
    public readonly long Gold;
    public readonly PayKind Currency;
    public readonly bool ForSale, Exact, VerifiedZero;
    // Context must name run+room+orb+refresh generation+mode, not merely a scene name.
    // PricingToken must represent native edition/discount/stock relevant to THIS price.
    public Quote(string context, GoodsKind kind, int itemId, int tier, string pricingToken,
      long gold, PayKind currency, bool forSale, bool exact, bool verifiedZero=false, string disclosure="") {
      Context=context; Kind=kind; ItemId=itemId; Tier=tier; PricingToken=pricingToken;
      Gold=gold; Currency=currency; ForSale=forSale; Exact=exact; VerifiedZero=verifiedZero; Disclosure=disclosure??"";
    }
    public bool SameGoods(Quote q) {
      return q!=null && ItemId==q.ItemId && Kind==q.Kind && Tier==q.Tier;
    }
  }
  public sealed class Live {
    public readonly Quote Quote;
    public readonly bool HasRoom, HasFunds, CanCommit;
    public readonly DeliveryKind Delivery;
    public Live(Quote q,bool hasRoom,bool hasFunds,bool canCommit,DeliveryKind delivery=DeliveryKind.Inventory) {
      Quote=q; HasRoom=hasRoom; HasFunds=hasFunds; CanCommit=canCommit; Delivery=delivery;
    }
  }
  public sealed class Intent {
    public readonly Guid Token;
    public readonly Quote Displayed;
    public readonly DeliveryKind Delivery;
    internal Intent(Quote q,DeliveryKind delivery) { Token=Guid.NewGuid(); Displayed=q; Delivery=delivery; }
  }
  public sealed class Receipt {
    public readonly Guid Token;
    public readonly CommitCode Code;
    public readonly bool Verified, NoOtherMutation;
    public readonly Quote Charged;
    public readonly int Granted;
    public readonly long Debited;
    public readonly DeliveryKind Delivery;
    public Receipt(Guid token, CommitCode code, bool verified, Quote charged, int granted,
      long debited,bool noOtherMutation,DeliveryKind delivery=DeliveryKind.Inventory) {
      Token=token; Code=code; Verified=verified; Charged=charged; Granted=granted;
      Debited=debited; NoOtherMutation=noOtherMutation; Delivery=delivery;
    }
  }
  public interface INativeShop {
    // Both read methods are allowed to fail with null. Read() must not mutate any state.
    Live Read(Quote requested);
    // EXACTLY one grant to the accepted destination and one debit; floor only after verified inventory overflow.
    // Must revalidate context/price/capacity/funds at commit, on Unity's main thread.
    // If atomicity, price or exact-one delivery cannot be established, DO NOT implement the adapter.
    Receipt CommitOnce(Guid idempotencyKey, Quote quote);
    // Non-mutating reconcile only; must read an independent authoritative result.
    Receipt Reconcile(Guid idempotencyKey, Quote quote);
  }
  public interface IDestinationBoundShop : INativeShop {
    Receipt CommitOnce(Guid idempotencyKey,Quote quote,DeliveryKind acceptedDestination);
  }
  public sealed class Outcome {
    public readonly ResultCode Result; public readonly GateCode Gate;
    public readonly Quote Fresh;
    public readonly DeliveryKind Delivery;
    public Outcome(ResultCode r, GateCode g, Quote fresh=null,DeliveryKind delivery=DeliveryKind.Inventory) {Result=r; Gate=g; Fresh=fresh; Delivery=delivery;}
  }
  // UI binds one token to one explicit action (never arm from OnGUI repaint, scroll or hover).
  // The host must also share one guard for the session, including both currency and inventory panels.
  public sealed class CheckoutGuard {
    private readonly INativeShop host;
    private Intent active, uncertain;
    private bool busy;
    public CheckoutGuard(INativeShop host) {if(host==null)throw new ArgumentNullException("host");this.host=host;}
    public Intent Arm(Quote displayed,DeliveryKind delivery=DeliveryKind.Inventory) {
      if(busy || uncertain!=null || displayed==null) return null;
      active=new Intent(displayed,delivery); return active;
    }
    public void Cancel() {if(!busy)active=null;}
    public bool IsLocked {get {return uncertain!=null;}}
    private static bool TokenMatches(Quote a,Quote b) {
      return !string.IsNullOrEmpty(a.PricingToken) && string.Equals(a.PricingToken,b.PricingToken,StringComparison.Ordinal);
    }
    private static bool Exact(Quote q) {
      return q!=null && q.Exact && q.Gold>=0 && q.Gold<=9007199254740991L && (q.Gold!=0 || q.VerifiedZero);
    }
    private static bool ValidScope(Quote a,Quote b) {
      return a!=null && b!=null && !string.IsNullOrEmpty(a.Context) &&
        string.Equals(a.Context,b.Context,StringComparison.Ordinal);
    }
    private static bool ValidGoods(Quote a,Quote b) {
      return a!=null && a.ItemId>0 && (a.Kind==GoodsKind.Spell || a.Kind==GoodsKind.Wand || a.Kind==GoodsKind.Potion)
        && a.SameGoods(b);
    }
    private GateCode Check(Intent intent,Live l) {
      var a=intent.Displayed;
      var b=l==null?null:l.Quote;
      var bits=(GateBits)0;
      if(a==null || b==null) return GateCode.ReadFailed;
      if(!ValidScope(a,b)) bits|=GateBits.ContextChanged;
      if(!ValidGoods(a,b)) bits|=GateBits.ItemChanged;
      if(!a.ForSale || !b.ForSale) bits|=GateBits.NotForSale;
      if(a.Currency!=PayKind.Gold || b.Currency!=PayKind.Gold) bits|=GateBits.UnsupportedCurrency;
      if(!Exact(a)||!Exact(b)) bits|=GateBits.InvalidPrice;
      if(a.Gold!=b.Gold || !TokenMatches(a,b)) bits|=GateBits.PriceChanged;
      if(!l.HasRoom) bits|=GateBits.NoRoom;else if(l.Delivery!=intent.Delivery)bits|=GateBits.PriceChanged;
      if(!l.HasFunds) bits|=GateBits.NoFunds;
      if(!l.CanCommit) bits|=GateBits.NoAtomicRoute;
      return CheckoutPolicy.FirstFailure(bits);
    }
    private static bool VerifiedSale(Intent i,Receipt r) {
      if(r==null || r.Token!=i.Token || !r.Verified || !r.NoOtherMutation ||
        r.Code!=CommitCode.Purchased || r.Granted!=1 || r.Charged==null || r.Delivery!=i.Delivery) return false;
      var a=i.Displayed; var b=r.Charged;
      return ValidScope(a,b) && ValidGoods(a,b) && b.Currency==PayKind.Gold && Exact(b) &&
        a.Gold==b.Gold && TokenMatches(a,b) && r.Debited==a.Gold;
    }
    private static bool VerifiedReject(Intent i,Receipt r) {
      return r!=null && r.Verified && r.NoOtherMutation && r.Token==i.Token &&
        r.Code==CommitCode.RejectedWithoutMutation && r.Granted==0 && r.Debited==0;
    }
    private Outcome Classify(Intent intent,Receipt r) {
      if(VerifiedSale(intent,r)) {uncertain=null; return new Outcome(ResultCode.Purchased,GateCode.Ready,null,r.Delivery);}
      if(VerifiedReject(intent,r)) {uncertain=null; return new Outcome(ResultCode.RetryWithFreshQuote,GateCode.ReadFailed);}
      uncertain=intent; return new Outcome(ResultCode.InDoubt,GateCode.Unreconciled);
    }
    public Outcome Buy(Intent intent) {
      if(uncertain!=null) return new Outcome(ResultCode.InDoubt,GateCode.Unreconciled);
      if(busy) return new Outcome(ResultCode.Gated,GateCode.Busy);
      if(intent==null || !object.ReferenceEquals(intent,active)) return new Outcome(ResultCode.Gated,GateCode.InvalidIntent);
      active=null; busy=true;
      try {
        Live live;
        try {live=host.Read(intent.Displayed);} catch {return new Outcome(ResultCode.Gated,GateCode.ReadFailed);}
        GateCode g=Check(intent,live);
        if(g!=GateCode.Ready) return new Outcome(g==GateCode.PriceChanged?ResultCode.RetryWithFreshQuote:ResultCode.Gated,g,live==null?null:live.Quote);
        // Once we pass this line any exception might represent a completed native purchase.
                try {
          var bound=host as IDestinationBoundShop;
          return Classify(intent,bound!=null?bound.CommitOnce(intent.Token,live.Quote,intent.Delivery):host.CommitOnce(intent.Token,live.Quote));
        }
        catch {uncertain=intent;return new Outcome(ResultCode.InDoubt,GateCode.Unreconciled);}
      } finally {busy=false;}
    }
    public Outcome Reconcile() {
      if(busy || uncertain==null) return new Outcome(ResultCode.Gated,busy?GateCode.Busy:GateCode.InvalidIntent);
      busy=true; Intent i=uncertain;
      try {return Classify(i,host.Reconcile(i.Token,i.Displayed));}
      catch {return new Outcome(ResultCode.InDoubt,GateCode.Unreconciled);}
      finally {busy=false;}
    }
  }
}
