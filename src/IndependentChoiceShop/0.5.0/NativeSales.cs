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
  static bool Blank(SlotData[] slots){return slots==null||Array.TrueForAll(slots,x=>x==null);}
  static bool Spare(PlayerMgr player,BattleData data,int index,WandConfig wand){
   if(wand==null||index<0||index>=data.wandCfgs.Count||index>=data.wandMaxCount||
      player.Wands==null||index>=player.Wands.Count||index==player.SelectedWandIndex||
      !ReferenceEquals(data.wandCfgs[index],wand)||!player.Wands[index]||
      player.Wands[index].WandIndex!=index||!ReferenceEquals(player.Wands[index].WandCfg,wand))return false;
   int equipped=player.SelectedWandIndex;
   return equipped>=0&&equipped<data.wandCfgs.Count&&data.wandCfgs[equipped]!=null&&
          Blank(wand.normalSlots)&&Blank(wand.postSlots)&&Blank(wand.transIntoPostslotData);
  }
  int Price(Goods x){
   int value=0;
   switch(x.Kind){
    case GoodsKind.Spell:
     SpellConfig s;
     if(SpellConfig.dic.TryGetValue(x.Id,out s)&&s!=null&&s.level==x.Tier)value=s.priceCoin;
     break;
    case GoodsKind.Potion:
     PotionConfig p;
     if(PotionConfig.dic.TryGetValue(x.Id,out p))value=p.priceCoin;
     break;
    case GoodsKind.Relic:
     RelicConfig r;
     if(RelicConfig.dic.TryGetValue(x.Id,out r)&&r!=null&&r.Rarity!=ItemDropType.Special)value=r.priceCoin;
     break;
    case GoodsKind.Wand:
     // Native UISell has no wand tab. Use the same base-price rule only for spare empty wands.
     WandConfig w;
     if(WandConfig.dic.TryGetValue(x.Id,out w)&&w!=null)value=w.priceCoin;
     break;
   }
   return Sales.Unit(value,endless);
  }
  static int Held(BattleData data,Goods x){
   if(x.Kind==GoodsKind.Spell)return data.bagSpellDatas.FindAll(slot=>Loose(slot)&&slot.id==x.Id).Count;
   if(x.Kind==GoodsKind.Potion)return data.potionIDs.FindAll(id=>id==x.Id).Count;
   if(x.Kind==GoodsKind.Relic){
    var r=data.relicCfgs.Find(item=>item!=null&&item.id==x.Id);
    return r!=null&&r.Rarity!=ItemDropType.Special?Math.Max(0,r.level):0;
   }
   if(x.Kind==GoodsKind.Wand&&x.WandSlot>=0&&x.WandSlot<data.wandCfgs.Count&&
       ReferenceEquals(data.wandCfgs[x.WandSlot],x.SaleInstance)&&x.SaleInstance!=null)return 1;
   return 0;
  }
  bool Matches(Goods x,int count,int price){
   if(!SaleReady||x==null||!sellList.Contains(x)||x.Id<=0||count<=0||
      price<=0||Price(x)!=price||Held(run,x)!=count)return false;
   if(x.Kind==GoodsKind.Wand){
    var w=x.SaleInstance as WandConfig;
    return w!=null&&w.id==x.Id&&Spare(PlayerMgr.Inst,run,x.WandSlot,w);
   }
   if(x.Kind==GoodsKind.Relic)
    return ReferenceEquals(run.relicCfgs.Find(i=>i!=null&&i.id==x.Id),x.SaleInstance);
   return x.Kind==GoodsKind.Spell||x.Kind==GoodsKind.Potion;
  }
  public IList<Goods> OwnedItems(GoodsKind category){
   var items=new List<Goods>();
   if(saleBusy)return items;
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
   }else if(category==GoodsKind.Relic){
    foreach(var item in run.relicCfgs){
     if(item==null||item.id<=0||item.level<=0||item.Rarity==ItemDropType.Special||!seen.Add(item.id))continue;
     var g=new Goods(GoodsKind.Relic,item.id,1,item.GetName(false,null),"遗物 #"+item.id);
     g.Summary=item.Rarity==ItemDropType.Epic?"史诗":item.Rarity==ItemDropType.Rare?"稀有":"普通";
     g.Tagged("品质",g.Summary,(int)item.Rarity);g.SaleInstance=item;items.Add(g);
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
   if(saleBusy||x==null||!SaleReady)return null;
   int amount=Price(x);
   if(!Matches(x,x.Owned,amount))return null;
   return new Quote(Scope,x.Kind,x.Id,x.Tier,"sell:"+x.WandSlot+":"+x.Owned+":"+endless,
                    amount,PayKind.Gold,true,true);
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
    case GoodsKind.Relic:
     p.ItemCtrller.RelicRemove(x.Id,1);
     break;
    case GoodsKind.Wand:
     p.DropWand(x.WandSlot,false,null);
     break;
   }
  }
  public SaleReceipt Sell(Goods x,Quote shown,int quantity){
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
        data.coinCount!=initial+completed*unit||!Matches(x,before,unit))break;
     Exception removalError=null;
     try{RemoveUnit(p,data,x);}catch(Exception e){removalError=e;}
     // Native removal can throw in a HUD callback *after* changing the inventory.
     // Verify the exact decrease before crediting. Never retry the same unit.
     if(Held(data,x)!=before-1){
      if(removalError!=null)Record("Sale removal failed",removalError);
      notice="未核实物品减少，已停止出售，请查看背包。";break;
     }
     // Same isolated wallet and post-commit notification as buying. Avoid triggering
     // healing and achievement uploads by repeatedly trading the same item.
     data.coinCount=checked(data.coinCount+unit);
     completed++;
     if(x.Kind==GoodsKind.Relic)data.BackRelicToPool(x.Id,1);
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
