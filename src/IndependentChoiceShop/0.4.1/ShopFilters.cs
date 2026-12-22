using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Magicraft.ChoiceShop.Direct;
namespace Magicraft.ChoiceShop.UnityUI {
 public sealed partial class ShopWindow {
  bool drawer;
  RectTransform curtain;
  readonly Dictionary<Tag,Key> chips=new Dictionary<Tag,Key>();
  ITextRun resultCount;
  RectTransform Shade(string name,Action onClick){
   var shade=Full(panel,name);var bg=Fill(shade,new Color(.035f,.022f,.059f,.85f),null,true);
   var b=shade.gameObject.AddComponent<Button>();Bind(b,bg,onClick);b.transition=Selectable.Transition.None;
   return shade;
  }
  // Only the filter button creates the facets. The grid itself always stays flat.
  void OpenFilters(){
   if(!Interactive())return;
   previewPress.Cancel();ResetReader();drawer=true;
   curtain=Shade("筛选遮罩",FinishFilters);
   bool wand=tab==GoodsKind.Wand;
   int height=wand?590:362,top=(688-height)/2;
   var dlg=Panel(curtain,"筛选条件",179,top,882,height,Edge,Back,3);
   dlg.GetComponent<Image>().raycastTarget=true;
   // Swallow blank dialog clicks so the backdrop is hit only outside the panel.
   var swallow=dlg.gameObject.AddComponent<Button>();swallow.targetGraphic=dlg.GetComponent<Image>();swallow.transition=Selectable.Transition.None;swallow.navigation=new Navigation{mode=Navigation.Mode.None};
   Label(dlg,ShopPresentation.Kind(tab)+"筛选",24,Gold,29,14,205,52,TextAnchor.MiddleLeft,TextRole.Title);
   Label(dlg,wand?"先选来源和章节，再叠加属性。灰色表示当前条件下无匹配。":"每行可选一项，再点一次取消。灰色表示无匹配。",16,Muted,226,20,629,43,TextAnchor.MiddleRight);
   Divider(dlg,26,72,828);
   var rail=ScrollAt(dlg,"可选词条",26,88,833,height-177);
   int y=0;
   foreach(var axis in shelf.Axes){
    Label(rail.Content,axis,17,Gold,3,y,105,38);
    int x=108;
    foreach(var tag in shelf.Options[axis]){
     int width=axis=="普通格"||axis=="后置格"||axis=="基础散射"?68:tag.Label.Length>3?114:tag.Label.Length>2?94:82;
     if(x+width>815){x=108;y+=47;}
     chips[tag]=ButtonAt(rail.Content,tag.Label,x,y,width,38,()=>{shelf.Toggle(tag);FilterCount();},16);
     x+=width+10;
    }
    y+=56;
   }
   rail.Resize(y);Divider(dlg,27,height-79,828);
   ButtonAt(dlg,"清空条件",28,height-61,132,42,()=>{shelf.Chosen.Clear();FilterCount();});
   resultCount=Label(dlg,"",16,Muted,174,height-61,492,42,TextAnchor.MiddleCenter);
   var show=ButtonAt(dlg,"查看商品",683,height-61,169,42,FinishFilters,18);show.Primary();
   FilterCount();
  }
  void FilterCount(){
   foreach(var chip in chips){
    var key=chip.Value;key.Light(shelf.Active(chip.Key));
    bool available=shelf.Available(chip.Key,query);
    key.Button.interactable=available;
    if(!available){key.Edge.color=Dark;key.Face.color=Well;key.Text.Ink=RGB(0x766b82);}
   }
   shelf.Apply(query);int count=shelf.Visible.Count;
   resultCount.Value=count==0?"没有匹配结果，试试减少条件":"符合条件的"+ShopPresentation.Kind(tab)+"共 "+count+" 种";
   resultCount.Ink=count==0?Bad:Mint;
  }
  void FinishFilters(){
   if(!drawer||closed)return;drawer=false;
   Erase(curtain);chips.Clear();page=0;Rebuild();
  }
 }
}
