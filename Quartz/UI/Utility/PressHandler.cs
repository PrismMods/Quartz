using UnityEngine;
using UnityEngine.EventSystems;
namespace Quartz.UI.Utility;
// Reports mouse presses while hovered, on the press itself. Ported from O5Kit's OventHandler (LGPLv3).
internal sealed class PressHandler : MonoBehaviour {
    internal Action<PointerEventData.InputButton> OnPress;
    internal Action OnDisabled;
    private bool hovered;
    internal static PressHandler Attach(GameObject obj, EventTrigger trigger) {
        PressHandler handler = obj.AddComponent<PressHandler>();
        UnityUtils.AddEvent(EventTriggerType.PointerEnter, _ => handler.hovered = true, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerExit, _ => handler.hovered = false, trigger);
        return handler;
    }
    private void OnDisable() {
        hovered = false;
        OnDisabled?.Invoke();
    }
    private void Update() {
        if(!hovered || OnPress == null) return;
        for(int i = 0; i < 3; i++)
            if(Input.GetMouseButtonDown(i) && Owns()) OnPress((PointerEventData.InputButton)i);
    }
    // Hovering a child hovers its parents too: only the innermost handler under the pointer takes the press.
    private bool Owns() {
        Transform hit = UIPointer.TopHit();
        return hit == null || hit.GetComponentInParent<PressHandler>() == this;
    }
}
