using UnityEngine;
using UnityEngine.EventSystems;

public sealed class UIButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    public void OnPointerEnter(PointerEventData eventData) => AudioManager.ButtonHover();
    public void OnPointerClick(PointerEventData eventData) => AudioManager.ButtonClick();
}
