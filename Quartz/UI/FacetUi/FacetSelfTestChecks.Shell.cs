#if DEBUG && !IL2CPP
using System.Collections;
using System.Reflection;
using Facet;
using Quartz.Core;
using Quartz.Features;
using Quartz.Prism;
using Quartz.UI.Nav;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
/// <summary>
/// The new menu: its first open, the window and rail, its pages, the hand-off both ways, a feature switched under an
/// open page, the page it reopens on, a language switch, the wheel and the cost of a closed tick.
/// </summary>
internal static partial class FacetSelfTestChecks {
    // The Nav's rail, read from the Nav: while compact it is drawn in front of the page, last in the tree.
    private static ScrollView RailScroll =>
        (ScrollView)typeof(Facet.Nav).GetField("_railScroll", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(QuartzShell.Nav);
    private static List<Label> RailLabels() =>
        RailScroll.contentContainer.Children().Where(e => e.name is not ("rule" or "rail-button")).Select(e => e.Q<Label>()).ToList();
    private static string SelectedTab() {
        Tabs row = QuartzShell.TabRow;
        if(row == null) return null;
        List<Button> tabs = row.Element.Query<Button>().ToList();
        return row.Selected < 0 || row.Selected >= tabs.Count ? null : tabs[row.Selected].text;
    }
    // Facet's failed-page card, in the host's language, after its "{0}" owner.
    private static bool AnyFailed() {
        string failed = Words.Own("{0}: this page failed to build. The rest of the menu still works; send the mod's log to its developer.", QuartzHost.Host)[3..];   // as shown: Quartz words it for its own Report button
        return Body.Query<Label>().ToList().Any(l => l.text != null && l.text.Contains(failed));
    }
    private static string Showing() =>
        $"new={FacetBridge.NewMenuVisible()} page={QuartzShell.CurrentPage}";

    private static IEnumerator Shell(Action<string, bool, string> check, Action<string> info) {
        MainCore.Conf.FacetWindows.Remove("window." + QuartzShell.WindowId);   // Run's finally puts the map back
        float until = Time.realtimeSinceStartup + 10f;
        while(!WarmUp.Done && Time.realtimeSinceStartup < until) yield return null;
        check("facet warm-up done before the new menu's first open", WarmUp.Done, null);
        try {
            yield return ShellFirstOpen(check, info);
            if(QuartzShell.Window == null) yield break;
            yield return ShellWindow(check, info);
            yield return ShellPages(check, info);
            yield return ShellFocusRing(check);
            yield return ShellFocusLate(check);
            yield return ShellUndrawable(check);
            yield return ShellFeatureFlip(check);
            yield return ShellLastPage(check);
            yield return ShellLanguage(check);
            yield return ShellWheel(check);
            yield return ShellWheelSpeed(check);
            yield return ShellClosedCost(check);
        } finally {
            FacetSelfTestFixture.Forget();
            QuartzShell.Hide();
        }
    }

    // Prebuilt, then shown: its first mesh generation after the show is "open".
    private static IEnumerator ShellFirstOpen(Action<string, bool, string> check, Action<string> info) {
        bool first = QuartzShell.Surface == null;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        FacetBridge.PrebuildNewMenu();
        info($"new menu cold build {clock.Elapsed.TotalMilliseconds:0.0} ms (first build: {first})");
        check("the new menu builds", QuartzShell.Window != null, null);
        if(QuartzShell.Window == null) yield break;
        // Measured on Home whatever page the player left open (a moved page's build is logged with its own checks); Run's
        // finally puts back the stored page.
        if(QuartzShell.CurrentPage != CorePages.HomePageKey) QuartzShell.Go(CorePages.HomePageKey);
        string stored = QuartzHost.Host.Read("window." + QuartzShell.WindowId);
        check("a new menu built ahead and not shown stores no window rect", !first || stored == null, $"first={first} stored={stored}");
        yield return Frames(3);
        ScrollView scroll = ContentScroll;
        var was = scroll.generateVisualContent;
        double ms = -1;
        scroll.generateVisualContent = _ => {
            if(ms >= 0) return;
            ms = clock.Elapsed.TotalMilliseconds;
            MainCore.Log.Msg($"[perf] new menu first open {ms:0.0} ms (warm-up done: {WarmUp.Done})");
        };
        clock.Restart();
        FacetBridge.OpenNewMenu();
        yield return Frames(2);
        scroll.generateVisualContent = was;
        check("[perf] new menu first open is at most 50 ms", ms >= 0 && ms <= 50, $"ms={ms:0.0}");
        check("the new menu shows as a menu", FacetBridge.NewMenuVisible() && UICore.MenuShowing, Showing());
    }

    private static IEnumerator ShellWindow(Action<string, bool, string> check, Action<string> info) {
        bool At() {
            Rect panel = QuartzShell.Surface.Root.layout, r = QuartzShell.Window.Rect;
            return r.width > 0f && r.xMin >= 0f && r.yMin >= 0f && Mathf.Abs(r.center.x - panel.width / 2f) <= 2f && Mathf.Abs(r.center.y - panel.height / 2f) <= 2f;
        }
        // The rect lands on the first tick that knows the panel's size.
        for(int i = 0; i < 10 && QuartzShell.FreshGeometry && !At(); i++) yield return null;
        bool at = At();
        string detail = $"rect={QuartzShell.Window.Rect} panel={QuartzShell.Surface.Root.layout.size}";
        if(QuartzShell.FreshGeometry) check("the new menu opens centred, inside the panel", at, detail);
        else info("new menu had saved geometry when built; initial rect not asserted: " + detail);
        VisualElement left = QuartzShell.Window.TitleBarLeft, logo = left.childCount > 0 ? left[0] : null;
        check("the title bar leads with the Quartz logo", logo?.name == "menu-logo" && logo.style.backgroundImage.value.sprite != null,
            $"first={logo?.name}");
        var expected = new List<string>();
        for(int g = 0; g < 3; g++)
            foreach(NavCategory c in NavRegistry.AllCategories)
                if(ShellModel.RailGroup(c.Key) == g && c.IsVisible && NavRegistry.PagesIn(c.Key).Count > 0)
                    expected.Add(QuartzHost.Host.Translate(QuartzShell.Label(c.LocaleKey, c.Title)));
        string[] shown = RailLabels().Select(l => l?.text).ToArray();
        int rules = RailScroll.contentContainer.Children().Count(e => e.name == "rule");
        check("the rail lists the visible categories in their three groups", expected.Count > 0 && shown.SequenceEqual(expected),
            $"shown={string.Join("|", shown)} want={string.Join("|", expected)}");
        check("the rail has two rules, and Tutorial and Credits are on it", rules == 2 && shown.Contains(QuartzHost.Host.Translate("TUTORIAL"))
            && shown.Contains(QuartzHost.Host.Translate("CREDITS")), $"rules={rules}");
    }

    private static IEnumerator ShellPages(Action<string, bool, string> check, Action<string> info) {
        QuartzShell.Go("visuals.effectremover");
        yield return Frames(1);
        string tab = SelectedTab(), fx = MainCore.Tr.Get("SECTION_EFFECT_REMOVER", "Effect Remover");
        check("Go opens Effect Remover, drawn in Facet, on its tab",
            QuartzShell.CurrentPage == "visuals.effectremover" && tab == fx && Body.Q(name: "FXRM_MODE") != null,
            $"page={QuartzShell.CurrentPage} tab={tab} want={fx} mode={Body.Q(name: "FXRM_MODE") != null}");
        int moved = 0, undrawn = 0;
        var failed = new List<string>();
        foreach(NavPage page in NavRegistry.AllVisible()) {
            if(ShellModel.RailGroup(page.CategoryKey) < 0) continue;
            QuartzShell.Go(page.Key);
            if(QuartzShell.CurrentPage != page.Key || AnyFailed()) failed.Add($"{page.Key}->{QuartzShell.CurrentPage}");
            if(QuartzShell.Moved.ContainsKey(page.Key)) moved++;
            else undrawn++;
        }
        info($"new menu pages: moved={moved} undrawn={undrawn}");
        check("every page on the rail opens in the new menu without a failed card", moved > 0 && failed.Count == 0,
            $"moved={moved} " + string.Join(", ", failed));
        yield return ShellHiddenCategory(check);
    }

    // A pointer click on a page tab leaves nothing in the tab row focused, so Facet's focus ring does not stay on it.
    private static IEnumerator ShellFocusRing(Action<string, bool, string> check) {
        QuartzShell.Go("overlay.general");
        yield return Frames(1);
        NavPage judgement = NavRegistry.ByKey("overlay.judgement");
        string label = judgement == null ? null : QuartzHost.Host.Translate(QuartzShell.Label(judgement.LocaleKey, judgement.Title));
        VisualElement row = QuartzShell.TabRow?.Element;
        Button tab = row?.Query<Button>().ToList().FirstOrDefault(b => b.text == label);
        if(tab != null) {
            Vector2 at = tab.worldBound.center;
            Pointer<PointerDownEvent>(tab, at);
            if(row!.focusController?.focusedElement != tab) tab.Focus();   // as a real click would: the check is on the pointer-up
            Pointer<PointerUpEvent>(tab, at);
            yield return Frames(2);
        }
        var focused = QuartzShell.TabRow?.Element?.focusController?.focusedElement as VisualElement;
        bool inRow = false;
        for(VisualElement e = focused; e != null && !inRow; e = e.parent) inRow = e == QuartzShell.TabRow?.Element;
        check("shell: a clicked page tab holds no focus after the click", tab != null && !inRow,
            $"tab={label} found={tab != null} focused={focused?.name ?? focused?.GetType().Name ?? "none"}");
    }

    // Focus that lands after the release (the panel handing it back to its last element, a page rebuilt under the click) is
    // dropped too while the pointer was the last input; after a key, focus stays and shows its ring.
    private static IEnumerator ShellFocusLate(Action<string, bool, string> check) {
        QuartzShell.Go("overlay.general");
        yield return Frames(1);
        VisualElement row = QuartzShell.TabRow?.Element;
        Button tab = row?.Query<Button>().ToList().LastOrDefault();
        bool late = false, kept = false;
        if(tab != null) {
            Vector2 at = tab.worldBound.center;
            Pointer<PointerDownEvent>(tab, at);
            Pointer<PointerUpEvent>(tab, at);
            yield return Frames(2);
            tab.Focus();
            yield return Frames(2);
            late = tab.focusController?.focusedElement != tab;
            VisualElement tree = tab.panel.visualTree;
            using(KeyDownEvent key = Pooled<KeyDownEvent>()) {
                key.target = tree;
                tree.SendEvent(key);
            }
            tab.Focus();
            yield return Frames(2);
            kept = tab.focusController?.focusedElement == tab;
            tab.Blur();
        }
        check("shell: focus given after a click is dropped, and kept after a key", tab != null && late && kept,
            $"found={tab != null} droppedAfterClick={late} keptAfterKey={kept}");
    }

    // Two run-scoped categories, one with a shown page and one whose only page is hidden: the second stays off the rail
    // and its page is no Go target. Both are removed again, and the rail rebuilt without them.
    private static IEnumerator ShellHiddenCategory(Action<string, bool, string> check) {
        const string owner = "selftest.rail";
        bool OnRail(string title) => RailLabels().Any(l => l?.text == QuartzHost.Host.Translate(QuartzShell.Label(null, title)));
        void Add(string key, string title, bool shown) {
            NavRegistry.AddCategory(new NavCategory { Key = key, Title = title, OwnerId = owner });
            NavRegistry.AddPage(new NavPage { Key = key + ".page", CategoryKey = key, Title = title, OwnerId = owner, Visible = () => shown, Build = _ => { } });
        }
        bool shownOn = false, hiddenOff = false, noGo = false, gone = false;
        string page = null;
        try {
            Add("selftest.shown", "Self-test shown", true);
            Add("selftest.hidden", "Self-test hidden", false);
            FacetBridge.OpenNewMenu();   // a category added since the last open joins the rail
            yield return Frames(1);
            shownOn = OnRail("Self-test shown");
            hiddenOff = !OnRail("Self-test hidden");
            string before = QuartzShell.CurrentPage;
            QuartzShell.Go("selftest.hidden.page");
            page = QuartzShell.CurrentPage;
            noGo = page == before;
        } finally {
            NavRegistry.RemoveOwner(owner);
            FacetBridge.OpenNewMenu();
        }
        yield return Frames(1);
        gone = !OnRail("Self-test shown");
        check("a category whose pages are all hidden stays off the rail, and its page is no Go target",
            shownOn && hiddenOff && noGo && gone, $"shown={shownOn} hiddenOff={hiddenOff} page={page} removed={gone}");
    }

    // The fixture page, drawn for the old menu: its title and a note that it cannot be drawn. Then another mod's shared layout
    // session hides the menu and its end reopens nothing; a Dismiss (a level launch) hides it and Reopen brings it back.
    private static IEnumerator ShellUndrawable(Action<string, bool, string> check) {
        const string page = FacetSelfTestFixture.PageKey;
        yield return FacetSelfTestFixture.Register();
        QuartzShell.Go(page);
        yield return Frames(1);
        string title = Body.Q(name: "menu-header")?.Q<Label>()?.text;
        string want = QuartzHost.Host.Translate(QuartzShell.Label("ADDON_SELF_TEST", FacetSelfTestFixture.Title));
        check("a page drawn for the old menu shows its title and the note that it cannot be drawn (fixture page)",
            QuartzShell.CurrentPage == page && Body.Q(name: "menu-undrawable") != null && title == want, $"page={QuartzShell.CurrentPage} title={title} want={want}");
        UICore.SetSharedLayout(true);
        bool shut = !FacetBridge.NewMenuVisible();
        UICore.SetSharedLayout(false);
        yield return Frames(2);
        check("a shared layout session hides the menu, and its end does not reopen it", shut && !FacetBridge.NewMenuVisible(), $"shut={shut} {Showing()}");
        FacetBridge.OpenNewMenu();
        yield return Frames(1);
        UICore.Dismiss();
        yield return Frames(2);
        bool dismissed = !FacetBridge.NewMenuVisible();
        UICore.Reopen();
        yield return Frames(2);
        check("Dismiss hides the menu and Reopen brings it back", dismissed && FacetBridge.NewMenuVisible(), $"dismissed={dismissed} {Showing()}");
        yield return FacetSelfTestFixture.Unregister();
    }

    // A feature paused and resumed under its open page keeps its tab and its rows.
    private static IEnumerator ShellFeatureFlip(Action<string, bool, string> check) {
        const string id = "ottoicon";
        bool was = FeatureService.IsEnabled(id), had = FeatureService.State.Features.TryGetValue(id, out bool stored);
        try {
            if(!was) {
                FeatureService.SetEnabled(id, true);
                yield return Frames(3);
            }
            string key = NavRegistry.KeyFor(FeaturePages.StateFor(id));
            QuartzShell.Go(CorePages.SettingsPageKey);
            yield return Frames(3);
            ContentScroll.scrollOffset = new Vector2(0f, ContentScroll.contentContainer.layout.height);
            yield return Frames(1);
            float scrolled = ContentScroll.scrollOffset.y;
            QuartzShell.Go(CorePages.FeaturesPageKey);
            yield return Frames(3);
            check("another page opens at its top, whatever the last one was scrolled to", scrolled > 0f && ContentScroll.scrollOffset.y == 0f,
                $"last={scrolled:0} now={ContentScroll.scrollOffset.y:0}");
            check("a lit tile has no bar at its left", Body.Query<VisualElement>().ToList().Where(e => e.name?.StartsWith("menu-feature-") == true)
                .All(t => t.Children().All(c => c.style.position.value != Position.Absolute || c.resolvedStyle.display == DisplayStyle.None)), null);
            Button[] bar = [.. new[] { "suggest", "report", "close" }.Select(n => QuartzShell.Window.Root.Q<Button>(n))];
            check("Suggest and Report stand side by side in the sidebar's foot, alike, and Close stays in the title bar",
                bar.All(b => b != null) && bar[0].parent?.name == "menu-feedback" && bar[1].parent == bar[0].parent
                && bar[0].resolvedStyle.height == bar[1].resolvedStyle.height && Mathf.Abs(bar[0].resolvedStyle.width - bar[1].resolvedStyle.width) <= 1f
                && bar[2].resolvedStyle.paddingTop == 0f && !bar[0].parent.Contains(bar[2]),
                string.Join(" ", bar.Select(b => b == null ? "null" : $"{b.parent?.name}:{b.resolvedStyle.width:0}x{b.resolvedStyle.height:0}")));
            check("the title bar's Close is in the player's language", QuartzHost.Translate("Close") == MainCore.Tr.Get("CLOSE", "Close"), QuartzHost.Translate("Close"));
            QuartzShell.Go(key);
            yield return Frames(1);
            FeatureService.SetActive(id, false);
            // The switch follows on the next refresh, every 100 ms.
            for(float t0 = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t0 < 0.5f && !(Body.Q(name: "SECTION_OTTO_ICON-input") is { } s && Shows(s, false));)
                yield return null;
            NavPage now = NavRegistry.ByKey(QuartzShell.CurrentPage);
            VisualElement track = Body.Q(name: "SECTION_OTTO_ICON-input");
            string tab = SelectedTab(), label = now == null ? null : QuartzHost.Host.Translate(QuartzShell.Label(now.LocaleKey, now.Title));
            bool off = track != null && Shows(track, false), failed = AnyFailed();
            check("pausing a feature keeps its page open with the switch off",
                now?.Key == key && FeaturePages.FeatureOf(now) == id && tab == label && off && !failed,
                $"from={key} page={QuartzShell.CurrentPage} tab={tab} want={label} off={off} bg={track?.style.backgroundColor} failed={failed}");
            FeatureService.SetActive(id, true);
            yield return Frames(3);
            check("resuming it leaves the same page open",
                QuartzShell.CurrentPage == key && Body.Q(name: "SECTION_OTTO_ICON") != null && Body.Q(name: "menu-classic") == null && !AnyFailed(),
                $"page={QuartzShell.CurrentPage} want={key}");
        } finally {
            RestoreFeature(id, was, had, stored);
        }
        yield return Frames(3);
    }

    // The page it showed, and Home when the stored page is gone.
    private static IEnumerator ShellLastPage(Action<string, bool, string> check) {
        QuartzShell.Go("visuals.effectremover");
        string page = QuartzShell.CurrentPage;
        QuartzShell.Hide();
        yield return Frames(1);
        FacetBridge.OpenNewMenu();
        yield return Frames(1);
        string stored = QuartzHost.Host.Read(QuartzShell.PageStore);
        check("the new menu reopens on the page it showed, and stores it",
            page == "visuals.effectremover" && QuartzShell.CurrentPage == page && stored == page, $"page={QuartzShell.CurrentPage} stored={stored}");
        QuartzShell.Hide();
        QuartzHost.Host.Write(QuartzShell.PageStore, "nope.page");
        QuartzHost.Shutdown();   // QuartzShell.Shutdown alone would leave its surface undisposed
        FacetBridge.OpenNewMenu();
        yield return Frames(2);
        check("a stored page that is gone opens Home", FacetBridge.NewMenuVisible() && QuartzShell.CurrentPage == CorePages.HomePageKey, Showing());
    }

    // The rail and the open page relabel in the same frame; Chinese draws.
    private static IEnumerator ShellLanguage(Action<string, bool, string> check) {
        QuartzShell.Go("profiles.main");
        NavCategory overlay = NavRegistry.Category("overlay");
        string before = QuartzHost.Host.Translate(QuartzShell.Label(overlay.LocaleKey, overlay.Title));
        Label rail = RailLabels().FirstOrDefault(l => l?.text == before), head = Body.Q(name: "menu-header")?.Q<Label>();
        if(rail == null || head == null) { check("language: the Overlay rail entry and a page title", false, $"rail={rail != null} head={head != null}"); yield break; }
        string was = MainCore.Tr.Language;
        var results = new List<(string name, bool ok, string detail)>();
        try {
            foreach(string lang in new[] { "ko-KR", "zh-CN" }) {
                MainCore.Tr.Language = lang;
                string want = MainCore.Tr.Get("OVERLAY", "Overlay"), title = MainCore.Tr.Get("PROFILES", "Profiles");
                int frames = 0;
                for(; frames < 30 && rail.text != want; frames++) yield return null;
                bool same = head.text == title;   // read in the frame the rail relabelled
                bool draws = lang != "zh-CN" || Fonts.Has(Fonts.Regular(QuartzHost.Host), rail.text);
                results.Add(($"language {lang}: the rail and the page relabel in one frame{(lang == "zh-CN" ? ", and draw" : "")}",
                    rail.text == want && same && draws, $"rail={rail.text} want={want} head={head.text} title={title} frames={frames} draws={draws}"));
            }
        } finally {
            MainCore.Tr.Language = was;
        }
        for(int i = 0; i < 30 && rail.text != before; i++) yield return null;
        foreach(var r in results) check(r.name, r.ok, r.detail);
    }

    // Two mods ticking the wheel in one frame scroll one notch: at once with smooth scrolling off, and with it on once the
    // glide has settled (nothing moves in the step's own frame). The glide is 200 ms whatever the player's animation duration.
    // The page must overflow by a notch, whichever features the player has on: Settings, in a window at its minimum height.
    private static IEnumerator ShellWheel(Action<string, bool, string> check) {
        Rect rect = QuartzShell.Window.Rect;
        Action restore = PrismBridge.KeepPrismConfig();
        QuartzShell.Window.Rect = new Rect(rect.x, rect.y, rect.width, global::Facet.Window.MinHeight);
        try {
            QuartzShell.Go(CorePages.SettingsPageKey);
            yield return Frames(3);
            ScrollView sv = ContentScroll;
            foreach(bool on in new[] { false, true }) {
                SmoothSwitch(on);
                sv.scrollOffset = Vector2.zero;
                yield return Frames(1);
                float before = sv.scrollOffset.y, speed = global::Facet.Anim.Speed;
                global::Facet.Anim.Speed = 1f;
                FacetBridge.TickWheel(ScreenCentre(sv), -1f);
                FacetBridge.TickWheel(ScreenCentre(sv), -1f);
                global::Facet.Anim.Speed = speed;
                float now = sv.scrollOffset.y - before;
                if(on) yield return WaitGlide();
                float moved = sv.scrollOffset.y - before;
                // One notch in the page's own px: Scroll Speed in classic canvas px, brought to this window's scale.
                float notch = MainCore.Conf.ScrollSpeed * ClassicPx / (PanelPx(sv) * QuartzShell.Window.Scale);
                if(on) check("smooth scrolling on: two wheel ticks in one frame glide the new menu one notch, nothing in that frame",
                    Mathf.Abs(now) < 0.5f && Mathf.Abs(moved - notch) < 0.5f, $"in its frame={now:0.#} settled={moved:0.#} notch={notch:0.#}");
                else check("two wheel ticks in one frame scroll the new menu one notch", Mathf.Abs(moved - notch) < 0.5f, $"moved={moved:0.#} notch={notch:0.#}");
            }
        } finally {
            QuartzShell.Window.Rect = rect;
            restore();
            PrismBridge.Tick();
        }
    }

    // Screen px per panel px, and per px of the unit Scroll Speed counts in: a 1920-wide canvas scaled by UI scale (the old
    // classic menu's), see QuartzHost.WheelSpeed.
    private static float PanelPx(VisualElement e) => Screen.width / e.panel.visualTree.layout.width;
    // Screen px per classic canvas px: the classic menu's CanvasScaler matched 1920x1080 / UI scale half by width, half by
    // height (UICore.TryGetCanvasSize), so off 16:9 neither the width nor the height alone gives it.
    private static float ClassicPx {
        get {
            float ui = MainCore.Conf.UIScale <= 0f ? 1f : MainCore.Conf.UIScale;
            return Mathf.Sqrt(Screen.width * ui / UICore.ReferenceResolution.x * (Screen.height * ui / UICore.ReferenceResolution.y));
        }
    }
    private static Vector2 ScreenCentre(VisualElement e) {
        Vector2 centre = e.worldBound.center;
        float k = PanelPx(e);
        return new Vector2(centre.x * k, Screen.height - (centre.y * k));   // panel y runs down
    }

    // A wheel unit moves the page as far on screen as the classic menu at the same Scroll Speed, a trackpad's tenth a
    // tenth of that, and a changed Scroll Speed shows on the next scroll. Smooth scrolling off, the step lands in its own
    // frame; on, it glides there: a quarter into the 200 ms glide the page is strictly between start and target (a frame
    // that ran past the glide's end re-runs the step once), and once settled it has moved the same distance.
    private static IEnumerator ShellWheelSpeed(Action<string, bool, string> check) {
        float speed = MainCore.Conf.ScrollSpeed;
        Rect rect = QuartzShell.Window.Rect;
        Action restore = PrismBridge.KeepPrismConfig();
        QuartzShell.Window.Rect = new Rect(rect.x, rect.y, rect.width, global::Facet.Window.MinHeight);
        try {
            QuartzShell.Go(CorePages.SettingsPageKey);
            yield return Frames(3);
            ScrollView sv = ContentScroll;
            (string name, float s, float delta)[] steps = [
                ("a wheel notch moves the new menu as far on screen as the classic menu (Scroll Speed 80)", 80f, 1f),
                ("...a trackpad's 0.1 a tenth of that", 80f, 0.1f),
                ("...and Scroll Speed 160 twice as far, on the next scroll", 160f, 1f),
            ];
            foreach(bool on in new[] { false, true }) {
                SmoothSwitch(on);
                foreach(var (name, s, delta) in steps) {
                    MainCore.Conf.ScrollSpeed = s;
                    float now = 0f, mid = float.NaN, moved = 0f;
                    for(int run = 0; run < 2 && float.IsNaN(mid); run++) {
                        sv.scrollOffset = Vector2.zero;
                        yield return Frames(1);
                        float top = sv.contentContainer.worldBound.y, start = Time.realtimeSinceStartup, anim = global::Facet.Anim.Speed;
                        global::Facet.Anim.Speed = 1f;
                        FacetBridge.TickWheel(ScreenCentre(sv), -delta);
                        global::Facet.Anim.Speed = anim;
                        now = sv.scrollOffset.y;
                        if(on) {
                            while(Time.realtimeSinceStartup - start < 0.05f) yield return null;
                            if(Time.realtimeSinceStartup - start < 0.2f) mid = sv.scrollOffset.y;
                            yield return WaitGlide();
                        } else {
                            mid = now;
                            yield return Frames(1);
                        }
                        moved = (top - sv.contentContainer.worldBound.y) * PanelPx(sv);
                    }
                    float want = s * delta * ClassicPx, end = sv.scrollOffset.y, step = want / (PanelPx(sv) * QuartzShell.Window.Scale);
                    string d = $"moved={moved:0.0} want={want:0.0} screen px; page px: in its frame={now:0.##} a quarter in={mid:0.##} settled={end:0.##}";
                    if(on) check("smooth scrolling on: " + name + ", gliding there",
                        Mathf.Abs(now) < 0.01f && mid > 0.01f && mid < end - 0.01f && Mathf.Abs(moved - want) <= 1f, d);
                    else check(name + ", in its own frame (smooth scrolling off)", Mathf.Abs(now - step) < 0.5f && Mathf.Abs(moved - want) <= 1f, d);
                }
            }
        } finally {
            MainCore.Conf.ScrollSpeed = speed;
            QuartzShell.Window.Rect = rect;
            restore();
            PrismBridge.Tick();
        }
    }

    private static IEnumerator ShellClosedCost(Action<string, bool, string> check) {
        QuartzShell.Hide();
        // The search index prebuild steps in the hidden menu's tick until it ends; the closed cost is the one after it.
        for(float t0 = Time.realtimeSinceStartup; !QuartzShell.SearchPrebuilt && Time.realtimeSinceStartup - t0 < 10f;) yield return null;
        yield return Frames(1);
        const int n = 600;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for(int i = 0; i < n; i++) FacetBridge.TickNewMenu();
        double us = clock.Elapsed.TotalMilliseconds * 1000.0 / n;
        MainCore.Log.Msg($"[perf] closed tick mean {us:0.000} µs");
        check("[perf] closed tick mean is at most 2 µs", us <= 2.0, $"mean={us:0.000} µs");
    }
}
#endif
