using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Grows a button a little when the mouse is over it or it is selected with the keyboard.</summary>
public class UIHoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    public float hoverScale = 1.08f;
    private bool hovered, selected;

    public void OnPointerEnter(PointerEventData eventData) { hovered = true; }
    public void OnPointerExit(PointerEventData eventData) { hovered = false; }
    public void OnSelect(BaseEventData eventData) { selected = true; }
    public void OnDeselect(BaseEventData eventData) { selected = false; }

    void OnDisable()
    {
        hovered = selected = false;
        transform.localScale = Vector3.one;
    }

    void Update()
    {
        float target = hovered || selected ? hoverScale : 1f;
        float current = transform.localScale.x;
        if (Mathf.Abs(current - target) < 0.001f)
        {
            if (current != target) transform.localScale = new Vector3(target, target, 1f);
            return; // nothing to animate: don't touch the UI
        }
        float s = Mathf.Lerp(current, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
        transform.localScale = new Vector3(s, s, 1f);
    }
}
