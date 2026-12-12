using UnityEngine;
using UnityEngine.EventSystems;
namespace Quartz.UI.Utility;
internal static class UIPointer {
    private static readonly List<RaycastResult> hits = [];
    private static PointerEventData pointer;
    private static EventSystem pointerSystem;
    private static int cachedFrame = -1;
    private static Transform cachedHit;
    // Topmost UI element under the pointer, or null.
    internal static Transform TopHit() {
        int frame = Time.frameCount;
        if(cachedFrame == frame) return cachedHit;
        cachedFrame = frame;
        cachedHit = null;
        EventSystem es = EventSystem.current;
        if(es == null) return null;
        if(!ReferenceEquals(pointerSystem, es)) {
            pointerSystem = es;
            pointer = new PointerEventData(es);
        }
        pointer.position = Input.mousePosition;
        hits.Clear();
        es.RaycastAll(pointer, hits);
        foreach(RaycastResult hit in hits) {
            if(hit.gameObject != null) {
                cachedHit = hit.gameObject.transform;
                break;
            }
        }
        return cachedHit;
    }
    // Nothing of its own or drawn over it is under the pointer, only the background it sits on.
    internal static bool IsOver(Transform view) {
        Transform top = TopHit();
        return top != null && view.IsChildOf(top);
    }
}
