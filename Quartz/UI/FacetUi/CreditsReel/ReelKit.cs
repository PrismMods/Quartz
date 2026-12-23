using Quartz.Resource;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi.CreditsReel;
/// <summary>Shared by the reel's sections (the classic credits page, drawn with UI Toolkit): eases on 0..1 time, boxes placed
/// from their parent's top-left corner with y growing downwards, and text sized from one measurement.</summary>
internal static class ReelKit {
    /// <summary>Every text is laid out at this size for good and only scaled to its real one: font sizes and boxes go in whole
    /// steps, which shows as a jerk while the window changes size.</summary>
    internal const float Ref = 100f;
    private static Texture2D glow;
    internal static Texture2D Glow => glow != null ? glow : glow = ProceduralTexture.Glow(128);
    internal static Color Surface => Color.Lerp(UIColors.PanelBG, UIColors.ObjectBG, 0.55f);
    /// <summary>The pointer in panel coordinates, and whether the reel is what lies under it; set by the stage each frame.</summary>
    internal static Vector2 Pointer;
    internal static bool Over;

    internal static float Part(float t, float start, float length) => Mathf.Clamp01((t - start) / length);
    // Stretched to really start at 0 and end at 1; the plain curves jump the last thousandth.
    private const float ExpoRest = 1f / 1024f;
    internal static float OutExpo(float u) => (1f - Mathf.Pow(2f, -10f * u)) / (1f - ExpoRest);
    internal static float InExpo(float u) => (Mathf.Pow(2f, (10f * u) - 10f) - ExpoRest) / (1f - ExpoRest);
    internal static float InOutExpo(float u) => u <= 0f ? 0f : u >= 1f ? 1f
        : u < 0.5f ? Mathf.Pow(2f, (20f * u) - 10f) * 0.5f
        : 1f - (Mathf.Pow(2f, 10f - (20f * u)) * 0.5f);
    internal static Color Alpha(Color color, float alpha) {
        color.a = alpha;
        return color;
    }
    // Frame-rate independent approach.
    internal static float Follow(float rate) => 1f - Mathf.Exp(-rate * Time.unscaledDeltaTime);

    internal static VisualElement Box(string name, VisualElement parent, Color? fill = null) {
        var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
        e.style.position = Position.Absolute;
        if(fill.HasValue) e.style.backgroundColor = fill.Value;
        parent.Add(e);
        return e;
    }
    internal static T Fill<T>(T e) where T : VisualElement {
        e.style.left = e.style.top = e.style.right = e.style.bottom = 0f;
        return e;
    }
    /// <summary>By its centre, as the classic page placed everything.</summary>
    internal static void Place(VisualElement e, float centerX, float centerY, float width, float height) {
        e.style.left = centerX - (width * 0.5f);
        e.style.top = centerY - (height * 0.5f);
        e.style.width = width;
        e.style.height = height;
    }
    internal static void Move(VisualElement e, float x, float y) => e.style.translate = new Translate(x, y);
    internal static void Size(VisualElement e, float x, float y) => e.style.scale = new Scale(new Vector2(x, y));
    /// <summary>Clockwise, in degrees: the classic page's angles with their sign turned.</summary>
    internal static void Turn(VisualElement e, float degrees) => e.style.rotate = new Rotate(degrees);
    internal static VisualElement Picture(string name, VisualElement parent, Background image, Color tint) {
        VisualElement e = Box(name, parent);
        e.style.backgroundImage = image;
        e.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
        e.style.unityBackgroundImageTintColor = tint;
        return e;
    }
    internal static Label Text(string name, VisualElement parent, string value, TextAnchor align) {
        var text = new Label(value) { name = name, pickingMode = PickingMode.Ignore, enableRichText = false };
        text.style.position = Position.Absolute;
        text.style.fontSize = Ref;
        text.style.unityTextAlign = align;
        text.style.color = Color.white;
        text.style.whiteSpace = WhiteSpace.NoWrap;
        text.style.marginLeft = text.style.marginRight = text.style.marginTop = text.style.marginBottom = 0f;
        text.style.paddingLeft = text.style.paddingRight = text.style.paddingTop = text.style.paddingBottom = 0f;
        parent.Add(text);
        return text;
    }
    /// <summary>The width of value per unit of font size.</summary>
    internal static float Measure(Label text, string value) =>
        text.MeasureTextSize(value, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x / Ref;
    /// <summary>Largest size up to max at which the text fits the width. ratio is the text's own, NaN until measured.</summary>
    internal static float Fit(Label text, ref float ratio, float max, float width) {
        if(float.IsNaN(ratio)) ratio = Measure(text, text.text);
        float wide = ratio * max;
        return wide > width && wide > 1f ? max * width / wide : max;
    }
    /// <summary>Place for a text, at its font size.</summary>
    internal static void Set(Label text, float size, float centerX, float centerY, float width, float height) {
        float scale = size / Ref;
        Place(text, centerX, centerY, width / scale, height / scale);
        Size(text, scale, scale);
    }
    internal static string[] Lines(string key, string fallback) =>
        QuartzHost.Text(key, fallback).Split(['\n'], StringSplitOptions.RemoveEmptyEntries);
    // "name — detail"
    internal static (string Name, string Detail) Pair(string line) {
        int dash = line.IndexOf(" — ", StringComparison.Ordinal);
        return dash < 0 ? (line.Trim(), "") : (line[..dash].Trim(), line[(dash + 3)..].Trim());
    }
    /// <summary>Spaces a running line keeps: plain ones could be folded into one.</summary>
    internal static string Hard(string value) => value.Replace(' ', '\u00A0');
}
/// <summary>The triangles one element draws in a frame. UI Toolkit shows a triangle wound clockwise on screen only, so each
/// one is turned that way as it is added.</summary>
internal static class ReelMesh {
    private static readonly List<Vertex> points = [];
    private static readonly List<ushort> order = [];
    internal static int Count => points.Count;
    internal static void Begin() {
        points.Clear();
        order.Clear();
    }
    internal static int Point(Vector2 at, Color tint) {
        points.Add(new Vertex { position = new Vector3(at.x, at.y, Vertex.nearZ), tint = tint });
        return points.Count - 1;
    }
    internal static void Triangle(int a, int b, int c) {
        Vector3 p = points[a].position, q = points[b].position, r = points[c].position;
        if(((q.x - p.x) * (r.y - p.y)) - ((q.y - p.y) * (r.x - p.x)) < 0f) (b, c) = (c, b);
        order.Add((ushort)a);
        order.Add((ushort)b);
        order.Add((ushort)c);
    }
    internal static void End(MeshGenerationContext context) {
        if(order.Count == 0 || points.Count > ushort.MaxValue) return;
        MeshWriteData mesh = context.Allocate(points.Count, order.Count);
        foreach(Vertex point in points) mesh.SetNextVertex(point);
        foreach(ushort index in order) mesh.SetNextIndex(index);
    }
}
/// <summary>One section of the reel, exactly one view high. Pose is a pure function of its own time, so skipping to the end
/// is just another time.</summary>
internal abstract class ReelSection {
    internal VisualElement Root;
    internal float Time = -1f;
    internal float Top, Height;
    protected float Width;
    internal Vector2 Fitted;
    internal abstract float Length { get; }
    protected virtual bool Clip => true;
    internal void Build(VisualElement parent) {
        Root = ReelKit.Box(GetType().Name, parent);
        if(Clip) Root.style.overflow = Overflow.Hidden;
        Create();
    }
    internal void Fit(Vector2 size) {
        Fitted = size;
        Width = size.x;
        Height = size.y;
        Root.style.left = 0f;
        Root.style.top = Top;
        Root.style.width = size.x;
        Root.style.height = size.y;
        Arrange(size.x, size.y);
    }
    protected abstract void Create();
    // Places everything at rest.
    protected abstract void Arrange(float width, float view);
    internal abstract void Pose(float t);
    internal virtual void Idle() { }
    /// <summary>Once the reel has left its page.</summary>
    internal virtual void Left() { }
    /// <summary>The pointer from this section's top-left corner.</summary>
    protected Vector2 Pointer => Root.WorldToLocal(ReelKit.Pointer);
    protected bool Pointed => ReelKit.Over && Pointer.x >= 0f && Pointer.x <= Width && Pointer.y >= 0f && Pointer.y <= Height;
    protected static float Scale(float width, float view) => Mathf.Clamp(Mathf.Min(width / 1400f, view / 780f), 0.35f, 1.4f);
}
/// <summary>Text whose letters move on their own.</summary>
internal sealed class ReelLetters {
    internal readonly List<Label> Items = [];
    internal readonly List<float> Slots = [];
    internal float Total { get; private set; }
    internal float Size { get; private set; }
    private readonly string value;
    private float[] ratios;
    internal ReelLetters(VisualElement parent, string value, bool bold = false) {
        this.value = value;
        foreach(char c in value) {
            Label letter = ReelKit.Text("Letter", parent, c.ToString(), TextAnchor.MiddleCenter);
            if(bold) letter.style.unityFontStyleAndWeight = FontStyle.Bold;
            Items.Add(letter);
        }
    }
    // Fits the word into the width; Slots get each letter's centre, relative to the word's.
    internal float Arrange(float maxSize, float maxWidth, float tracking) {
        if(ratios == null) {
            ratios = [.. Items.Select((letter, i) => char.IsWhiteSpace(value[i]) ? 0.3f : ReelKit.Measure(letter, letter.text))];
            // Their boxes never change again: only scaled and moved from here on.
            for(int i = 0; i < Items.Count; i++)
                ReelKit.Place(Items[i], 0f, 0f, (ratios[i] + 1f) * ReelKit.Ref, ReelKit.Ref * 1.4f);
        }
        float unit = ratios.Sum() + (tracking * Mathf.Max(0, Items.Count - 1));
        Size = unit * maxSize > maxWidth && unit > 0f ? maxWidth / unit : maxSize;
        Total = unit * Size;
        Slots.Clear();
        float x = -Total * 0.5f;
        for(int i = 0; i < Items.Count; i++) {
            float wide = ratios[i] * Size;
            Slots.Add(x + (wide * 0.5f));
            x += wide + (Size * tracking);
        }
        return Size;
    }
    /// <summary>Letter i with its centre at (x, y) in its parent, scaled about it.</summary>
    internal void Put(int i, float x, float y, float scale = 1f) {
        float drawn = scale * Size / ReelKit.Ref;
        ReelKit.Move(Items[i], x, y);
        ReelKit.Size(Items[i], drawn, drawn);
    }
}
/// <summary>A headline rising out of its own baseline, with a rule drawn under it.</summary>
internal sealed class ReelHeading {
    private readonly VisualElement clip, line;
    private readonly Label label, index;
    private float size, ratio = float.NaN;
    internal ReelHeading(VisualElement parent, string title, string number) {
        clip = ReelKit.Box("Heading", parent);
        clip.style.overflow = Overflow.Hidden;
        label = ReelKit.Text("Title", clip, title, TextAnchor.MiddleLeft);
        index = ReelKit.Text("Index", clip, number, TextAnchor.MiddleRight);
        index.style.color = UIColors.ObjectActive;
        line = ReelKit.Box("Rule", parent, ReelKit.Alpha(Color.white, 0.16f));
        line.style.transformOrigin = new TransformOrigin(0f, Length.Percent(50f));
    }
    // Returns where the content below may start.
    internal float Arrange(float x, float y, float width, float max) {
        size = ReelKit.Fit(label, ref ratio, max, width * 0.8f);
        ReelKit.Set(label, size, width * 0.5f, size * 0.675f, width, size * 1.35f);
        ReelKit.Set(index, size * 0.28f, width * 0.5f, size * 0.675f, width, size * 1.35f);
        ReelKit.Place(clip, x + (width * 0.5f), y + (size * 0.675f), width, size * 1.35f);
        ReelKit.Place(line, x + (width * 0.5f), y + (size * 1.35f) + 10f, width, 2f);
        return y + (size * 1.35f) + 10f;
    }
    internal void Pose(float t) {
        float rise = ReelKit.OutExpo(ReelKit.Part(t, 0f, 0.9f));
        float shift = (1f - rise) * size * 1.5f;
        ReelKit.Move(label, 0f, shift);
        ReelKit.Move(index, 0f, shift * 0.6f);
        index.style.opacity = rise;
        ReelKit.Size(line, ReelKit.OutExpo(ReelKit.Part(t, 0.1f, 1.1f)), 1f);
    }
}
/// <summary>Overlapping glows that wander very slowly, like lit clouds.</summary>
internal sealed class ReelClouds {
    private const float Unit = 100f;
    private readonly VisualElement[] puffs;
    private readonly float strength;
    private Vector2 area;
    internal ReelClouds(VisualElement parent, int count, float strength) {
        this.strength = strength;
        puffs = new VisualElement[count];
        for(int i = 0; i < count; i++) {
            puffs[i] = ReelKit.Picture("Cloud", parent, Background.FromTexture2D(ReelKit.Glow), Color.clear);
            puffs[i].style.left = puffs[i].style.top = 0f;
            puffs[i].style.width = puffs[i].style.height = Unit;
        }
    }
    internal void Arrange(float width, float height) => area = new Vector2(width, height);
    internal void Idle(float shown) {
        float now = Time.unscaledTime;
        for(int i = 0; i < puffs.Length; i++) {
            // Golden-ratio offsets keep them apart without a pattern.
            float a = (i * 0.618f) % 1f, b = ((i * 0.382f) + 0.21f) % 1f;
            float x = 0.12f + (a * 0.76f) + (Mathf.Sin((now * 0.047f) + (i * 2.1f)) * 0.1f);
            float y = 0.15f + (b * 0.7f) + (Mathf.Cos((now * 0.039f) + (i * 1.7f)) * 0.12f);
            float wide = area.y * (0.75f + (0.6f * ((i * 0.47f) % 1f)));
            float stretch = 1.15f + (0.45f * b);
            // One size for good, scaled: only what is drawn changes, nothing is laid out again.
            ReelKit.Move(puffs[i], (area.x * x) - (Unit * 0.5f), (area.y * y) - (Unit * 0.5f));
            ReelKit.Size(puffs[i], wide * stretch / Unit, wide / Unit);
            Color tint = (i % 3) switch { 0 => UIColors.ObjectButton, 1 => UIColors.LogoFace, _ => UIColors.ObjectActive };
            float breathe = 0.75f + (Mathf.Sin((now * 0.13f) + (i * 1.3f)) * 0.25f);
            puffs[i].style.unityBackgroundImageTintColor = ReelKit.Alpha(tint, strength * breathe * shown);
        }
    }
}
