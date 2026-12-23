#if DEBUG && !QUARTZ_KEYVIEWER
using System.Collections;
using System.Reflection;
using Quartz.Features;
using Quartz.Prism;
using Quartz.UI.FacetUi.KeyViewerEditor;
using Quartz.UI.Nav;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
/// <summary>
/// The run under the marker facet-shots: pictures of the screens the player's notes showed, through Unity's own capture
/// (reflection: Quartz does not reference its module), into the temp folder's quartz-shots/, each logged with its path.
/// For a look by eye; one PASS per picture written.
/// </summary>
internal static partial class FacetSelfTestChecks {
    /// <summary>Writes the picture to a path instead of Unity's screen capture: the Unity editor, run without a window, has no screen.</summary>
    internal static Action<string> Capture { get; set; }

    internal static IEnumerator Shots(Action<string, bool, string> check, Action<string> info) {
        MethodInfo capture = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule")
            ?.GetMethod("CaptureScreenshot", [typeof(string)]);
        if(capture == null) { check("shots: Unity's capture is there", false, null); yield break; }
        string dir = Path.Combine(Path.GetTempPath(), "quartz-shots");
        Directory.CreateDirectory(dir);
        Type umm = Type.GetType("UnityModManagerNet.UnityModManager+UI, UnityModManager");
        object ui = umm?.GetProperty("Instance")?.GetValue(null);
        bool ummOpen = ui != null && umm!.GetProperty("Opened")?.GetValue(ui) is true;
        void Umm(bool open) => umm!.GetMethod("ToggleWindow", [typeof(bool)])?.Invoke(ui, [open]);
        IEnumerator Shot(string name) {
            for(float t0 = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t0 < 0.6f;) yield return null;   // past fades
            string file = Path.Combine(dir, name + ".png");
            if(File.Exists(file)) File.Delete(file);
            if(Capture != null) Capture(file);
            else capture.Invoke(null, [file]);
            for(float t0 = Time.realtimeSinceStartup; !File.Exists(file) && Time.realtimeSinceStartup - t0 < 3f;) yield return null;
            check($"shots: {name}", File.Exists(file), file);
        }
        IEnumerator Page(string name, string key, string scrollTo = null) {
            QuartzShell.Open(key);
            yield return Frames(3);
            yield return Shot(name);
            ScrollView sv = ContentScroll;
            VisualElement target = scrollTo == null ? null : Body.Q(scrollTo);
            if(target != null) {
                sv.ScrollTo(target);
                yield return Shot(name + "-" + scrollTo);
            } else if(sv.contentContainer.layout.height > sv.contentViewport.layout.height + 1f) {
                sv.scrollOffset = new Vector2(0f, sv.contentContainer.layout.height);
                yield return Shot(name + "-end");
            }
        }
        if(ummOpen) Umm(false);
        try {
            yield return Showcase(check, Shot, Page);
            yield return Page("02-panels", "overlay.panels");
            yield return Page("03-tuf-levels", "tuf.levels");
            yield return Page("04-tuf-settings", "tuf.settings");
            yield return Page("05-tuf-packs", "tuf.packs");
            // The packs list and an opened pack with both of its folders open, over the self-test's fixture: the bench has no
            // network, so the page above is the empty one.
            if(Quartz.Features.Tuf.TufPackService.Instance is { } packs) {
                packs.ForgetForTest();
                Quartz.Features.Tuf.TufPreviewCache.Clear();
                (tufPackFail, tufPackLevelsFail) = (null, null);
                tufJpeg ??= TufJpeg();
                Quartz.Core.SelfTestDoor.FetchPacks = (_, _, _, offset, _, _) => TufPackFetch(offset);
                Quartz.Core.SelfTestDoor.FetchPackLevels = (_, _) => TufPackTree();
                Quartz.Core.SelfTestDoor.Preview = _ => tufJpeg;
                QuartzShell.Open("tuf.settings");
                yield return Frames(2);
                QuartzShell.Open("tuf.packs");
                for(int i = 0; i < 90 && packs.Packs.Count == 0; i++) yield return null;
                yield return Frames(5);
                yield return Shot("05b-tuf-packs-list");
                if(packs.Packs.Count > 0) {
                    packs.OpenPack(packs.Packs[0]);
                    for(int i = 0; i < 90 && packs.PackLevels.Count == 0; i++) yield return null;
                    yield return Frames(5);
                    foreach(string folder in new[] { "tuf-folder-100", "tuf-folder-101" }) {
                        // Its row is drawn on the page's pass after the levels land.
                        for(float t1 = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t1 < 2f && PageContent().Q<Button>(folder) == null;) yield return null;
                        if(PageContent().Q<Button>(folder) is { } open) Submit(open);
                        for(float t0 = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t0 < 1f;) yield return null;   // well past the page's quarter-second pass
                    }
                    yield return Shot("05c-tuf-pack-open");
                    packs.ClosePack();
                    yield return Frames(2);
                }
                packs.ForgetForTest();
                Quartz.Features.Tuf.TufService.Instance?.ForgetForTest();
                Quartz.Features.Tuf.TufPreviewCache.Clear();
                TufPages.TufCards.Forget();
                Quartz.Core.SelfTestDoor.Defaults();
            }
            yield return Page("06-effect-remover", "visuals.effectremover", "FXRM_PLANET_ALL");
            yield return Edge(check, Shot);
            yield return Reel(check, Shot);
            // 12: a page tab after a pointer click (no focus ring).
            QuartzShell.Open("overlay.general");
            yield return Frames(3);
            NavPage judgement = NavRegistry.ByKey("overlay.judgement");
            string label = judgement == null ? null : QuartzHost.Host.Translate(QuartzShell.Label(judgement.LocaleKey, judgement.Title));
            Button tab = QuartzShell.TabRow?.Element?.Query<Button>().ToList().FirstOrDefault(b => b.text == label);
            if(tab != null) {
                Vector2 at = tab.worldBound.center;
                Pointer<PointerDownEvent>(tab, at);
                Pointer<PointerUpEvent>(tab, at);
            }
            yield return Shot("12-tab-after-click");
            QuartzShell.Hide();
            // 9-10: the shared layout editor's Undo/Redo and filter rail.
            PrismBridge.OpenLayoutEditor();
            yield return Frames(10);
            yield return Shot("09-10-layout-editor");
            // Its side panel, with the lowest overlay (the key viewer) picked by a click in its box.
            VisualElement layer = LayoutEditorProbe.ShownRoot()?.Q("layout-layer");
            VisualElement box = layer?.Query("layout-frame").ToList().OrderByDescending(b => b.worldBound.yMin).FirstOrDefault();
            if(box != null) {
                Vector2 at = new(box.worldBound.center.x, box.worldBound.yMin + 4f);
                Pointer<PointerDownEvent>(layer, at);
                Pointer<PointerUpEvent>(layer, at);
                yield return Frames(10);
                yield return Shot("09-11-layout-editor-panel");
                // Its X row is a slider (one undo step a drag), and the panel moves by a drag on itself.
                VisualElement root = LayoutEditorProbe.ShownRoot();
                TextField x = root?.Q<TextField>("layout-x");
                VisualElement slide = x?.parent, panel = root?.Q("layout-inspector");
                if(root != null && x != null && slide != null && panel != null) {
                    string was = x.value;
                    // The bar runs the row's whole width, or in a newer PrismLib.UI ends where the number begins.
                    float track = slide.worldBound.width, bar = x.worldBound.xMin - slide.worldBound.xMin;
                    Vector2 quarter = new(slide.worldBound.xMin + track * 0.25f, slide.worldBound.center.y);
                    Pointer<PointerDownEvent>(slide, quarter);
                    Pointer<PointerUpEvent>(slide, quarter);
                    yield return Frames(3);
                    float.TryParse(x.value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float now);
                    check("layout editor: a press a quarter along the X row puts the overlay a quarter across the screen",
                        Mathf.Min(Mathf.Abs(now - Screen.width * 0.25f), Mathf.Abs(now - Screen.width * 0.25f * track / Mathf.Max(1f, bar))) < Screen.width * 0.03f,
                        $"x={x.value} was={was} screen={Screen.width} bar={bar / track:0.00}");
                    if(root.Q<Button>("layout-undo") is { } undo) Submit(undo);
                    yield return Frames(3);
                    check("layout editor: one undo takes that slide back", root.Q<TextField>("layout-x")?.value == was, $"x={root.Q<TextField>("layout-x")?.value} was={was}");
                    Vector2 from = panel.worldBound.position, hold = from + new Vector2(8f, 8f);
                    Pointer<PointerDownEvent>(panel, hold);
                    Pointer<PointerMoveEvent>(panel, hold + new Vector2(240f, 120f));
                    Pointer<PointerUpEvent>(panel, hold + new Vector2(240f, 120f));
                    yield return Frames(3);
                    Vector2 moved = panel.worldBound.position - from;
                    check("layout editor: a drag on the panel moves it", Mathf.Abs(moved.x - 240f) < 2f && Mathf.Abs(moved.y - 120f) < 2f, $"moved={moved}");
                    yield return Shot("09-12-layout-editor-panel-moved");
                }
            }
            PrismBridge.CloseLayoutEditor();
            yield return Frames(5);
        } finally {
            QuartzShell.Hide();
            if(ummOpen) Umm(true);
        }
        // 11: the hotkey's shortcut menu (the hub look), as built and on Facet's look in Korean.
        yield return ShortcutShots(info);
    }

    // 21-22: the credits with the animation off and on, the window's flight in, and each of the reel's pages played out.
    private static IEnumerator Reel(Action<string, bool, string> check, Func<string, IEnumerator> shot) {
        bool wanted = Quartz.Core.MainCore.Conf.CreditsAnimation;
        Rect home = QuartzShell.Window.Rect;
        IEnumerator Wait(float seconds) {
            for(float t0 = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t0 < seconds;) yield return null;
        }
        try {
            CreditsReel.CreditsReel.Plain = false;
            Quartz.Core.MainCore.Conf.CreditsAnimation = false;
            QuartzShell.Open("overlay.general");
            yield return Frames(2);
            QuartzShell.Open(CreditsReel.CreditsReel.PageKey);
            yield return Frames(3);
            check("credits: with the animation off the page is the plain list",
                Body.Q(CreditsReel.CreditsReel.Name) == null && Body.Q<Label>("CREDITS_TEAM_BODY") != null, null);
            Quartz.Core.MainCore.Conf.CreditsAnimation = true;
            QuartzShell.Open("overlay.general");
            yield return Frames(2);
            QuartzShell.Open(CreditsReel.CreditsReel.PageKey);
            yield return Frames(4);
            VisualElement sections = Body.Q(CreditsReel.CreditsReel.Name)?.Q("Sections");
            check("credits: with the animation on the page is the reel of seven sections", sections?.childCount == 7, $"{sections?.childCount}");
            check("credits: the first showing takes the window", CreditsReel.ReelIntro.Busy, null);
            yield return shot("21-credits-intro-1");
            yield return Wait(0.8f);
            yield return shot("21-credits-intro-2");
            yield return Wait(0.5f);
            yield return shot("21-credits-intro-3");
            yield return Wait(1.2f);
            yield return shot("21-credits-intro-4");
            for(int i = 0; i < 7; i++) {
                CreditsReel.CreditsReel.Jump(i);
                yield return Frames(3);
                yield return shot("22-credits-reel-" + i);
            }
            Rect now = QuartzShell.Window.Rect;
            check("credits: the window has its own size again once the reel is jumped to", !CreditsReel.ReelIntro.Busy
                && Mathf.Abs(now.width - home.width) < 1f && Mathf.Abs(now.height - home.height) < 1f, $"{now} was {home}");
            QuartzShell.Open("overlay.general");
            yield return Wait(1.6f);
            VisualElement rail = ClassicRows.Rail;
            check("credits: off the page the rail is back", rail != null && rail.enabledSelf && rail.style.opacity != 0f && rail.style.translate.value.x.value == 0f, $"{rail?.style.opacity.value}");
        } finally {
            CreditsReel.CreditsReel.Plain = true;
            Quartz.Core.MainCore.Conf.CreditsAnimation = wanted;
            QuartzShell.Window.Rect = home;
        }
    }

    // 13-14: the border's scroll thumb (halfway down a long page), and the light that takes its place while something loads.
    private static IEnumerator Edge(Action<string, bool, string> check, Func<string, IEnumerator> shot) {
        QuartzShell.Open("tweaks.optimizer");
        yield return Frames(3);
        try {
            ScrollView sv = ContentScroll;
            sv.scrollOffset = new Vector2(0f, (sv.contentContainer.layout.height - sv.contentViewport.layout.height) / 2f);
            WindowEdge.Shown = (sv, false);
            yield return shot("13-scroll-thumb");
            check("edge: the border shows the page's place, and the page's own bar is hidden",
                WindowEdge.ThumbAlpha > 0.9f && !WindowEdge.Lit && sv.verticalScroller.resolvedStyle.opacity == 0f,
                $"thumb={WindowEdge.ThumbAlpha} lit={WindowEdge.Lit} bar={sv.verticalScroller.resolvedStyle.opacity}");
            WindowEdge.Shown = (sv, true);
            yield return shot("14-loading-light");
            check("edge: loading lights the border and takes the thumb away", WindowEdge.Lit && WindowEdge.ThumbAlpha < 0.1f,
                $"thumb={WindowEdge.ThumbAlpha} lit={WindowEdge.Lit}");
            WindowEdge.Shown = default;
            for(float t0 = Time.realtimeSinceStartup; WindowEdge.Lit && Time.realtimeSinceStartup - t0 < 4f;) yield return null;
            check("edge: the light runs out once nothing loads", !WindowEdge.Lit || Utility.LoadingState.Busy, $"lit={WindowEdge.Lit}");
        } finally { WindowEdge.Shown = default; }
    }

    // 00: the menu's main screens, for a look at the new layout. A page whose feature is off is turned on for the run only;
    // every switch, the selection, the rail's fold and every popup are put back after.
    private static IEnumerator Showcase(Action<string, bool, string> check, Func<string, IEnumerator> shot,
        Func<string, string, string, IEnumerator> page) {
        var was = FeatureService.Features.ToDictionary(h => h.Id, h => h.Enabled);
        IEnumerator On(string key) {
            string id = FeaturePages.FeatureOf(NavRegistry.ByKey(key));
            if(id != null && !FeatureService.IsEnabled(id)) {
                FeatureService.SetEnabledForRun(id, true);
                yield return Frames(3);
            }
        }
        IEnumerator Shown(string name, string key) {
            yield return On(key);
            yield return page(name, key, null);
        }
        try {
            yield return Shown("00a-home", CorePages.HomePageKey);
            yield return Shown("00b-features", CorePages.FeaturesPageKey);
            yield return Shown("00c-settings", CorePages.SettingsPageKey);

            yield return On(KvEditorPage.PageKey);
            QuartzShell.Open(KvEditorPage.PageKey);
            yield return Frames(5);
            if(!KvEditorDoor.Usable || !KvEditorDoor.Live) {
                check("shots: the key viewer editor is on its page", false, $"usable={KvEditorDoor.Usable} live={KvEditorDoor.Live}");
            } else {
                ScrollView sv = ContentScroll;
                sv.scrollOffset = Vector2.zero;
                yield return shot("00d-keyviewer");
                try {
                    if(KvShowcaseSelect()) yield return shot("00e-keyviewer-key-selected");
                } finally { KvShowcaseClear(); }
                yield return Frames(3);
                try {
                    KvShowcaseMenu(1);   // Edit
                    yield return shot("00f-keyviewer-menu-bar");
                } finally { global::Facet.Popup.CloseAll(); }
                float end = sv.contentContainer.layout.height - sv.contentViewport.layout.height;
                if(end > 1f) {
                    sv.scrollOffset = new Vector2(0f, end / 2f);
                    yield return shot("00g-keyviewer-settings-mid");
                    sv.scrollOffset = new Vector2(0f, end);
                    yield return shot("00h-keyviewer-settings-end");
                    sv.scrollOffset = Vector2.zero;
                }
                QuartzShell.Hide();
                yield return Frames(3);
                try {
                    FacetBridge.OpenKvSwitcher();
                    yield return shot("00i-layouts-switcher");
                } finally { FacetBridge.HideKvSwitcher(); }
            }
            QuartzShell.Hide();
            yield return Frames(3);

            try {
                FacetBridge.OpenShortcut();
                yield return shot("00j-shortcut-menu");
            } finally { FacetBridge.HideShortcut(); }
            yield return Frames(3);

            // The rail folded to its icon strip, set on the Nav itself: the player's kept fold is never written.
            QuartzShell.Open(CorePages.HomePageKey);
            yield return Frames(3);
            global::Facet.Nav nav = QuartzShell.Nav;
            bool folded = nav?.Compact ?? true;
            try {
                if(nav != null) nav.Compact = true;
                yield return shot("00k-sidebar-folded");
            } finally { if(nav != null) nav.Compact = folded; }
            yield return Frames(3);

            yield return Shown("00l-overlay-general", "overlay.general");
            yield return Shown("00m-overlay-judgement", "overlay.judgement");
            yield return Shown("00n-overlay-progressbar", "overlay.progressbar");
            yield return Shown("00o-gameplay-practice", "gameplay.practice");

            // Every other page, by its key, with every feature on so that none is missing.
            foreach(FeatureService.Handle h in FeatureService.Features)
                if(!h.Enabled) FeatureService.SetEnabledForRun(h.Id, true);
            yield return Frames(5);
            string[] had = [CorePages.HomePageKey, CorePages.FeaturesPageKey, CorePages.SettingsPageKey, KvEditorPage.PageKey, "overlay.general", "overlay.judgement",
                "overlay.progressbar", "gameplay.practice", "overlay.panels", "tuf.levels", "tuf.settings", "tuf.packs", "visuals.effectremover"];
            foreach(NavPage p in NavRegistry.AllVisible().Where(p => !had.Contains(p.Key)).ToList())
                yield return page("20-" + p.Key.Replace('.', '-'), p.Key, null);

            // What opens over a page: search results, a dropdown's list and the Report form (opened only: Send is never pressed).
            QuartzShell.Open(CorePages.SettingsPageKey);
            yield return Frames(3);
            QuartzShell.Nav.Filter(QuartzHost.Translate("LANGUAGE"));
            yield return shot("30-search-results");
            QuartzShell.Nav.Filter("");
            yield return Frames(3);
            Button pick = Body.Q<Button>("LANGUAGE-input");
            if(pick != null) { Submit(pick); yield return shot("31-dropdown-open"); global::Facet.Popup.CloseAll(); }
            Button report = QuartzShell.Window.Root.Q<Button>("report");
            if(report != null) { Submit(report); yield return shot("32-report-form"); }
        } finally {
            global::Facet.Popup.CloseAll();
            QuartzShell.Hide();
            foreach(FeatureService.Handle h in FeatureService.Features)   // a dependency turned on with a feature goes back too
                if(was.TryGetValue(h.Id, out bool on) && h.Enabled != on) FeatureService.SetEnabledForRun(h.Id, on);
        }
        yield return Frames(3);
    }

    // The editor's own selection, as the key viewer checks make it: the first element, so the inspector shows its settings.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool KvShowcaseSelect() {
        var items = KvEditorPage.Model.Elements();
        if(items == null || items.Count == 0) return false;
        KvSelect(items[0]);
        return true;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void KvShowcaseClear() => KvEditorPage.Editor?.Canvas.Clear();

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void KvShowcaseMenu(int menu) => KvEditorPage.Editor?.Menu.Open(menu);
}
#endif
