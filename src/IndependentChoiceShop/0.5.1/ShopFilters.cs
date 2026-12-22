using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Magicraft.ChoiceShop.Direct;
namespace Magicraft.ChoiceShop.UnityUI {
 public sealed partial class ShopWindow {
  const int SideWidth=324,SideShift=SideWidth+12;
  bool drawer;
  RectTransform side;
  Rail tags;
  readonly Dictionary<Tag,Key> chips=new Dictionary<Tag,Key>();
  ITextRun sideCount;
  Key resetTags;
  // The only shaded modal is the quantity confirmation. Filtering never blocks the shelf.
  RectTransform Shade(string name,Action onClick){
   var shade=Full(panel,name);var bg=Fill(shade,new Color(.035f,.022f,.059f,.85f),null,true);
   var b=shade.gameObject.AddComponent<Button>();Bind(b,bg,onClick);b.transition=Selectable.Transition.None;
   return shade;
  }
  void ToggleFilters(){
   if(!Interactive())return;
   HideTooltip();drawer=!drawer;
   if(drawer){
    if(!side)BuildSidebar();else side.gameObject.SetActive(true);
    RefreshSidebar();
   }else if(side)side.gameObject.SetActive(false);
   FilterLabel();Fit();
  }
  void FilterLabel(){
   bool active=shelf.Chosen.Count>0;
   filter.Light(active||drawer);filter.Text.Value=drawer?"收起筛选":active?"筛选 ("+shelf.Chosen.Count+")":"筛选";
  }
  void BuildSidebar(){
   if(side)Erase(side);
   chips.Clear();
   side=Panel(panel,"侧边筛选栏",1252,0,SideWidth,688,Edge,Back,3);
   Plate(Full(side,"Filigree",7),Line);Plate(Full(side,"Interior",8),Back);
   Plate(At(side,"Header",10,10,304,67),RGB(0x30273f));
   Stripe(side,10,77,304,2,Edge);
   Label(side,ShopPresentation.Kind(tab)+"筛选",23,Gold,23,15,154,56,TextAnchor.MiddleLeft,TextRole.Title);
   ButtonAt(side,"收起",221,23,82,40,ToggleFilters,17);
   tags=ScrollAt(side,"筛选词条",19,93,289,491);
   int y=0;
   foreach(var axis in shelf.Axes){
    string heading=axis==Shelf.Boss?"大首领掉落":axis;
    if(axis==Shelf.Store&&h.Wallet().Endless)heading="普通冒险 · 商店刷新";
    Label(tags.Content,heading,18,Gold,1,y,273,33,TextAnchor.MiddleLeft,TextRole.Action);
    y+=38;
    int cols=(axis==Shelf.Store||axis==Shelf.Boss)?3:axis=="普通格"||axis=="后置格"||axis=="基础散射"||axis=="同时释放"?4:2;
    int w=(275-7*(cols-1))/cols;
    int index=0;
    foreach(var option in shelf.Options[axis]){
     var tag=option;
     chips[tag]=ButtonAt(tags.Content,tag.Label,(index%cols)*(w+7),y+(index/cols)*43,w,36,()=>ToggleTag(tag),16);
     index++;
    }
    y+=((index+cols-1)/cols)*43+10;
   }
   tags.Resize(y);
   Divider(side,21,594,282);
   sideCount=Label(side,"",17,Mint,19,603,166,42);
   resetTags=ButtonAt(side,"重置标签",190,605,113,39,ClearTags,16);
   Label(side,"点标签即时筛选，再点取消",15,Muted,12,645,300,30,TextAnchor.MiddleCenter);
   side.gameObject.SetActive(drawer);
  }
  void ToggleTag(Tag tag){
   if(!Interactive()||!drawer||!chips.ContainsKey(tag)||!shelf.Available(tag,query))return;
   shelf.Toggle(tag);page=0;Rebuild(true);
  }
  void ClearTags(){
   if(!Interactive()||!drawer)return;
   shelf.Chosen.Clear();page=0;Rebuild(true);
  }
  void RefreshSidebar(){
   if(!drawer||!side)return;
   foreach(var chip in chips){
    var key=chip.Value;key.Light(shelf.Active(chip.Key));
    bool available=shelf.Available(chip.Key,query);
    key.Button.interactable=available;
    if(!available){key.Edge.color=Dark;key.Face.color=Well;key.Text.Ink=RGB(0x776b82);}
   }
   int count=shelf.Visible.Count;
   resetTags.Button.interactable=shelf.Chosen.Count>0;
   sideCount.Value=count==0?"没有匹配项":"已匹配 "+count+" 种";
   sideCount.Ink=count==0?Bad:Mint;
  }
 }
}
