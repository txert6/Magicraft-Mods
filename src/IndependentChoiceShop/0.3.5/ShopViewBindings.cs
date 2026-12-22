using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Magicraft.ChoiceShop.Direct;
namespace Magicraft.ChoiceShop.UnityUI {
 public enum TextRole {Caption,Body,Item,Title,Action,CellTitle,CellPrice}
 public interface ITextRun {string Value {set;} Color Ink {set;} void Reflow();}
 public sealed class NativeTheme {
  public Sprite Window,Header,Slot,SelectedSlot,Detail,Button,Disabled,Gold,WandSlot,WandHover,WandStrip,PotionSlot,PotionHover;
  public bool Complete {get{return Window&&Header&&Slot&&SelectedSlot&&Detail&&Button&&Disabled&&Gold&&WandSlot&&WandHover;}}
 }
 public struct ShopWallet {
  public readonly bool Known,Endless;
  public readonly long Gold;
  public readonly int Spells,Wands,Potions;
  public ShopWallet(bool known,bool endless,long gold,int spells,int wands,int potions){Known=known;Endless=endless;Gold=gold;Spells=spells;Wands=wands;Potions=potions;}
 }
 public sealed class Goods {
  public readonly GoodsKind Kind; public readonly int Id,Tier;public readonly string Name,Group;public readonly Sprite Icon;
  public Goods(GoodsKind kind,int id,int tier,string name,string group,Sprite icon){Kind=kind;Id=id;Tier=tier;Name=name??"";Group=group??"";Icon=icon;}
  public bool Matches(Goods b){return b!=null&&Id==b.Id&&Tier==b.Tier&&Kind==b.Kind;}
 }
 // These are adapter contracts, NOT claims that these are game method names.
 public interface IShopViewBindings {
  bool CanShow {get;} string Scope{get;} // run + room + refresh orb + normal/endless + refresh generation
  NativeTheme Theme{get;} CheckoutGuard SharedGuard {get;}
  IDisposable AcquireMenuInput(MonoBehaviour owner); // must release only this token; blocks gameplay while modal
  ITextRun AddText(RectTransform holder,TextRole role,TextAnchor align,int size); // native game CJK font/TMP
  void AddSearch(RectTransform holder,Action<string> onChanged); // native field, no gameplay hotkey leakage
  IList<Goods> Catalog(GoodsKind category); Sprite IconFor(Goods item); Sprite RarityFrame(Goods item); Quote QuoteFor(Goods item); Live Inspect(Quote quote);
  string Description(Goods item); string RecentRefusal{get;} ShopWallet Wallet(); void NotifyUiAfterConfirmed(Goods item,DeliveryKind delivery);
 }
}
