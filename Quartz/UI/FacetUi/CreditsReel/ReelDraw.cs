using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi.CreditsReel;
/// <summary>Small quartz shards floating about, each slowly turning on its own.</summary>
internal sealed class ReelShards {
    private const int Count = 46;
    private struct Shard {
        // Home and drift in widths and heights of the area.
        public Vector2 Home, Drift;
        public float Size, Turn, Phase;
    }
    private readonly Shard[] shards = new Shard[Count];
    private readonly VisualElement root;
    internal ReelShards(VisualElement parent) {
        root = ReelKit.Fill(ReelKit.Box("Field", parent));
        root.generateVisualContent += Draw;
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
    internal void Step() => root.MarkDirtyRepaint();
    private void Draw(MeshGenerationContext context) {
        Rect area = root.contentRect;
        if(area.width < 1f || area.height < 1f) return;
        float now = Time.unscaledTime;
        ReelMesh.Begin();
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
            Half(tip, tail, at + wide + raise, ReelKit.Alpha(UIColors.ObjectActiveBright, alpha));
            Half(tip, tail, at - wide + raise, ReelKit.Alpha(UIColors.LogoFace, alpha));
        }
        ReelMesh.End(context);
    }
    private static void Half(Vector2 tip, Vector2 tail, Vector2 edge, Color tint) =>
        ReelMesh.Triangle(ReelMesh.Point(tip, tint), ReelMesh.Point(edge, tint), ReelMesh.Point(tail, tint));
}
/// <summary>A grid of one shape that keeps sliding one way. The mesh is built once per size; only its box moves, by less than a cell.</summary>
internal sealed class ReelPattern {
    private const float Cell = 46.4f;
    private const float Radius = 7.2f;
    // Soft rim in place of antialiasing.
    private const float Rim = 1.2f;
    private const int CircleSides = 24;
    private readonly VisualElement root;
    private readonly Vector2[] shape;
    // Units per second; y grows downwards.
    private readonly Vector2 drift;
    private Vector2 size;
    private ReelPattern(VisualElement parent, int sides, float turn, Vector2 drift) {
        this.drift = drift;
        shape = new Vector2[sides];
        for(int i = 0; i < sides; i++) {
            float angle = (turn + (i * 360f / sides)) * Mathf.Deg2Rad;
            shape[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
        root = ReelKit.Box("Pattern", parent);
        root.style.left = root.style.top = 0f;
        root.generateVisualContent += Draw;
    }
    internal static ReelPattern Create(VisualElement parent, string person) =>
        // Off the diagonal on purpose: each at its own slant.
        person.ToLowerInvariant() switch {
            "sbrothers7" => new ReelPattern(parent, CircleSides, 0f, new Vector2(-13f, 7.5f)),
            "kkitut" => new ReelPattern(parent, 3, -90f, new Vector2(13f, -7.5f)),   // the classic page stamps a triangle here
            "square3ang" => new ReelPattern(parent, 4, 45f, new Vector2(-7.5f, 13f)),
            _ => null,
        };
    internal void Arrange(float width, float height) {
        // A cell to spare on every side, so sliding never shows an end.
        size = new Vector2((Mathf.Ceil(width / Cell) + 2f) * Cell, (Mathf.Ceil(height / Cell) + 2f) * Cell);
        root.style.width = size.x;
        root.style.height = size.y;
        root.MarkDirtyRepaint();
    }
    internal void Idle(float alpha) {
        float now = Time.unscaledTime;
        ReelKit.Move(root, Mathf.Repeat(drift.x * now, Cell) - Cell, Mathf.Repeat(drift.y * now, Cell) - Cell);
        root.style.opacity = alpha;
    }
    private void Draw(MeshGenerationContext context) {
        Color ink = Color.white, none = ReelKit.Alpha(Color.white, 0f);
        int sides = shape.Length;
        ReelMesh.Begin();
        for(float x = Cell * 0.5f; x < size.x; x += Cell)
            for(float y = Cell * 0.5f; y < size.y; y += Cell) {
                // ponytail: one mesh of at most 65535 points; a box too large for it just draws fewer cells.
                if(ReelMesh.Count + (sides * 2) > ushort.MaxValue) break;
                Vector2 at = new(x, y);
                int first = ReelMesh.Count;
                foreach(Vector2 corner in shape) {
                    ReelMesh.Point(at + (corner * Radius), ink);
                    ReelMesh.Point(at + (corner * (Radius + Rim)), none);
                }
                for(int i = 0; i < sides; i++) {
                    int a = first + (i * 2), b = first + ((i + 1) % sides * 2);
                    if(i > 0 && i < sides - 1) ReelMesh.Triangle(first, a, b);
                    ReelMesh.Triangle(a, a + 1, b + 1);
                    ReelMesh.Triangle(b + 1, b, a);
                }
            }
        ReelMesh.End(context);
    }
}
/// <summary>A flat shape cut along a diagonal that travels from its top-left corner to its bottom-right one. With no shape it
/// is its whole box; a shape's points are in widths and heights of the box.</summary>
internal sealed class ReelWipe {
    // The cut's soft edge, in the same 0..1 the cut travels.
    private const float Feather = 0.012f;
    internal readonly VisualElement Root;
    private static readonly Vector2[] Whole = [new(0f, 0f), new(1f, 0f), new(1f, 1f), new(0f, 1f)];
    private readonly Vector2[] shape;
    private readonly Color tint;
    private readonly List<Vector2> source = [], solid = [], edge = [], band = [];
    private Rect area;
    private float cut = 2f;
    internal ReelWipe(string name, VisualElement parent, Color tint, Vector2[] shape = null) {
        this.tint = tint;
        this.shape = shape ?? Whole;
        Root = ReelKit.Box(name, parent);
        Root.generateVisualContent += Draw;
    }
    internal float Cut {
        set {
            if(Mathf.Approximately(cut, value)) return;
            cut = value;
            Root.MarkDirtyRepaint();
        }
    }
    // 0 at the top-left corner of the shape's own bounds, 1 at the bottom-right.
    private float Along(Vector2 at) => (((at.x - area.xMin) / area.width) + ((at.y - area.yMin) / area.height)) * 0.5f;
    private void Draw(MeshGenerationContext context) {
        Rect box = Root.contentRect;
        if(box.width < 1f || box.height < 1f) return;
        source.Clear();
        Vector2 low = new(float.MaxValue, float.MaxValue), high = new(float.MinValue, float.MinValue);
        foreach(Vector2 point in shape) {
            Vector2 at = new(box.xMin + (point.x * box.width), box.yMin + (point.y * box.height));
            low = Vector2.Min(low, at);
            high = Vector2.Max(high, at);
            source.Add(at);
        }
        area = Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        if(area.width <= 0f || area.height <= 0f) return;
        ReelMesh.Begin();
        if(cut >= 1f + Feather) Emit(source, false);
        else {
            Keep(source, solid, cut - Feather, true);
            Keep(source, edge, cut, true);
            Keep(edge, band, cut - Feather, false);
            Emit(solid, false);
            Emit(band, true);
        }
        ReelMesh.End(context);
    }
    // The part of a convex polygon on one side of the cut.
    private void Keep(List<Vector2> polygon, List<Vector2> result, float at, bool before) {
        result.Clear();
        for(int i = 0; i < polygon.Count; i++) {
            Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
            float da = Along(a) - at, db = Along(b) - at;
            if(before) {
                da = -da;
                db = -db;
            }
            if(da >= 0f) result.Add(a);
            if((da > 0f && db < 0f) || (da < 0f && db > 0f)) result.Add(Vector2.Lerp(a, b, da / (da - db)));
        }
    }
    private void Emit(List<Vector2> polygon, bool fading) {
        if(polygon.Count < 3) return;
        int first = ReelMesh.Count;
        foreach(Vector2 at in polygon)
            ReelMesh.Point(at, fading ? ReelKit.Alpha(tint, tint.a * Mathf.Clamp01((cut - Along(at)) / Feather)) : tint);
        for(int i = 2; i < polygon.Count; i++) ReelMesh.Triangle(first, first + i - 1, first + i);
    }
}
