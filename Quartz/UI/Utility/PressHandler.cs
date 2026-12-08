using UnityEngine;
using UnityEngine.EventSystems;
namespace Quartz.UI.Utility;
// Reports mouse presses while hovered, on the press itself. Ported from O5Kit's OventHandler (LGPLv3).
internal sealed class PressHandler : MonoBehaviour {
    internal Action<PointerEventData.InputButton> OnPress;
    private DisableWatcher watcher;
    private bool hovered;
    // Routed through a separate Update-free behaviour so disabling PressHandler while idle never triggers OnDisabled.
    internal Action OnDisabled {
        get => watcher == null ? null : watcher.Callback;
        set {
            if(value == null) {
                if(watcher != null) watcher.Callback = null;
                return;
            }
            watcher ??= gameObject.AddComponent<DisableWatcher>();
            watcher.Callback = value;
        }
    }
    internal static PressHandler Attach(GameObject obj, EventTrigger trigger) {
        PressHandler handler = obj.AddComponent<PressHandler>();
        handler.enabled = false;
        UnityUtils.AddEvent(EventTriggerType.PointerEnter, _ => {
            handler.hovered = true;
            if(handler.OnPress != null) handler.enabled = true;
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerExit, _ => {
            handler.hovered = false;
            handler.enabled = false;
        }, trigger);
        return handler;
    }
    private void OnDisable() {
        hovered = false;
        enabled = false;
    }
    private void Update() {
        if(!hovered || OnPress == null) {
            enabled = false;
            return;
        }
        for(int i = 0; i < 3; i++)
            if(Input.GetMouseButtonDown(i) && Owns()) OnPress((PointerEventData.InputButton)i);
    }
    // Hovering a child hovers its parents too: only the innermost handler under the pointer takes the press.
    private bool Owns() {
        Transform hit = UIPointer.TopHit();
        return hit == null || hit.GetComponentInParent<PressHandler>() == this;
    }
    private sealed class DisableWatcher : MonoBehaviour {
        internal Action Callback;
        private void OnDisable() => Callback?.Invoke();
    }
}
