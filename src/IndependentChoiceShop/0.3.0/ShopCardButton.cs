using System;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Magicraft.ChoiceShop.UnityUI {
 public sealed class ShopCardButton:Button {
  public Action Preview;
  public override void OnPointerClick(PointerEventData e) {
   if(e.button==PointerEventData.InputButton.Right){if(IsActive()&&IsInteractable()&&Preview!=null)Preview();e.Use();return;}
   base.OnPointerClick(e);
  }
 }
}
