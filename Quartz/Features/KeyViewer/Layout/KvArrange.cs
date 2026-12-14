namespace Quartz.Features.KeyViewer.Layout;
internal static class KvArrange {
    internal const float PlacementGap = KvSnap.GridSnap;
    private const int MaxPlacementSteps = 256;
    internal static KvRect Bounds(IReadOnlyList<KvRect> rects) {
        if(rects == null || rects.Count == 0) return default;
        float l = float.MaxValue, t = float.MaxValue, r = float.MinValue, b = float.MinValue;
        foreach(KvRect x in rects) {
            l = Math.Min(l, x.Left);
            t = Math.Min(t, x.Top);
            r = Math.Max(r, x.Right);
            b = Math.Max(b, x.Bottom);
        }
        return new KvRect(l, t, r - l, b - t);
    }
    internal static float FreeShiftX(KvRect group, IReadOnlyList<KvRect> others, float firstShift) {
        float step = group.W + PlacementGap;
        float dx = firstShift;
        for(int i = 0; i < MaxPlacementSteps; i++) {
            KvRect moved = new(group.X + dx, group.Y, group.W, group.H);
            if(moved.Right > KvElement.MaxPosition || !HitsAny(moved, others)) return dx;
            dx += step;
        }
        return dx;
    }
    internal static float DuplicateShiftX(KvRect group, IReadOnlyList<KvRect> others) =>
        FreeShiftX(group, others, group.W + PlacementGap);
    private static bool HitsAny(KvRect r, IReadOnlyList<KvRect> others) {
        if(others == null) return false;
        foreach(KvRect o in others)
            if(r.Intersects(o)) return true;
        return false;
    }
}
