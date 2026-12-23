using Facet;
using Quartz.Core;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi.CreditsReel;
/// <summary>Runs the animated credits page: seven sections, each one view high, each playing once per game launch when its
/// page is first turned to.</summary>
internal sealed class CreditsReel {
    internal const string Name = "credits-reel";
    internal const string PageKey = "credits.main";
    // Building the page makes one long frame; the timeline must not skip through it.
    private const float MaxStep = 1f / 30f;
    private static readonly HashSet<int> seen = [];
    private static CreditsReel current;
    /// <summary>Set by the self-test: its checks read the plain page.</summary>
    internal static bool Plain { get; set; }
    internal static bool Wanted => !Plain && MainCore.Conf.CreditsAnimation && Anim.Speed > 0f;
    internal static bool Seen => seen.Contains(0);
    /// <summary>The reel on screen, if one is.</summary>
    internal static VisualElement Stage => current?.stage;
    private readonly List<ReelSection> sections = [];
    private readonly VisualElement stage, prop;
    private VisualElement content;
    private ReelPager pager;
    private Vector2 lastSize;
    private string language;
    private int builtFrame;
    private bool opened;

    internal static void Build(VisualElement page) => _ = new CreditsReel(page);
    private CreditsReel(VisualElement page) {
        stage = new VisualElement { name = Name };
        stage.style.position = Position.Absolute;
        stage.style.left = stage.style.top = 0f;
        stage.style.overflow = Overflow.Hidden;
        // The page's scroll view is only as tall as what it holds, and the stage holds nothing in the flow: this does.
        prop = new VisualElement { name = "credits-reel-prop", pickingMode = PickingMode.Ignore };
        page.Add(prop);
        page.Add(stage);
        Fill();
        Ui.Every(stage, 0, Tick);
    }
    private void Fill() {
        language = MainCore.Tr.Language;
        lastSize = Vector2.zero;
        foreach(ReelSection section in sections) section.Left();
        sections.Clear();
        stage.Clear();
        content = ReelKit.Box("Sections", stage);
        content.style.left = content.style.top = 0f;
        sections.AddRange(new ReelSection[] {
            new ReelHero(), new ReelLead(), new ReelTeam(), new ReelMarquee(), new ReelWorks(), new ReelDonors(), new ReelFinale()
        });
        foreach(ReelSection section in sections) section.Build(content);
        pager = new ReelPager(stage, content, sections.Count);
        // What was just built has no font to be measured with until the panel has styled it.
        builtFrame = Time.frameCount;
    }
    /// <summary>Every frame the window shows: the title, the rail and the window itself go back when the reel has left.</summary>
    internal static void ChromeTick() {
        if(current != null && (current.stage.panel == null || QuartzShell.CurrentPage != PageKey)) {
            foreach(ReelSection section in current.sections) section.Left();
            current = null;
            ReelIntro.Abort();
        }
        ReelIntro.Tick();
        ReelTitle.Tick();
    }
    /// <summary>Straight to a page with every section played out; for the self-test's pictures.</summary>
    internal static void Jump(int page) {
        if(current == null) return;
        ReelIntro.Abort();
        for(int i = 0; i < current.sections.Count; i++) {
            seen.Add(i);
            current.sections[i].Time = -1f;
        }
        current.pager.Jump(page);
    }
    // The room the page's scroll view may take: what its holder has left beside the others in it. The layout is a frame old, and
    // a page placed for it swims while the window changes size: what this frame has already set is added.
    private Vector2 View() {
        for(VisualElement e = stage.parent; e != null; e = e.parent)
            if(e is ScrollView view && view.parent is { } holder) {
                float high = holder.contentRect.height;
                for(int i = 0; i < holder.childCount; i++)
                    if(holder[i] != view) high -= holder[i].layout.height;
                return new Vector2(view.contentViewport.contentRect.width, high) + ReelTitle.Coming;
            }
        return Vector2.zero;
    }
    private void Tick() {
        if(Time.frameCount <= builtFrame || QuartzShell.CurrentPage != PageKey) return;
        if(language != MainCore.Tr.Language) {
            Fill();
            return;
        }
        Vector2 size = View();
        if(size.x < 10f || size.y < 10f) return;
        current = this;
        if(!opened) {
            opened = true;
            if(!Seen) ReelIntro.Play();
        }
        stage.style.width = size.x;
        stage.style.height = size.y;
        // Less the page's own padding, so that nothing is left to scroll.
        VisualElement page = stage.parent;
        prop.style.height = Mathf.Max(0f, Mathf.Floor(size.y - (page.layout.height - page.contentRect.height)));
        content.style.width = size.x;
        Point();
        // While the page is changing size only what is in view follows; the rest once it has settled.
        bool settled = size == lastSize;
        lastSize = size;
        ReelSection hero = sections[0];
        pager.Ready = !ReelIntro.Busy && hero.Time >= hero.Length;
        pager.Tick(size.y);
        // The window is out of sight: what it holds changes there.
        stage.style.opacity = ReelIntro.Falling ? 0f : 1f;
        if(ReelIntro.Playing) ReelIntro.Hold();
        // The rail comes back together with the dots.
        if(!pager.Ready && !ReelIntro.Falling && (ReelIntro.Busy || hero.Time >= 0f)) ReelTitle.Clear();
        float top = pager.Position, bottom = top + size.y;
        float dt = Mathf.Min(Time.unscaledDeltaTime, MaxStep);
        for(int i = 0; i < sections.Count; i++) {
            ReelSection section = sections[i];
            section.Top = i * size.y;
            bool inView = section.Top < bottom && section.Top + size.y > top;
            bool moved = false;
            if(section.Fitted != size && (settled || inView)) {
                section.Fit(size);
                moved = true;
            }
            if(section.Fitted == Vector2.zero) continue;
            if(section.Root.style.top.value.value != section.Top) section.Root.style.top = section.Top;
            if(section.Time < 0f) {
                if(seen.Contains(i)) {
                    section.Time = section.Length;
                    moved = true;
                } else if(!ReelIntro.Playing && section.Top <= top + (size.y * 0.5f)) {
                    seen.Add(i);
                    section.Time = 0f;
                    moved = true;
                }
            } else if(section.Time < section.Length) {
                section.Time = Mathf.Min(section.Length, section.Time + dt);
                moved = true;
            }
            if(moved) section.Pose(Mathf.Max(0f, section.Time));
            // Sections out of view do not move, so they cost nothing.
            if(moved || inView) section.Idle();
        }
    }
    // polled: the CI stubs cannot declare a UI Toolkit event.
    private void Point() {
        Vector3 mouse = UnityEngine.Input.mousePosition;
        ReelKit.Pointer = RuntimePanelUtils.ScreenToPanel(stage.panel, new Vector2(mouse.x, Screen.height - mouse.y));
        // Nothing from outside the page, like the search results, is drawn over the pointer.
        VisualElement top = stage.panel.Pick(ReelKit.Pointer);
        ReelKit.Over = top != null && (top == stage || stage.Contains(top));
    }
}
/// <summary>Scrolls one whole page at a time. Scrolling leans on the page; enough weight tips it over to the next, less lets it fall back.</summary>
internal sealed class ReelPager {
    // Weight of one wheel notch; a page tips at 1.
    private const float NotchWeight = 0.4f;
    // Dragging this share of the view weighs 1.
    private const float DragShare = 0.22f;
    // How far a page leans, in views, just before it tips; and at the ends, where it cannot.
    private const float Lean = 0.14f;
    private const float EndLean = 0.05f;
    private const float HoldSeconds = 0.16f;
    private const float TurnSeconds = 1.15f;
    // The rest of a wheel spin must not tip the next page too.
    private const float LockSeconds = 0.5f;
    private const float DotStep = 30f;
    private readonly VisualElement stage, content, holder;
    private readonly int count;
    private readonly List<VisualElement> dots = [];
    private readonly float[] tall, alpha;
    private int page;
    private float weight, leaning, lastPush, from, turn = 1f, locked, shown, dragFrom;
    private bool dragging;
    internal float Position { get; private set; }
    // The dots wait for the opening animation; the pages themselves do too.
    internal bool Ready;
    internal ReelPager(VisualElement stage, VisualElement content, int count) {
        this.stage = stage;
        this.content = content;
        this.count = count;
        tall = new float[count];
        alpha = new float[count];
        holder = ReelKit.Box("Dots", stage);
        holder.style.right = 6f;
        holder.style.width = 26f;
        holder.style.height = count * DotStep;
        holder.style.opacity = 0f;
        for(int i = 0; i < count; i++) {
            VisualElement dot = ReelKit.Box("Dot", holder, Color.white);
            dot.style.left = 11f;
            dot.style.width = 4f;
            dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius = 2f;
            dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = 2f;
            tall[i] = 8f;
            alpha[i] = 0.3f;
            dots.Add(dot);
        }
    }
    private void Go(int to) {
        to = Mathf.Clamp(to, 0, count - 1);
        weight = 0f;
        if(to == page) return;
        from = Position / Mathf.Max(1f, stage.layout.height);
        page = to;
        turn = 0f;
        leaning = 0f;
        locked = Time.unscaledTime + LockSeconds;
    }
    internal void Jump(int to) {
        page = Mathf.Clamp(to, 0, count - 1);
        from = page;
        turn = 1f;
        weight = leaning = 0f;
    }
    internal void Tick(float view) {
        shown = Mathf.MoveTowards(shown, Ready ? 1f : 0f, Time.unscaledDeltaTime / 0.8f);
        holder.style.opacity = ReelKit.OutExpo(shown);
        holder.style.top = (view - (count * DotStep)) * 0.5f;
        if(Ready) Push(view);
        bool end = (weight < 0f && page == 0) || (weight > 0f && page == count - 1);
        if(Mathf.Abs(weight) >= 1f) {
            if(end) weight = Mathf.Sign(weight);
            else Go(page + (int)Mathf.Sign(weight));
        }
        if(!dragging && Time.unscaledTime - lastPush > HoldSeconds) weight = Mathf.Lerp(weight, 0f, ReelKit.Follow(9f));
        leaning = Mathf.Lerp(leaning, weight * (end ? EndLean : Lean), ReelKit.Follow(16f));
        turn = Mathf.Min(1f, turn + (Time.unscaledDeltaTime / TurnSeconds));
        Position = (Mathf.Lerp(from, page, ReelKit.OutExpo(turn)) + leaning) * view;
        ReelKit.Move(content, 0f, -Position);
        for(int i = 0; i < count; i++) {
            tall[i] = Mathf.Lerp(tall[i], i == page ? 24f : 8f, ReelKit.Follow(10f));
            alpha[i] = Mathf.Lerp(alpha[i], i == page ? 0.95f : 0.3f, ReelKit.Follow(10f));
            dots[i].style.height = tall[i];
            dots[i].style.top = (i * DotStep) + ((DotStep - tall[i]) * 0.5f);
            dots[i].style.backgroundColor = ReelKit.Alpha(Color.white, alpha[i]);
        }
    }
    // polled: the CI stubs cannot declare a UI Toolkit event.
    private void Push(float view) {
        Vector2 pointer = holder.WorldToLocal(ReelKit.Pointer);
        if(ReelKit.Over && UnityEngine.Input.GetMouseButtonDown(0) && pointer.x >= 0f && pointer.x <= 26f && pointer.y >= 0f && pointer.y < count * DotStep) {
            Go((int)(pointer.y / DotStep));
            return;
        }
        // Right drag, as on every other page.
        if(!dragging && UnityEngine.Input.GetMouseButtonDown(1) && ReelKit.Over) {
            dragging = true;
            dragFrom = pointer.y;
        }
        if(dragging && !UnityEngine.Input.GetMouseButton(1)) dragging = false;
        if(Time.unscaledTime < locked) {
            dragFrom = pointer.y;
            return;
        }
        if(dragging) {
            // Dragging up pulls the next page in.
            weight = (dragFrom - pointer.y) / (view * DragShare);
            return;
        }
        float wheel = UnityEngine.Input.mouseScrollDelta.y;
        if(Mathf.Abs(wheel) <= 0.0001f || !ReelKit.Over) return;
        // Turning back drops what was built up the other way.
        if(weight * wheel > 0f) weight = 0f;
        weight -= wheel * NotchWeight;
        lastPush = Time.unscaledTime;
    }
}
