using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Magicraft.ChoiceShop.UnityUI {
 // Inherit Button's normal left-click behaviour. Only shelf cards redirect the wheel.
 public sealed class ShopCardButton:Button,IScrollHandler {
  public Action<PointerEventData> ScrollPreview;
  public void OnScroll(PointerEventData e){if(IsActive()&&ScrollPreview!=null)ScrollPreview(e);}
 }
 // Pointer presence and selection are independent. This component never handles a click.
 public sealed class ShopHover:MonoBehaviour,IPointerEnterHandler,IPointerMoveHandler,IPointerExitHandler {
  internal Action<Vector2> Enter,Move;
  internal Action Leave;
  bool inside;
  public void OnPointerEnter(PointerEventData e){
   if(!isActiveAndEnabled||inside)return;
   inside=true;if(Enter!=null)Enter(e.position);
  }
  public void OnPointerMove(PointerEventData e){if(inside&&Move!=null)Move(e.position);}
  public void OnPointerExit(PointerEventData e){Clear();}
  void OnDisable(){Clear();}
  void Clear(){if(!inside)return;inside=false;if(Leave!=null)Leave();}
 }
}
