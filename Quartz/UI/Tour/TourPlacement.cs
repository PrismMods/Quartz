namespace Quartz.UI.Tour;
public readonly struct TourBox {
    public readonly float X;
    public readonly float Y;
    public readonly float W;
    public readonly float H;
    public TourBox(float x, float y, float w, float h) {
        X = x;
        Y = y;
        W = Math.Max(0f, w);
        H = Math.Max(0f, h);
    }
    public float Left => X - W * 0.5f;
    public float Right => X + W * 0.5f;
    public float Bottom => Y - H * 0.5f;
    public float Top => Y + H * 0.5f;
}
public static class TourPlacement {
    public const float Gap = 18f;
    public const float Margin = 16f;
    public static float CardWidth(float boundsW, float preferred) =>
        Math.Max(1f, Math.Min(preferred, boundsW - Margin * 2f));
    public static TourBox Place(TourBox bounds, TourBox? target, float cardW, float cardH) {
        if(target is not TourBox t) return Clamp(bounds, new TourBox(bounds.X, bounds.Y, cardW, cardH));
        TourBox[] candidates = [
            new(t.Right + Gap + cardW * 0.5f, t.Y, cardW, cardH),
            new(t.Left - Gap - cardW * 0.5f, t.Y, cardW, cardH),
            new(t.X, t.Bottom - Gap - cardH * 0.5f, cardW, cardH),
            new(t.X, t.Top + Gap + cardH * 0.5f, cardW, cardH),
        ];
        foreach(TourBox candidate in candidates) {
            TourBox clamped = Clamp(bounds, candidate);
            if(!Overlaps(clamped, t)) return clamped;
        }
        return Clamp(bounds, new TourBox(t.X, t.Bottom + Margin + cardH * 0.5f, cardW, cardH));
    }
    public static TourBox Clamp(TourBox bounds, TourBox card) {
        float x = Fit(card.X, card.W, bounds.Left, bounds.Right);
        float y = Fit(card.Y, card.H, bounds.Bottom, bounds.Top);
        return new TourBox(x, y, card.W, card.H);
    }
    public static bool Overlaps(TourBox a, TourBox b) =>
        a.Left < b.Right && a.Right > b.Left && a.Bottom < b.Top && a.Top > b.Bottom;
    private static float Fit(float center, float size, float min, float max) {
        float lo = min + Margin + size * 0.5f;
        float hi = max - Margin - size * 0.5f;
        if(lo > hi) return (min + max) * 0.5f;
        return Math.Min(Math.Max(center, lo), hi);
    }
}
