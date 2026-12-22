// A real right-button press routes only to the inline reader. Left click remains native selection.
using System;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Magicraft.ChoiceShop.UnityUI {
 public sealed class ShopCardButton:Button {
  public Action PreviewDown,PreviewUp;
  public override void OnPointerDown(PointerEventData e) {
   if(e.button==PointerEventData.InputButton.Right){if(IsActive()&&IsInteractable()&&PreviewDown!=null)PreviewDown();e.eligibleForClick=false;e.Use();return;}
   base.OnPointerDown(e);
  }
  public override void OnPointerUp(PointerEventData e) {
   if(e.button==PointerEventData.InputButton.Right){if(PreviewUp!=null)PreviewUp();e.Use();return;}
   base.OnPointerUp(e);
  }
  public override void OnPointerClick(PointerEventData e) {
   if(e.button==PointerEventData.InputButton.Right){e.Use();return;}
   base.OnPointerClick(e);
  }
 }
}
