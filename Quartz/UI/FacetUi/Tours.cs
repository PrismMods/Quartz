#if !IL2CPP
using Facet;
using Quartz.Core;
using Quartz.Features;
using Quartz.UI.Nav;
using Quartz.UI.Tour;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
/// <summary>
/// The new menu's guided tours: the classic tours' ids, order, texts and stored progress, each step a popup under the row it is
/// about. Steps about parts only the classic menu has are left out.
/// </summary>
internal static class Tours {
    /// <summary>One popup: its Lang keys, the page it opens and the element on it that it points at (null: the page's header).</summary>
    internal sealed class Step(string title, string body, string page, string target = null) {
        internal string Title { get; } = title;
        internal string Body { get; } = body;
        internal string Page { get; } = page;
        internal string Target { get; } = target;
    }
    /// <summary>Id is a page key for a page's own tour, which starts by itself on the first visit when Auto.</summary>
    internal sealed class Tour(string id, string feature, bool auto, params Step[] steps) {
        internal string Id { get; } = id;
        internal string Feature { get; } = feature;
        internal bool Auto { get; } = auto;
        internal Step[] Steps { get; } = steps;
        internal string Key => "TOURS_" + Id.Replace('.', '_').ToUpperInvariant();
    }

    internal const string Basics = "basics";
    private const string Home = CorePages.HomePageKey, Features = CorePages.FeaturesPageKey, Settings = CorePages.SettingsPageKey;
    private static Step S(string id, string page, string target = null) => new("TOUR_" + id + "_TITLE", "TOUR_" + id + "_BODY", page, target);
    private static readonly Step Arrange = S("ARRANGE_HUB", Home, "menu-edit-layout");

    internal static readonly Tour[] All = [
        new(Basics, null, false, S("WELCOME", Home), S("SIDEBAR", Home), S("FEATURES", Features, "menu-features-toolbar"), S("SEARCH", Home),
            S("CONTROLS", Settings, "UI_SCALE"), S("HOLD", Home, "HOME_RESET_ALL"), Arrange, S("TUTORIAL", CorePages.TutorialPageKey)),
        new(Features, null, true, S("FP_TILES", Features, "menu-feature-overlay"), S("FP_OPEN", Features, "menu-feature-overlay"),
            S("FP_FILTER", Features, "menu-features-toolbar")),
        new(Settings, null, true, S("ST_SEARCH", Settings), S("ST_MENUKEY", Settings, "PRISM_MENU_HOTKEY"), S("ST_LANGUAGE", Settings, "LANGUAGE"),
            S("ST_SCALE", Settings, "UI_SCALE"), S("ST_ACCENT", Settings, "ACCENT_COLOR")),
        new("arrange", "overlay", false, Arrange,
            new Step("TOUR_RECOVER_TITLE", "DESC_REORGANIZE_RECOVER", "overlay.general", "REORGANIZE_RECOVER"),
            new Step("SAVEDPOS_OPEN", "DESC_SAVEDPOS_OPEN", "overlay.general", "SAVEDPOS_NAME")),
        new("overlay.panels", "panels", true, S("PN_INTRO", "overlay.panels"), S("PN_CREATE", "overlay.panels", "PANELS_CREATE"),
            S("PN_LIST", "overlay.panels", "PANELS_LIST")),
        new("overlay.keyviewer", "keyviewer", true, S("KVQ_LAYOUT", "overlay.keyviewer", "kvq-stock"), S("KVQ_BIND", "overlay.keyviewer", "KVQ_BIND"),
            S("KVQ_THEME", "overlay.keyviewer", "kvq-theme-quartz"), S("KVQ_ARRANGE", "overlay.keyviewer", "KVQ_ARRANGE")),
        new("overlay.combo", "combo", true, S("CB_INTRO", "overlay.combo"), S("CB_SIZE", "overlay.combo", "COMBO_MASTER_SIZE")),
        new("overlay.judgement", "judgement", true, S("JD_INTRO", "overlay.judgement"), S("JD_SIZE", "overlay.judgement", "JUDGEMENT_SIZE")),
        new("tweaks.optimizer", "optimizer", true, S("OPTIMIZER", "tweaks.optimizer"), S("OP_GC", "tweaks.optimizer", "OPT_SMOOTHGC")),
        new("profiles.main", null, true, S("PROFILES", "profiles.main"), S("PF_ADD", "profiles.main", "PROFILE_NAME"),
            S("PF_IMPORT", "profiles.main", "PROFILE_IMPORT")),
        new("import.main", null, true, S("IMPORT", "import.main"), S("IM_DO", "import.main")),
        new("tuf.levels", "tuf", true, S("TUF", "tuf.levels"), S("TF_TABS", "tuf.levels")),
        new("updates", null, false, S("UPDATES", Settings, "CHECK_FOR_UPDATES"), S("UP_CHANNEL", Settings, "UPDATE_CHANNEL_LABEL")),
    ];

    /// <summary>The self-tests walk the pages: no tour starts by itself under them.</summary>
    internal static bool Quiet { get; set; }
    internal static bool Running => tour != null;
    internal static int At => at;

    // A page's layout is ready a few frames after Go.
    private const int SettleFrames = 4;
    private static Tour tour;
    private static int at, wait;
    private static Popup card;
    private static string visited;

    internal static bool Exists(Tour t) => t.Feature == null || FeatureService.Find(t.Feature) != null;
    internal static bool Ready(Tour t) => Exists(t) && (t.Feature == null || FeatureService.IsEnabled(t.Feature)) && Shown(t.Steps[0].Page);
    internal static bool Done(string id) => id == Basics ? MainCore.Conf.TourDone : MainCore.Conf.TourSeen.Contains(id);

    private static bool Shown(string pageKey) =>
        NavRegistry.ByKey(pageKey) is { IsVisible: true } page && NavRegistry.Category(page.CategoryKey) is not { IsVisible: false };

    internal static void ResetProgress() {
        MainCore.Conf.TourDone = false;
        MainCore.Conf.TourSeen.Clear();
        MainCore.ConfMgr.RequestSave();
    }

    internal static void Start(Tour t) {
        End();
        if(!Ready(t)) return;
        tour = t;
        Show(0);
    }

    /// <summary>Per frame: a page opened for the first time starts its tour, and a step's popup opens once its page is laid out.</summary>
    internal static void Tick() {
        if(QuartzShell.Surface is not { Visible: true }) {
            visited = null;
            if(Running) End();
            return;
        }
        if(!Running) {
            Visit(QuartzShell.CurrentPage);
            return;
        }
        if(wait > 0) {
            if(--wait == 0) Open();
            return;
        }
        if(UnityEngine.Input.GetKeyDown(KeyCode.RightArrow) || UnityEngine.Input.GetKeyDown(KeyCode.Return)) Show(at + 1);
        else if(at > 0 && UnityEngine.Input.GetKeyDown(KeyCode.LeftArrow)) Show(at - 1);
    }

    private static void Visit(string page) {
        if(Quiet || page == null || page == visited) return;
#if !QUARTZ_KEYVIEWER
        if(QuartzShell.PoweredOff) return;
#endif
        visited = page;
        bool basics = TourProgress.ShouldAutoStart(MainCore.Conf.IsFirstRun, MainCore.Conf.TourDone);
        Tour own = Array.Find(All, t => t.Id == page);
        if(basics) Start(All[0]);
        else if(own != null && TourProgress.ShouldAutoStartPage(own.Auto && Ready(own), Done(own.Id), MainCore.Conf.PageTips, Running, false)) Start(own);
    }

    // Past the last step ends the tour; a step whose page is not on the sidebar is passed over.
    private static void Show(int step) {
        int way = step < at ? -1 : 1;
        while(step >= 0 && step < tour.Steps.Length && !Shown(tour.Steps[step].Page)) step += way;
        if(step < 0) return;
        Shut();
        if(step >= tour.Steps.Length) {
            End();
            return;
        }
        at = step;
        wait = SettleFrames;
        string page = tour.Steps[step].Page;
        if(QuartzShell.CurrentPage != page) QuartzShell.Go(page);
        visited = page;   // the tour opened it: its own tips wait for the next visit
    }

    private static VisualElement Target(Step s) {
        VisualElement root = QuartzShell.Window?.Root;
        VisualElement e = s.Target == null ? null : root?.Q(s.Target);
        return e is { panel: not null } && e.worldBound.height > 0f ? e : root?.Q("menu-header");
    }

    private static void Open() {
        Step s = tour.Steps[at];
        VisualElement target = Target(s);
        if(target == null) {
            End();
            return;
        }
        for(VisualElement e = target.parent; e != null; e = e.parent)
            if(e is ScrollView scroll) {
                scroll.ScrollTo(target);
                break;
            }
        card = Popup.Open(target, c => {
            Sizes sz = Theme.For(c).Sizes;
            c.style.width = 360f;
            c.style.paddingLeft = c.style.paddingRight = c.style.paddingTop = c.style.paddingBottom = sz.Pad;
            Ui.Text(c, s.Title, sz.Title).name = "menu-tour-title";
            string key = Keybind.Format((Keybind.KeyModifier)MainCore.Conf.ToggleModifier, (KeyCode)MainCore.Conf.ToggleKey);
            Label body = ShellRows.Wrapped(Ui.Text(c, QuartzHost.Translate(s.Body).Replace("{0}", key), null, Role.Text, true));
            body.style.marginTop = body.style.marginBottom = 2f * sz.Gap;
            VisualElement row = Ui.Row(c);
            Label count = Ui.Muted(row, string.Format(QuartzHost.Translate("TOUR_COUNTER"), at + 1, tour.Steps.Length), true);
            count.style.flexGrow = 1f;
            bool last = at == tour.Steps.Length - 1;
            if(!last) Ui.Btn(row, "TOUR_SKIP", End).name = "menu-tour-skip";
            if(at > 0) Ui.Btn(row, "TOUR_BACK", () => Show(at - 1)).name = "menu-tour-back";
            Button next = Ui.Btn(row, last ? "TOUR_FINISH" : "TOUR_NEXT", () => Show(at + 1));
            next.name = "menu-tour-next";
            next.style.marginRight = 0f;
            Paint.Look(next, Theme.For(next).Looks.AccentButton);
        }, Closed);
        if(card == null) End();
    }

    // Escape, a click outside or the menu closing ends the tour; a step's own Close does not come here (Shut clears card first).
    private static void Closed() {
        if(card != null) End();
    }

    private static void Shut() {
        Popup open = card;
        card = null;
        open?.Close();
    }

    // Skipped or finished, it has been seen: it does not start by itself again.
    internal static void End() {
        if(tour == null) return;
        string id = tour.Id;
        tour = null;
        (at, wait) = (0, 0);
        Shut();
        if(Quiet) return;
        if(id == Basics) MainCore.Conf.TourDone = true;
        else MainCore.Conf.TourSeen.Add(id);
        MainCore.ConfMgr.RequestSave();
        QuartzShell.Surface?.Refresh();
    }
}
#endif
