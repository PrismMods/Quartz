using Facet;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi.CreditsReel;
/// <summary>The window's title, its logo and the rail. The reel takes the title and the logo away for itself and has the rail
/// step aside; off that page they come back. Ticked by the shell every frame the window shows.</summary>
internal static class ReelTitle {
    private const float FadeSeconds = 0.45f;
    private const float RailOut = 0.3f;
    private const float RailIn = 1.1f;
    private static VisualElement holder, logo;
    private static Label label;
    private static float[] edges;
    private static string measured;
    private static float shown = 1f, applied = 1f;
    private static int takenFrame = -10, clearedFrame = -10;
    // 1 is the rail as usual; going out it only fades, coming back it also slides in.
    private static float rail = 1f, room;
    private static StyleLength margin;
    private static bool returning;
    private static float gap;
    private static int gapFrame = -10;
    internal static VisualElement Window => QuartzShell.Window?.Root;
    private static void Find() {
        VisualElement bar = QuartzShell.Window?.TitleBarLeft;
        if(bar == holder) return;
        holder = bar;
        label = bar?.Q<Label>();
        logo = bar?.Q("menu-logo");
        measured = null;
        applied = 1f;
    }
    /// <summary>How much larger the page gets with what was set this frame: the window's size, and the rail's margin.</summary>
    internal static Vector2 Coming {
        get {
            if(Window is not { } root || !(root.layout.width > 0f)) return Vector2.zero;
            StyleLength wide = root.style.width, high = root.style.height;
            Vector2 more = new(wide.value.value - root.layout.width, high.value.value - root.layout.height);
            if(gapFrame == Time.frameCount) more.x -= gap;
            return more;
        }
    }
    /// <summary>Called every frame the title is on the page.</summary>
    internal static void Take(bool atOnce) {
        takenFrame = Time.frameCount;
        if(atOnce) shown = 0f;
    }
    /// <summary>Called every frame the rail is to be out of the way.</summary>
    internal static void Clear() => clearedFrame = Time.frameCount;
    internal static void ClearNow() {
        Clear();
        if(rail >= 1f) Rest();
        rail = 0f;
        ShowRail(0f, 1f, 0f);
    }
    /// <summary>Where the title's letters are, in panel coordinates, and how large.</summary>
    internal static bool Letter(int i, out Vector2 world, out float size) {
        world = default;
        size = 0f;
        Find();
        if(label?.panel == null || i >= label.text.Length) return false;
        if(measured != label.text) {
            measured = label.text;
            edges = new float[measured.Length + 1];
            for(int n = 1; n <= measured.Length; n++)
                edges[n] = label.MeasureTextSize(measured[..n], 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;
        }
        Rect area = label.contentRect;
        world = label.LocalToWorld(new Vector2(area.xMin + ((edges[i] + edges[i + 1]) * 0.5f), area.center.y));
        size = label.style.fontSize.value.value;
        if(size <= 0f) size = Theme.For(label).Sizes.Body;
        return true;
    }
    internal static bool Logo(out Vector2 world, out float size) {
        world = default;
        size = 0f;
        Find();
        if(logo?.panel == null) return false;
        world = logo.LocalToWorld(logo.contentRect.center);
        size = logo.contentRect.height;
        return true;
    }
    internal static void Tick() {
        Find();
        MoveRail();
        bool away = Time.frameCount - takenFrame <= 2;
        shown = Mathf.MoveTowards(shown, away ? 0f : 1f, Time.unscaledDeltaTime / FadeSeconds);
        if(shown == applied) return;
        applied = shown;
        float eased = ReelKit.OutExpo(shown);
        if(label != null) label.style.opacity = eased;
        if(logo != null) logo.style.opacity = eased;
    }
    private static void MoveRail() {
        bool cleared = Time.frameCount - clearedFrame <= 2;
        if(!cleared && rail >= 1f) return;
        if(rail >= 1f) Rest();
        // Back from a full clear only; a short one just fades in again.
        if(cleared) returning = false;
        else if(rail <= 0f) returning = true;
        rail = Mathf.MoveTowards(rail, cleared ? 0f : 1f, Time.unscaledDeltaTime / (cleared ? RailOut : RailIn));
        // Coming back it pushes the page aside: gently at both ends, where the classic rail starts at full speed.
        float eased = returning ? Mathf.SmoothStep(0f, 1f, rail) : ReelKit.OutExpo(rail);
        ShowRail(eased, returning ? eased : 1f, eased);
    }
    // The rail as it stands before it goes: the margin to give back, and how far the reel lies from the rail's own edge, which
    // is the room the page is given.
    private static void Rest() {
        VisualElement e = ClassicRows.Rail;
        if(e?.parent is not { childCount: > 0 } row) return;
        margin = e.style.marginRight;
        float x = 0f;
        VisualElement at = CreditsReel.Stage;
        for(; at != null && at != row; at = at.parent) x += at.layout.x;
        room = (at == row ? x : row[row.childCount - 1].layout.x) - e.layout.x;
    }
    // Faded, out of reach as soon as it is half gone, slid out by its own width, and the page given its room. What stands
    // between the rail and the page goes with the rail.
    private static void ShowRail(float alpha, float inPlace, float given) {
        if(ClassicRows.Rail is not { parent: { } row } e) return;
        bool whole = alpha >= 1f && inPlace >= 1f;
        e.style.opacity = alpha;
        e.SetEnabled(alpha > 0.5f);
        ReelKit.Move(e, -(1f - inPlace) * room, 0f);
        float was = e.style.marginRight.value.value;
        e.style.marginRight = whole ? margin : margin.value.value - (room * (1f - given));
        gap = (gapFrame == Time.frameCount ? gap : 0f) + e.style.marginRight.value.value - was;
        gapFrame = Time.frameCount;
        for(int i = row.IndexOf(e) + 1; i < row.childCount - 1; i++) row[i].style.opacity = whole ? StyleKeyword.Null : alpha;
    }
}
/// <summary>The credits' first showing has the screen to itself: the window falls away and flies back in as large as the
/// screen. Once the title has landed on the page, the window shrinks back into the middle of the screen.</summary>
internal static class ReelIntro {
    private const float Fall = 0.75f;
    private const float FallTurn = 15f;
    private const float Gap = 0.14f;
    private const float Arrive = 2.2f;
    private const float ArriveTurn = 10f;
    private const float Landed = Fall + Gap + Arrive;
    // The page's own animation starts half way in.
    private const float Opens = Landed - (Arrive * 0.5f);
    private const float Restore = 1.25f;
    private static Window window;
    private static VisualElement blocker;
    private static Rect home;
    private static int heldFrame;
    private static float time = -1f, restored = -1f;
    private static bool swapped;
    /// <summary>Holding the window away from its own place and size.</summary>
    internal static bool Busy => time >= 0f;
    /// <summary>Too early for the page to start.</summary>
    internal static bool Playing => Busy && time < Opens;
    /// <summary>On its way out: what the window holds is not to be seen changing.</summary>
    internal static bool Falling => Busy && time < Fall;
    private static Vector2 Full => window.Root.parent.layout.size;
    internal static void Play() {
        Abort();
        window = QuartzShell.Window;
        if(window?.Root?.parent == null) return;
        time = 0f;
        restored = -1f;
        swapped = false;
        home = window.Rect;
        heldFrame = Time.frameCount;
        // Nothing in a window on the move is to be clicked.
        blocker = ReelKit.Fill(ReelKit.Box("credits-intro-block", window.Root));
        blocker.pickingMode = PickingMode.Position;
    }
    /// <summary>Called every frame the page still needs the whole screen.</summary>
    internal static void Hold() => heldFrame = Time.frameCount;
    /// <summary>Puts the window where it belongs at once.</summary>
    internal static void Abort() {
        if(Busy) Finish();
    }
    internal static void Tick() {
        if(time < 0f) return;
        if(window.Root.panel == null) {
            time = -1f;
            return;
        }
        float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
        time += dt;
        if(time >= Landed && restored < 0f && Time.frameCount - heldFrame > 2) restored = 0f;
        if(restored < 0f) {
            Fly();
            return;
        }
        restored += dt;
        Unblock();
        // It shrinks back into the middle of the screen, wherever it was before.
        float filled = 1f - ReelKit.InOutExpo(Mathf.Clamp01(restored / Restore));
        Pose(Full * 0.5f, Vector2.Lerp(home.size, Full, filled), 0f, 1f);
        if(restored >= Restore) Finish();
    }
    private static void Fly() {
        Vector2 full = Full, middle = full * 0.5f;
        if(time < Fall) {
            float u = ReelKit.InExpo(time / Fall);
            // Clear of the screen whichever way the window is turned.
            float away = full.y + (home.size.magnitude * 0.5f);
            Pose(new Vector2(home.center.x, Mathf.Lerp(home.center.y, away, u)), home.size, FallTurn * u, 1f);
            return;
        }
        if(!swapped) {
            swapped = true;
            ReelTitle.ClearNow();
        }
        // Flies as the logo and the title do after it: across and down on different clocks, growing along the way. At its
        // full size from the start and only scaled, so nothing is laid out again on the way in.
        float across = ReelKit.InOutExpo(ReelKit.Part(time, Fall + Gap, Arrive));
        float down = ReelKit.InOutExpo(ReelKit.Part(time, Fall + Gap, Arrive * 0.82f));
        Pose(middle - new Vector2(full.x * 0.42f * (1f - across), full.y * 0.4f * (1f - down)), full, ArriveTurn * (1f - across), Mathf.Max(0.001f, across));
        if(time >= Landed) Unblock();
    }
    // By the centre of what is seen. The window's own scale magnifies its contents, so its box is that much smaller.
    private static void Pose(Vector2 center, Vector2 size, float turn, float scale) {
        VisualElement root = window.Root;
        float own = window.Scale;
        root.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f));
        root.style.width = size.x / own;
        root.style.height = size.y / own;
        root.style.left = center.x - (size.x / own * 0.5f);
        root.style.top = center.y - (size.y / own * 0.5f);
        root.style.scale = new Scale(new Vector2(own * scale, own * scale));
        root.style.rotate = new Rotate(turn);
    }
    private static void Unblock() {
        blocker?.RemoveFromHierarchy();
        blocker = null;
    }
    private static void Finish() {
        bool landed = time >= Landed;
        time = -1f;
        Unblock();
        window.Root.style.transformOrigin = new TransformOrigin(0f, 0f, 0f);
        window.Root.style.rotate = new Rotate(0f);
        // Setting the rect puts the box and the scale back; from then on the window is kept where it stands.
        if(landed) window.Rect = new Rect((Full * 0.5f) - (home.size * 0.5f), home.size);
        else window.Reclamp();
    }
}
