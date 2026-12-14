using UnityEngine;
namespace Quartz.UI.Utility;
public static partial class Reorganizer {
    private static readonly Vector3[] recoverCorners = new Vector3[4];
    public static int PullAllOnScreen() {
        int moved = 0;
        foreach(ReorganizeHandle handle in handles.ToArray()) {
            if(handle == null || handle.Target == null || !handle.isActiveAndEnabled) continue;
            handle.MeasureRect.GetWorldCorners(recoverCorners);
            float left = float.MaxValue, right = float.MinValue, bottom = float.MaxValue, top = float.MinValue;
            foreach(Vector3 corner in recoverCorners) {
                left = Mathf.Min(left, corner.x);
                right = Mathf.Max(right, corner.x);
                bottom = Mathf.Min(bottom, corner.y);
                top = Mathf.Max(top, corner.y);
            }
            float dx = OnScreenShift(left, right, Screen.width);
            float dy = OnScreenShift(bottom, top, Screen.height);
            if(dx == 0f && dy == 0f) continue;
            ReorganizeHistory.Baseline(handle);
            Vector3 pos = handle.Target.position;
            pos.x += dx;
            pos.y += dy;
            handle.Target.position = pos;
            SnapAnchor(handle);
            ReorganizeHistory.Moved(handle);
            moved++;
        }
        if(Selected != null) {
            ReorganizeHistory.Baseline(Selected);
            SyncSelectedSliders();
        }
        return moved;
    }
    private static float OnScreenShift(float min, float max, float size) {
        float shift = max - min >= size ? (size - min - max) * 0.5f
            : min < 0f ? -min
            : max > size ? size - max
            : 0f;
        return Mathf.Abs(shift) < 1f ? 0f : shift;
    }
}
