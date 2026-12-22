using System;
using System.Collections.Generic;
using Magicraft.ChoiceShop.Direct;
using Magicraft.ChoiceShop.UnityUI;

namespace Jasper.Magicraft.FreeShop {
 public sealed partial class ChoiceShop : ISaleBindings {
  bool saleBusy;
  readonly HashSet<Goods> sellList=new HashSet<Goods>();
  bool SaleReady {
   get {return signature && CanShow && InventoryInputClear && gate!=null && !gate.IsLocked
               && PlayerMgr.Inst.ItemCtrller!=null;}
  }
  static bool Loose(SlotData slot){
   // Match the native material collector, and never source a spell from an equipped wand.
   return slot!=null && !slot.isSealSlot && !slot.isAllFieldSharedSpell && slot.id>0;
  }
  static bool Spare(PlayerMgr player,BattleData data,int index,WandConfig wand){
   if(wand==null||index<0||index>=data.wandCfgs.Count||index>=data.wandMaxCount||
      player.Wands==null||index>=player.Wands.Count||index==player.SelectedWandIndex||
      !ReferenceEquals(data.wandCfgs[index],wand)||!player.Wands[index]||
      player.Wands[index].WandIndex!=index||!ReferenceEquals(player.Wands[index].WandCfg,wand))return false;
   int equipped=player.SelectedWandIndex;
   return equipped>=0&&equipped<data.wandCfgs.Count&&data.wandCfgs[equipped]!=null;
  }
  // Use the existing independent shop's exact normal GOLD quote, with no sale-mode multiplier.
  bool SpellSalePrice(int id,int tier,out int amount,out string stamp){
   amount=0;stamp="";SpellConfig cfg;
   if(SpellConfig.dic==null||!SpellConfig.dic.TryGetValue(id,out cfg)||cfg==null||cfg.level!=tier)return false;
   var q=QuoteFor(ForSpell(cfg));
   if(!ShopPresentation.Bound(q,GoodsKind.Spell,id,tier,Scope)||q.Gold<1||q.Gold>int.MaxValue)return false;
   amount=Sales.SpellUnit(q.Gold);stamp=q.PricingToken;return true;
  }
  int Price(Goods x,out string stamp,out string disclosure){
   stamp="";disclosure="";
   switch(x.Kind){
    case GoodsKind.Spell:
     int amount;
     return SpellSalePrice(x.Id,x.Tier,out amount,out stamp)?amount:0;
    case GoodsKind.Potion:
     PotionConfig p;
     return PotionConfig.dic.TryGetValue(x.Id,out p)?Sales.Unit(p.priceCoin,endless):0;
    case GoodsKind.Wand:
     WandConfig w;var owned=x.SaleInstance as WandConfig;
     if(owned==null||!WandConfig.dic.TryGetValue(x.Id,out w)||w==null)return 0;
     int basePrice=Sales.Unit(w.priceCoin,endless);
     if(basePrice<=0)return 0;
     return PriceWand(owned,w,basePrice,out stamp,out disclosure);
    default:return 0;
   }
  }
  int Price(Goods x){string stamp,disclosure;return Price(x,out stamp,out disclosure);}
  int PriceWand(WandConfig owned,WandConfig template,int basePrice,out string stamp,out string disclosure){
   stamp="";disclosure="";
   var taken=new List<SlotData>();
   var signatureParts=new List<string>();
   var lines=new List<string>{"杖身  +"+ShopPresentation.GoldText(basePrice)+" 金币"};
   long total=basePrice;
   var normal=owned.normalSlots;var post=owned.postSlots;
   // In 1.2.74 converted cells are aliases of the first post cells. If ownership
   // doesn't match that shape, don't value or destroy an unaccounted extra spell.
   var converted=owned.transIntoPostslotData;
   if(converted!=null)for(int i=0;i<converted.Length;i++){
    var copy=converted[i];if(copy==null)continue;
    if(post==null||i>=post.Length||!ReferenceEquals(post[i],copy))return 0;
   }
   for(int row=0;row<2;row++){
    var slots=row==0?normal:post;var locks=row==0?owned.normalSlotIsLock:owned.postSlotIsLock;
    var nativeSlots=row==0?template.normalSlots:template.postSlots;
    var nativeLocks=row==0?template.normalSlotIsLock:template.postSlotIsLock;
    if(slots==null)continue;
    if(locks==null||locks.Length!=slots.Length)return 0;
    signatureParts.Add(row+":"+slots.Length);
    for(int i=0;i<slots.Length;i++){
     var s=slots[i];
     if(s==null){signatureParts.Add("-"+(locks[i]?"L":""));continue;}
     string mark=s.id+":"+s.specialInt+":"+s.mimicSpellID+":"+s.slotSpellExtraLevel+":"+(locks[i]?"L":"U");
     if(s.isSealSlot){
      if(s.sealSlotOwner==null)return 0;
      int owner=Array.FindIndex(slots,v=>ReferenceEquals(v,s.sealSlotOwner));
      if(owner<0||owner==i||slots[owner].isSealSlot)return 0;
      signatureParts.Add("S:"+owner+":"+mark);continue;
     }
     if(taken.Exists(z=>ReferenceEquals(z,s)))return 0;taken.Add(s);
     if(s.isAllFieldSharedSpell){signatureParts.Add("G:"+mark);continue;}
     if(s.id<=0)return 0;
     // Canonical game-locked spells belong to the wand, not the removable inventory.
     // Unfamiliar locks fail closed instead of silently destroying a player's spell.
     if(locks[i]){
      int templateIndex=row==1?i-(converted==null?0:converted.Length):i;
      if(templateIndex<0||nativeSlots==null||templateIndex>=nativeSlots.Length||nativeSlots[templateIndex]==null||
         nativeLocks==null||templateIndex>=nativeLocks.Length||!nativeLocks[templateIndex]||
         SpellConfig.ResolveCurrentModeID(nativeSlots[templateIndex].id)!=s.id)return 0;
      signatureParts.Add("B:"+mark);continue;
     }
     SpellConfig cfg;int pay;string token;
     if(!SpellConfig.dic.TryGetValue(s.id,out cfg)||cfg==null||!SpellSalePrice(s.id,cfg.level,out pay,out token))return 0;
     total+=pay;if(total>int.MaxValue)return 0;
     signatureParts.Add("P:"+mark+":"+cfg.level+":"+token);
     lines.Add((row==0?"普通":"后置")+" "+(i+1)+"  ·  "+cfg.GetName(false)+" "+ShopPresentation.Tier(cfg.level)+"  +"+ShopPresentation.GoldText(pay)+" 金币");
    }
   }
   stamp=basePrice+"|"+(converted==null?0:converted.Length)+"|"+string.Join("|",signatureParts.ToArray());
   if(lines.Count==1)lines.Add("无单独计价的装入法术。");
   lines.Add("合计  +"+ShopPresentation.GoldText(total)+" 金币");
   disclosure=string.Join("\n",lines.ToArray());
   return (int)total;
  }
  static int Held(BattleData data,Goods x){
   if(x.Kind==GoodsKind.Spell)return data.bagSpellDatas.FindAll(slot=>Loose(slot)&&slot.id==x.Id).Count;
   if(x.Kind==GoodsKind.Potion)return data.potionIDs.FindAll(id=>id==x.Id).Count;

   if(x.Kind==GoodsKind.Wand&&x.WandSlot>=0&&x.WandSlot<data.wandCfgs.Count&&
       ReferenceEquals(data.wandCfgs[x.WandSlot],x.SaleInstance)&&x.SaleInstance!=null)return 1;
   return 0;
  }
  bool Matches(Goods x,int count,int price){
   if(x==null||!Sales.Supports(x.Kind)||!SaleReady||!sellList.Contains(x)||x.Id<=0||count<=0||
      price<=0||Price(x)!=price||Held(run,x)!=count)return false;
   if(x.Kind==GoodsKind.Wand){
    var w=x.SaleInstance as WandConfig;
    return w!=null&&w.id==x.Id&&Spare(PlayerMgr.Inst,run,x.WandSlot,w);
   }

   return x.Kind==GoodsKind.Spell||x.Kind==GoodsKind.Potion;
  }
  public IList<Goods> OwnedItems(GoodsKind category){
   var items=new List<Goods>();
   if(saleBusy||!Sales.Supports(category))return items;
   sellList.Clear();
   if(!SaleReady)return items;
   var seen=new HashSet<int>();
   if(category==GoodsKind.Spell){
    foreach(var slot in run.bagSpellDatas){
     SpellConfig config;
     if(Loose(slot)&&seen.Add(slot.id)&&SpellConfig.dic.TryGetValue(slot.id,out config)&&config!=null)
      items.Add(ForSpell(config));
    }
   }else if(category==GoodsKind.Potion){
    foreach(int id in run.potionIDs){
     PotionConfig config;
     if(id>0&&seen.Add(id)&&PotionConfig.dic.TryGetValue(id,out config))items.Add(ForPotion(config));
    }

   }else if(category==GoodsKind.Wand){
    for(int i=0;i<run.wandCfgs.Count;i++){
     var w=run.wandCfgs[i];if(!Spare(PlayerMgr.Inst,run,i,w))continue;
     var g=ForWand(w);g.WandSlot=i;g.SaleInstance=w;items.Add(g);
    }
   }
   items.RemoveAll(x=>x.Id<=0||Price(x)<=0);
   foreach(var x in items){x.Owned=Held(run,x);sellList.Add(x);}
   return items;
  }
  public Quote SaleOffer(Goods x){
   if(saleBusy||x==null||!Sales.Supports(x.Kind)||!SaleReady)return null;
   var quote=BuildSaleQuote(x);
   return quote!=null&&Matches(x,x.Owned,(int)quote.Gold)?quote:null;
  }
  Quote BuildSaleQuote(Goods x){
   string stamp,disclosure;
   int amount=Price(x,out stamp,out disclosure);
   return amount>0?new Quote(Scope,x.Kind,x.Id,x.Tier,"sell:0.5.1:"+x.WandSlot+":"+x.Owned+":"+endless+":"+stamp,
                    amount,PayKind.Gold,true,true,false,disclosure):null;
  }
  static void RemoveUnit(PlayerMgr p,BattleData data,Goods x){
   switch(x.Kind){
    case GoodsKind.Spell:
     // 1.2.74 TryStageSpellExchange collects eligible bag entries before wand slots.
     bool placed;
     if(data.bagSpellDatas.Exists(slot=>Loose(slot)&&slot.id==x.Id))
      p.TryExchangeSpellMaterials(new[]{x.Id},null,0,out placed);
     break;
    case GoodsKind.Potion:
     int i=data.potionIDs.IndexOf(x.Id);if(i>=0)p.ItemCtrller.PotionRemove(i);
     break;

    case GoodsKind.Wand:
     if(NativeWands.CanRemoveWithoutSpill(p,data,x.WandSlot))p.DropWand(x.WandSlot,false,null);
     break;
   }
  }
  public SaleReceipt Sell(Goods x,Quote shown,int quantity){
   if((x!=null&&!Sales.Supports(x.Kind))||(shown!=null&&!Sales.Supports(shown.Kind)))
    return new SaleReceipt(0,0,"此类物品不可出售。");
   if(saleBusy||!ShopPresentation.Same(shown,SaleOffer(x))||quantity<1||
      quantity>Sales.Maximum(x.Owned,shown.Gold,run.coinCount))
    return new SaleReceipt(0,0,"持有数量、报价或余额已变，请重新选择。");
   saleBusy=true;
   int completed=0,unit=checked((int)shown.Gold);
   var p=PlayerMgr.Inst;var data=run;int initial=data.coinCount;
   string notice="";
   try{
    while(completed<quantity){
     int before=x.Owned-completed;
     if(!ReferenceEquals(data,run)||!ReferenceEquals(p,PlayerMgr.Inst)||Scope!=shown.Context||
        data.coinCount!=initial+completed*unit||!Matches(x,before,unit)||!ShopPresentation.Same(shown,BuildSaleQuote(x)))break;
     Exception removalError=null;
     try{RemoveUnit(p,data,x);}catch(Exception e){removalError=e;}
     // Native removal can throw in a HUD callback *after* changing the inventory.
     // Verify the exact decrease before crediting. Never retry the same unit.
     if(Held(data,x)!=before-1||(x.Kind==GoodsKind.Wand&&
        (data.wandCfgs[x.WandSlot]!=null||!p.Wands[x.WandSlot]||p.Wands[x.WandSlot].WandCfg!=null))){
      if(removalError!=null)Record("Sale removal failed",removalError);
      notice="未核实物品减少，已停止出售，请查看背包。";break;
     }
     // Same isolated wallet and post-commit notification as buying. Avoid triggering
     // healing and achievement uploads by repeatedly trading the same item.
     data.coinCount=checked(data.coinCount+unit);
     completed++;

     if(removalError!=null){Record("Sold; item callback failed",removalError);notice="回收已入账，界面刷新异常。";break;}
    }
   }catch(Exception e){Record("Stopped sale",e);notice="出售中止，请核对物品和余额。";}
   finally{
    sellList.Clear();
    try{if(completed>0&&ReferenceEquals(data,run)&&ReferenceEquals(p,PlayerMgr.Inst))NotifyUiAfterConfirmed(x,DeliveryKind.Inventory);}
    catch(Exception e){Record("Sale receipt HUD failed",e);notice="回收已入账，界面刷新异常。";}
    finally{saleBusy=false;}
   }
   if(completed!=quantity&&notice=="")notice="持有数量或报价变化，剩余未出售。";
   return new SaleReceipt(completed,(long)completed*unit,notice);
  }
 }
}
