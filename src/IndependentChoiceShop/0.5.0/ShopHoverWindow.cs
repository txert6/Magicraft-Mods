using System;
using Magicraft.ChoiceShop.Direct;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Magicraft.ChoiceShop.UnityUI {
 public sealed partial class ShopWindow {
  // Created once per open shop. This panel never receives a pointer, focus or a transaction.
  const int TipWidth=372,TipLimit=430;
  RectTransform tip;
  Reader tipReader;
  Image tipIcon,tipCoin;
  ITextRun tipTitle,tipType,tipCost,tipFooter;
  ShopHover hovered;
  Goods previewItem;
  Vector2 pointerScreen;
  void BuildTooltip(){
   tip=Panel(panel,"悬停预览",0,0,TipWidth,550,Edge,Well,2);
   var cg=tip.gameObject.AddComponent<CanvasGroup>();cg.interactable=false;cg.blocksRaycasts=false;
   Plate(At(tip,"Header",5,5,TipWidth-10,75),Back);
   Panel(tip,"图标底座",14,13,59,59,Line,Dark);
   tipIcon=Art(tip,"预览图标",18,17,51,null);
   tipTitle=Label(tip,"",20,Gold,85,10,269,34);
   tipType=Label(tip,"",15,Mint,83,43,152,27);
   tipCoin=Art(tip,"当前单价",237,46,21,art.Gold);
   tipCost=Label(tip,"",15,Gold,259,41,99,30,TextAnchor.MiddleRight,TextRole.CellPrice);
   Divider(tip,12,81,TipWidth-24);
   tipReader=MakeReader(tip,"悬停效果",94,TipLimit,TipWidth-38);
   var footer=Node(tip,"Footer");footer.anchorMin=footer.anchorMax=footer.pivot=Vector2.zero;
   footer.sizeDelta=new Vector2(TipWidth,33);footer.anchoredPosition=new Vector2(0,4);
   Stripe(footer,16,0,TipWidth-32,1,Line);
   tipFooter=Label(footer,"",14,Muted,15,1,TipWidth-30,31,TextAnchor.MiddleCenter);
   foreach(var g in tip.GetComponentsInChildren<Graphic>(true))g.raycastTarget=false;
   tip.gameObject.SetActive(false);
  }
  void HookHover(RectTransform rect,Goods x,Cell cell=null){
   var origin=rect.gameObject.AddComponent<ShopHover>();
   origin.Enter=screen=>{
    if(!Interactive())return;
    if(cell!=null){cell.Over=true;Paint(cell);Hint(cell);}
    ShowTooltip(origin,x,screen,cell!=null);
   };
   origin.Move=screen=>{if(ReferenceEquals(hovered,origin))PositionTooltip(screen);};
   origin.Leave=()=>{
    if(cell!=null){cell.Over=false;if(!closed&&cell.Frame)Paint(cell);}
    if(!ReferenceEquals(hovered,origin))return;
    HideTooltip();
   };
   if(cell!=null)rect.GetComponent<ShopCardButton>().ScrollPreview=e=>ScrollTooltip(origin,e);
  }
  void ShowTooltip(ShopHover origin,Goods item,Vector2 screen,bool shelfCard){
   if(!Interactive()||item==null||!origin||!origin.isActiveAndEnabled)return;
   try{
    hovered=origin;previewItem=item;
    tip.gameObject.SetActive(true);tip.SetAsLastSibling();
    SetArt(tipIcon,h.IconFor(item));tipTitle.Value=item.Name;
    tipType.Value=item.Kind==GoodsKind.Spell?ShopPresentation.Tier(item.Tier)+"  ·  "+item.Summary:
     item.Kind==GoodsKind.Potion?"药水  ·  "+item.Summary:"法杖";
    if(item.Owned>0)tipType.Value=Sales.Origin(item)+"  ×"+item.Owned;
    var offer=PriceFor(item);
    tipCoin.enabled=offer!=null;
    tipCost.Value=offer==null?"无报价":ShopPresentation.GoldText(offer.Gold);
    var body=(item.Owned>0?"每"+Sales.UnitLabel(item.Kind)+"回收  "+(offer==null?"暂无报价":ShopPresentation.GoldText(offer.Gold)+" 金币")+"\n\n":"")+h.Description(item);
    if(string.IsNullOrWhiteSpace(body))body="暂无效果说明";
    tipReader.Show(body);
    var rail=tipReader.Rail;
    float preferred=Mathf.Ceil(rail.Content.rect.height);
    float height=Mathf.Clamp(preferred+3f,40f,TipLimit);
    rail.Outer.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
    rail.Scroll.viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
    rail.Scroll.verticalScrollbar.GetComponent<RectTransform>().SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
    rail.Content.anchoredPosition=Vector2.zero;
    tip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height+139f);
    bool more=preferred>TipLimit;
    tipFooter.Value=shelfCard?(more?"滚轮查看更多   ·   左键选中":"左键选中商品"):
      (more?"左键选中等级后可在左栏滚动查看":"左键选择此等级");
    PositionTooltip(screen);
   }catch(Exception e){
    HideTooltip();Debug.LogWarning("[Independent Choice Shop] Hover: "+e.Message);
   }
  }
  void PositionTooltip(Vector2 screen){
   pointerScreen=screen;
   Vector2 local;
   if(!tip||!RectTransformUtility.ScreenPointToLocalPointInRectangle(panel,screen,null,out local))return;
   var bounds=panel.rect;float x,y;
   ShopPresentation.Tooltip(local.x-bounds.xMin,bounds.yMax-local.y,bounds.width,bounds.height,tip.rect.width,tip.rect.height,out x,out y);
   tip.anchoredPosition=new Vector2(Mathf.Round(x),-Mathf.Round(y));
  }
  void ScrollTooltip(ShopHover origin,PointerEventData e){
   if(ReferenceEquals(hovered,origin)&&Interactive()&&tip.gameObject.activeSelf)
    tipReader.Rail.Scroll.OnScroll(e);
  }
  void HideTooltip(){
   hovered=null;previewItem=null;
   if(tip&&tip.gameObject.activeSelf)tip.gameObject.SetActive(false);
   if(!closed&&hint!=null)Hint(null);
  }
  void CheckTooltip(){
   if(previewItem==null)return;
   if(!Interactive()||!hovered||!hovered.isActiveAndEnabled){HideTooltip();return;}
   PositionTooltip(pointerScreen);
  }
  void OnApplicationFocus(bool focused){if(!focused&&built&&!closed)HideTooltip();}
 }
}
