using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Credits;
// Small quartz shards floating about, each slowly turning on its own.
internal sealed class CreditsField : MaskableGraphic {
    private const int Count = 46;
    private struct Shard {
        // Home and drift in widths and heights of the area.
        public Vector2 Home, Drift;
        public float Size, Turn, Phase;
    }
    private readonly Shard[] shards = new Shard[Count];
    internal void Scatter() {
        System.Random random = new(7);
        float Next(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
        for(int i = 0; i < Count; i++) {
            float angle = Next(0f, Mathf.PI * 2f);
            shards[i] = new Shard {
                Home = new Vector2(Next(0f, 1f), Next(0f, 1f)),
                Drift = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Next(0.004f, 0.016f),
                Size = Next(3f, 9f),
                Turn = Next(-22f, 22f),
                Phase = Next(0f, 60f),
            };
        }
    }
    internal void Step() => SetVerticesDirty();
    protected override void OnPopulateMesh(VertexHelper vh) {
        vh.Clear();
        Rect area = rectTransform.rect;
        float now = Time.unscaledTime;
        foreach(Shard s in shards) {
            float age = now + s.Phase;
            float u = Mathf.Repeat(s.Home.x + (s.Drift.x * now) + (Mathf.Sin(age * 0.31f) * 0.012f), 1f);
            float v = Mathf.Repeat(s.Home.y + (s.Drift.y * now) + (Mathf.Cos(age * 0.27f) * 0.018f), 1f);
            // Fades out before wrapping to the other side.
            float edge = Mathf.Clamp01(Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * 14f);
            float alpha = edge * (0.34f + (Mathf.Sin(age * 0.8f) * 0.2f));
            Vector2 at = new(area.xMin + (u * area.width), area.yMin + (v * area.height));
            float turn = ((age * s.Turn) + (s.Phase * 6f)) * Mathf.Deg2Rad;
            Vector2 up = new(-Mathf.Sin(turn), Mathf.Cos(turn));
            Vector2 side = new(up.y, -up.x);
            Vector2 tip = at + (up * s.Size), tail = at - (up * s.Size);
            Vector2 wide = side * (s.Size * 0.42f), raise = up * (s.Size * 0.25f);
            Half(vh, tip, tail, at + wide + raise, CreditsKit.Alpha(UIColors.ObjectActiveBright, alpha));
            Half(vh, tip, tail, at - wide + raise, CreditsKit.Alpha(UIColors.LogoFace, alpha));
        }
    }
    private static void Half(VertexHelper vh, Vector2 tip, Vector2 tail, Vector2 edge, Color32 color) {
        int i = vh.currentVertCount;
        vh.AddVert(tip, color, Vector2.zero);
        vh.AddVert(edge, color, Vector2.zero);
        vh.AddVert(tail, color, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
    }
}
// Overlapping glows that wander very slowly, like lit clouds.
internal sealed class CreditsClouds {
    private readonly Image[] puffs;
    private readonly float strength;
    private Vector2 area;
    internal CreditsClouds(Transform parent, int count, float strength) {
        this.strength = strength;
        puffs = new Image[count];
        for(int i = 0; i < count; i++) {
            puffs[i] = CreditsKit.Picture("Cloud", parent, CreditsKit.Glow, Color.clear);
            puffs[i].gameObject.AddComponent<Utility.ThemeExempt>();
        }
    }
    internal void Arrange(float width, float height) => area = new Vector2(width, height);
    internal void Idle(float shown) {
        float now = Time.unscaledTime;
        for(int i = 0; i < puffs.Length; i++) {
            // Golden-ratio offsets keep them apart without a pattern.
            float a = (i * 0.618f) % 1f, b = (i * 0.382f + 0.21f) % 1f;
            float x = 0.12f + (a * 0.76f) + (Mathf.Sin((now * 0.047f) + (i * 2.1f)) * 0.1f);
            float y = 0.15f + (b * 0.7f) + (Mathf.Cos((now * 0.039f) + (i * 1.7f)) * 0.12f);
            float wide = area.y * (0.75f + (0.6f * ((i * 0.47f) % 1f)));
            float stretch = 1.15f + (0.45f * b);
            CreditsKit.Place(puffs[i].rectTransform, area.x * x, area.y * y, wide * stretch, wide);
            Color tint = (i % 3) switch { 0 => UIColors.ObjectButton, 1 => UIColors.LogoFace, _ => UIColors.ObjectActive };
            float breathe = 0.75f + (Mathf.Sin((now * 0.13f) + (i * 1.3f)) * 0.25f);
            puffs[i].color = CreditsKit.Alpha(tint, strength * breathe * shown);
        }
    }
}
