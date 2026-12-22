namespace Quartz.Features.KeyViewer.Layout;
internal enum KvAlign {
    Left,
    CenterX,
    Right,
    Top,
    CenterY,
    Bottom,
}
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
    internal static void Align(IReadOnlyList<KvElement> els, KvAlign edge) {
        if(els == null || els.Count < 2) return;
        List<KvRect> rects = [];
        foreach(KvElement el in els) rects.Add(new KvRect(el.X, el.Y, el.W, el.H));
        KvRect b = Bounds(rects);
        foreach(KvElement el in els) {
            switch(edge) {
                case KvAlign.Left:
                    el.X = b.Left;
                    break;
                case KvAlign.CenterX:
                    el.X = (float)Math.Round(b.CenterX - el.W * 0.5f);
                    break;
                case KvAlign.Right:
                    el.X = b.Right - el.W;
                    break;
                case KvAlign.Top:
                    el.Y = b.Top;
                    break;
                case KvAlign.CenterY:
                    el.Y = (float)Math.Round(b.CenterY - el.H * 0.5f);
                    break;
                default:
                    el.Y = b.Bottom - el.H;
                    break;
            }
        }
    }
    internal static void Spread(IReadOnlyList<KvElement> els, bool horizontal) {
        if(els == null || els.Count < 3) return;
        KvElement[] ordered = [.. els];
        float Centre(KvElement e) => horizontal ? e.X + e.W * 0.5f : e.Y + e.H * 0.5f;
        Array.Sort(ordered, (a, b) => Centre(a).CompareTo(Centre(b)));
        float start = Centre(ordered[0]);
        float step = (Centre(ordered[^1]) - start) / (ordered.Length - 1);
        for(int i = 1; i < ordered.Length - 1; i++) {
            float target = start + step * i;
            if(horizontal) ordered[i].X = target - ordered[i].W * 0.5f;
            else ordered[i].Y = target - ordered[i].H * 0.5f;
        }
    }
    internal static List<KvElement> ReadingOrder(IReadOnlyList<KvElement> els) {
        List<KvElement> ordered = [];
        foreach(List<KvElement> row in Rows(els)) ordered.AddRange(row);
        return ordered;
    }
    internal static List<List<KvElement>> Rows(IReadOnlyList<KvElement> els) {
        List<List<KvElement>> rows = [];
        if(els == null) return rows;
        List<KvElement> byRow = [.. els];
        byRow.Sort((a, b) => (a.Y + a.H * 0.5f).CompareTo(b.Y + b.H * 0.5f));
        int start = 0;
        while(start < byRow.Count) {
            KvElement lead = byRow[start];
            float lineY = lead.Y + lead.H * 0.5f;
            int end = start + 1;
            while(end < byRow.Count && byRow[end].Y + byRow[end].H * 0.5f - lineY < lead.H * 0.5f) end++;
            List<KvElement> row = byRow.GetRange(start, end - start);
            row.Sort((a, b) => a.X.CompareTo(b.X));
            rows.Add(row);
            start = end;
        }
        return rows;
    }
}
