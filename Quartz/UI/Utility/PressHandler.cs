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
            if(Input.GetMouseButtonDown(i)) OnPress((PointerEventData.InputButton)i);
    }
}
