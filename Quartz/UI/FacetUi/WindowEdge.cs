#if !IL2CPP && !QUARTZ_KEYVIEWER
using Facet;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
/// <summary>
/// The window's border as the classic menu uses it: a thumb on its right side shows where the scroll view under the pointer is
/// (UI/Utility/ScrollIndicator), and while something loads a light runs around it instead (UI/Utility/LoadingBorder).
/// The window clips its children inside its border, so the drawing goes on a layer beside the window, laid exactly over it:
/// the thumb and the light cover the border, as the classic ones do. Nothing is drawn or repainted at rest.
/// </summary>
internal static class WindowEdge {
    private const float Corner = 6f, Thick = 3f, Glow = 12f;   // Corner is the suite window's radius
    // The scroll thumb.
    private const float MinThumb = 24f, FadeSpeed = 6f, Follow = 18f, MinScroll = 8f, PickSeconds = 0.25f;
    // The light.
    private const float Step = 12f, LapSeconds = 2f / 1.8f, FadeInSeconds = 0.2f, MinSeconds = 0.6f, TailLaps = 0.68f, HeadUnits = 36f,
        RestAlpha = 0.16f;
    private const int CornerSteps = 6;
    // Distance inward from the window's edge, and the light's strength there: the line, then its glow fading into the page.
    private static readonly float[] depths = [0f, Thick - 0.5f, Thick + 0.5f, Glow];
    private static readonly float[] weights = [1f, 1f, 0.32f, 0f];

    private static VisualElement window, layer;
    private static ScrollView view;
    private static Vector2 pickedAt;
    private static Rect placed;
    private static float pickAgain, alpha, targetFrac, targetSize = 1f, frac, size = 1f;
    private static readonly List<(Vector2 Pos, Vector2 Inward, float At)> path = [];
    private static Vector2 pathSize;
    // Laps of trail already faded away: all of it at rest, none while loading.
    private static float faded = TailLaps, length, head, holdUntil;
    private static bool loading;

#if DEBUG
    /// <summary>For the self-test's pictures: the view to show as pointed at, and whether something loads.</summary>
    internal static (ScrollView View, bool Loading) Shown;
#endif
    internal static float ThumbAlpha => alpha;
    internal static bool Lit => faded < TailLaps;

    /// <summary>Hides a view's own bar: the border shows its place. The bar still takes a drag where it was.</summary>
    internal static void Bare(ScrollView sv) {
        sv.verticalScroller.style.opacity = 0f;
    }

    /// <summary>Per frame while the window shows.</summary>
    internal static void Tick(VisualElement root) {
        if(root?.panel == null) return;
        if(window != root) Attach(root);
        Place();
        float dt = Time.unscaledDeltaTime;
        bool dirty = Light(dt);
        dirty |= Thumb(dt);
        if(!dirty) return;
        layer.MarkDirtyRepaint();
    }

    private static void Attach(VisualElement root) {
        window = root;
        view = null;
        alpha = 0f;
        faded = TailLaps;
        loading = false;
        layer?.RemoveFromHierarchy();
        layer = new VisualElement { name = "window-edge", pickingMode = PickingMode.Ignore };
        layer.style.position = Position.Absolute;
        layer.style.transformOrigin = root.style.transformOrigin;
        layer.generateVisualContent += Draw;
        placed = default;
        ClassicSkin.Chrome(root);
        ClassicSkin.Each(root, e => { if(e is ScrollView sv) Bare(sv); });
    }

    // Over the window, in its own coordinates: right after it among its siblings, with its place, size, scale and slide.
    private static void Place() {
        VisualElement parent = window.parent;
        if(layer.parent != parent || parent.IndexOf(layer) != parent.IndexOf(window) + 1) {
            layer.RemoveFromHierarchy();
            parent.Insert(parent.IndexOf(window) + 1, layer);
        }
        Rect now = window.layout;
        if(now != placed) {
            placed = now;
            layer.style.left = now.x;
            layer.style.top = now.y;
            layer.style.width = now.width;
            layer.style.height = now.height;
        }
        if(!layer.style.scale.Equals(window.style.scale)) layer.style.scale = window.style.scale;
        if(!layer.style.translate.Equals(window.style.translate)) layer.style.translate = window.style.translate;
        if(!layer.style.display.Equals(window.style.display)) layer.style.display = window.style.display;
    }

    private static bool Light(float dt) {
        float now = Time.unscaledTime;
        bool busy = LoadingState.Busy;
#if DEBUG
        busy |= Shown.Loading;
#endif
        if(busy && !loading) holdUntil = now + MinSeconds;   // a check that answers at once shows as a glow, not a flicker
        loading = busy || now < holdUntil;
        if(!loading && faded >= TailLaps) return false;
        if(loading) {
            faded = Mathf.MoveTowards(faded, 0f, dt * TailLaps / FadeInSeconds);
            head = Mathf.Repeat(head + (dt / LapSeconds), 1f);
        } else faded = Mathf.MoveTowards(faded, TailLaps, dt / LapSeconds);   // the light stops and its trail runs out behind it
        return true;
    }

    private static bool Thumb(float dt) {
        ScrollView over = loading ? null : Pointed();
        if(over == null && alpha <= 0f) return false;
        float wasFrac = frac, wasSize = size, wasAlpha = alpha;
        if(over != null) {
            Bare(over);
            float all = over.contentContainer.layout.height, seen = over.contentViewport.layout.height;
            targetSize = Mathf.Clamp01(seen / Mathf.Max(1f, all));
            targetFrac = Mathf.Clamp01(over.scrollOffset.y / Mathf.Max(1f, all - seen));
            if(alpha <= 0f) (size, frac) = (targetSize, targetFrac);   // appears in place, not sliding in from the last view
        }
        float k = Anim.SmoothScroll ? 1f - Mathf.Exp(-Follow * dt) : 1f;
        size = Mathf.Lerp(size, targetSize, k);
        frac = Mathf.Lerp(frac, targetFrac, k);
        alpha = Mathf.MoveTowards(alpha, over != null ? 1f : 0f, dt * FadeSpeed);
        return Mathf.Abs(frac - wasFrac) > 0.0001f || Mathf.Abs(size - wasSize) > 0.0001f || alpha != wasAlpha;
    }

    // The innermost view under the pointer with something to scroll; the one a drag began in until the button goes up.
    private static ScrollView Pointed() {
#if DEBUG
        if(Shown.View != null) return Shown.View;
#endif
        if(view != null && (view.panel != window.panel || !Scrolls(view))) view = null;
        if(view != null && (UnityEngine.Input.GetMouseButton(0) || UnityEngine.Input.GetMouseButton(1))) return view;
        Vector2 mouse = UnityEngine.Input.mousePosition;
        if(mouse == pickedAt && Time.unscaledTime < pickAgain) return view;
        pickedAt = mouse;
        pickAgain = Time.unscaledTime + PickSeconds;   // the page under a still pointer can change
        view = null;
        VisualElement e = window.panel.Pick(RuntimePanelUtils.ScreenToPanel(window.panel, new Vector2(mouse.x, Screen.height - mouse.y)));
        for(ScrollView found = null; e != null; e = e.parent) {
            if(found == null && e is ScrollView sv && Scrolls(sv)) found = sv;
            if(e == window) view = found;   // a popup over the window is outside it and has a bar of its own
        }
        return view;
    }

    private static bool Scrolls(ScrollView sv) => sv.contentContainer.layout.height - sv.contentViewport.layout.height >= MinScroll;

    private static void Draw(MeshGenerationContext c) {
        Vector2 box = window.layout.size;
        if(box.x <= Glow * 2f || box.y <= Glow * 2f) return;
        if(Lit) DrawLight(c, box);
        if(alpha <= 0f) return;
        float top = Theme.For(window).Sizes.TitleBarHeight, track = Mathf.Max(0f, box.y - top - Glow);
        float tall = Mathf.Min(track, Mathf.Max(MinThumb, track * size)), y = top + ((track - tall) * frac), x = box.x - (Thick / 2f);
        Color tint = UIColors.ObjectActive;
        tint.a = alpha;
        Painter2D p = c.painter2D;
        p.strokeColor = tint;
        p.lineWidth = Thick;
        p.lineCap = LineCap.Round;
        p.BeginPath();
        p.MoveTo(new Vector2(x, y + (Thick / 2f)));
        p.LineTo(new Vector2(x, y + tall - (Thick / 2f)));
        p.Stroke();
    }

    private static void DrawLight(MeshGenerationContext c, Vector2 box) {
        if(box != pathSize) BuildPath(box);
        int rings = depths.Length, n = path.Count;
        MeshWriteData mesh = c.Allocate(n * rings, (n - 1) * (rings - 1) * 6);
        float rest = RestAlpha * (1f - (faded / TailLaps));
        foreach((Vector2 pos, Vector2 inward, float at) in path) {
            float light = Brightness(at);
            Color tint = Color.Lerp(UIColors.ObjectActive, UIColors.ObjectActiveBright, light);
            for(int r = 0; r < rings; r++) {
                // The line keeps a faint rest colour all the way round; the glow only follows the light.
                tint.a = (r < 2 ? Mathf.Max(light, rest) : light) * weights[r];
                Vector2 v = pos + (inward * depths[r]);
                mesh.SetNextVertex(new Vertex { position = new Vector3(v.x, v.y, Vertex.nearZ), tint = tint });
            }
        }
        for(int i = 0; i + 1 < n; i++)
            for(int r = 0; r + 1 < rings; r++) {
                int a = (i * rings) + r, b = a + rings;
                foreach(int index in (ReadOnlySpan<int>)[a, b, b + 1, b + 1, a + 1, a]) mesh.SetNextIndex((ushort)index);
            }
    }

    private static float Brightness(float at) {
        float shown = 1f - (faded / TailLaps);
        if(Anim.Speed <= 0f) return 0.6f * shown;   // animations off: the whole border glows, nothing runs
        float behind = Mathf.Repeat((head * length) - at, length);
        float tail = Mathf.Clamp01(1f - (((behind / length) + faded) / TailLaps));
        float front = Mathf.Clamp01(1f - ((length - behind) / HeadUnits)) * shown * shown;
        return Mathf.Max(tail * tail, front);
    }

    // Clockwise from the end of the top-left corner, closed by repeating the first point.
    private static void BuildPath(Vector2 box) {
        pathSize = box;
        path.Clear();
        length = 0f;
        float w = box.x, h = box.y;
        Side(new(Corner, 0f), new(w - Corner, 0f), Vector2.up);   // y grows downwards here
        Arc(new(w - Corner, Corner), -90f);
        Side(new(w, Corner), new(w, h - Corner), Vector2.left);
        Arc(new(w - Corner, h - Corner), 0f);
        Side(new(w - Corner, h), new(Corner, h), Vector2.down);
        Arc(new(Corner, h - Corner), 90f);
        Side(new(0f, h - Corner), new(0f, Corner), Vector2.right);
        Arc(new(Corner, Corner), 180f);
        path.Add((path[0].Pos, path[0].Inward, length));
    }

    private static void Side(Vector2 from, Vector2 to, Vector2 inward) {
        float side = Vector2.Distance(from, to);
        int steps = Mathf.Max(1, Mathf.CeilToInt(side / Step));
        for(int i = 0; i < steps; i++) {
            float t = (float)i / steps;
            path.Add((Vector2.Lerp(from, to, t), inward, length + (side * t)));
        }
        length += side;
    }

    private static void Arc(Vector2 center, float startDegrees) {
        float arc = Corner * Mathf.PI * 0.5f;
        for(int i = 0; i < CornerSteps; i++) {
            float t = (float)i / CornerSteps, angle = (startDegrees + (90f * t)) * Mathf.Deg2Rad;
            var outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            path.Add((center + (outward * Corner), -outward, length + (arc * t)));
        }
        length += arc;
    }
}
#endif
