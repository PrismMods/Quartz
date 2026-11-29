using UnityEngine;
using UnityEngine.EventSystems;
namespace Quartz.UI.Utility;
internal static class UIPointer {
    private static readonly List<RaycastResult> hits = [];
    private static PointerEventData pointer;
    private static EventSystem pointerSystem;
    // Topmost UI element under the pointer, or null.
    internal static Transform TopHit() {
        EventSystem es = EventSystem.current;
        if(es == null) return null;
        if(!ReferenceEquals(pointerSystem, es)) {
            pointerSystem = es;
            pointer = new PointerEventData(es);
        }
        pointer.position = Input.mousePosition;
        hits.Clear();
        es.RaycastAll(pointer, hits);
        foreach(RaycastResult hit in hits)
            if(hit.gameObject != null) return hit.gameObject.transform;
        return null;
    }
    // Nothing of its own or drawn over it is under the pointer, only the background it sits on.
    internal static bool IsOver(Transform view) {
        Transform top = TopHit();
        return top != null && view.IsChildOf(top);
    }
}
