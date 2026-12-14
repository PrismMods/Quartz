using Quartz.Core;
using Quartz.Features;
using Quartz.UI.Nav;
using UnityEngine;
namespace Quartz.UI.Tour;
internal static class TourScripts {
    private const string KeyViewerPage = TourCatalog.KeyViewerPage;
    private static bool CoreNav() => !Info.KeyViewerOnly;
    internal static void RegisterDefaults(TourRegistry<TourDef> registry) {
        registry.Register(Def(TourCatalog.Basics, 0, false, "Basics",
            "The essentials: the menu key, the sidebar, search and changing settings.",
            null, null, Main));
        registry.Register(Def(CorePages.FeaturesPageKey, 10, true, "Features",
            "Turn features on and off and open their settings.",
            null, CoreNav, Features));
        registry.Register(Def(CorePages.SettingsPageKey, 20, true, "Settings & search",
            "Find any setting, change the menu key, language and size.",
            null, CoreNav, Settings));
        registry.Register(Def(TourCatalog.Arrange, 30, true, "Arrange overlays",
            "Move, resize and recover overlays on the arrange screen.",
            "overlay", null, Reorganize));
        registry.Register(Def(KeyViewerPage, 40, false, "Key Viewer",
            "Build a key layout in the editor and bind its keys.",
            "keyviewer", null, KeyViewer));
        registry.Register(Def("overlay.panels", 50, true, "Panels",
            "Show live stats like accuracy and BPM in boxes on screen.",
            "panels", null, Panels));
        registry.Register(Def("overlay.combo", 60, true, "Combo",
            "Set up the combo counter and its pulse.",
            "combo", null, Combo));
        registry.Register(Def("overlay.judgement", 70, true, "Judgement",
            "Set up the per-hit judgement counts.",
            "judgement", null, Judgement));
        registry.Register(Def("tweaks.optimizer", 80, true, "Optimizer",
            "Switches that cut stutter and memory use.",
            "optimizer", null, Optimizer));
        registry.Register(Def("profiles.main", 90, true, "Profiles",
            "Keep separate sets of settings and switch between them.",
            null, CoreNav, Profiles));
        registry.Register(Def("import.main", 100, true, "Import",
            "Copy your settings over from another mod.",
            null, CoreNav, Import));
        registry.Register(Def("tuf.levels", 110, true, "TUF",
            "Browse, download and play TUF levels in the game.",
            "tuf", null, Tuf));
        registry.Register(Def(TourCatalog.Updates, 120, false, "Updates",
            "How Quartz updates itself, and how to pick a channel.",
            null, static () => TourTargets.PageAvailable(CorePages.SettingsPageKey), Updates));
    }
    internal static IReadOnlyList<TourStep> Main() => [
        Step("welcome", "Welcome to Quartz",
            "Quartz adds overlays, a key viewer and gameplay tools to the game. Press {0} any time to open or close it. Enter or → goes on, ← goes back, Esc skips the tour.",
            when: CoreNav),
        Step("welcome_kv", "Welcome to Quartz Key Viewer",
            "It shows the keys you press on screen while you play. Press {0} any time to open or close it. Enter or → goes on, ← goes back, Esc skips the tour.",
            when: static () => Info.KeyViewerOnly),
        Step("sidebar", "Sidebar",
            "Every page lives in the sidebar. Hover it to see the names; pages with more than one part show tabs along the top.",
            when: static () => !UICore.ShellNavHidden,
            enter: static () => TourTargets.Go(CorePages.HomePageKey),
            target: static () => UICore.Menu),
        Step("features", "Features",
            "Click a feature to turn it on or off, and its gear to open its settings. Hover a feature to see what it does.",
            when: static () => TourTargets.PageAvailable(CorePages.FeaturesPageKey),
            enter: static () => TourTargets.Go(CorePages.FeaturesPageKey),
            target: static () => TourTargets.OnPage(CorePages.FeaturesPageKey, static p => TourTargets.NamedPrefix(p, "Card_"))),
        Step("search", "Search",
            "Type here to find any setting by name. Up/Down picks a result and Enter jumps to it.",
            when: static () => !UICore.ShellNavHidden,
            enter: static () => TourTargets.Go(CorePages.HomePageKey),
            target: SearchBox),
        Step("controls", "Changing settings",
            "Drag a slider or click a toggle to change it. Middle-click a setting to put it back to its default; a dot at its top-left means it was changed. Right-click a toggle to give it its own hotkey.",
            when: static () => TourTargets.PageAvailable(CorePages.SettingsPageKey),
            enter: static () => TourTargets.Go(CorePages.SettingsPageKey),
            target: static () => TourTargets.OnPage(CorePages.SettingsPageKey, static p => TourTargets.Labeled(p, "UI_SCALE"))),
        Step("hold", "Hold to confirm",
            "Buttons that can't be undone, like these resets, have to be held until they fill up. A quick click does nothing.",
            when: static () => TourTargets.PageAvailable(CorePages.HomePageKey),
            enter: static () => TourTargets.Go(CorePages.HomePageKey),
            target: static () => TourTargets.OnPage(CorePages.HomePageKey, static p => TourTargets.Labeled(p, "HOME_RESET_ALL"))),
        Arrange(),
        Step("tutorial", "More tours",
            "That's the basics. The Tutorial page has a short tour for every part of Quartz, and each page shows its own tips the first time you open it.",
            when: static () => TourTargets.PageAvailable(CorePages.TutorialPageKey),
            enter: static () => TourTargets.Go(CorePages.TutorialPageKey),
            target: PageArea(CorePages.TutorialPageKey)),
    ];
    internal static IReadOnlyList<TourStep> KeyViewer() => [
        Editor("kv_canvas", "KvCanvas", "Your layout",
            "Drag an element to move it and its edges to resize it. Scroll, or drag with the middle or right mouse button, to pan; + and - zoom."),
        Editor("kv_add", "IconButton_kvi_add", "Add elements",
            "Add a key, a stat readout, a KPS graph or an image. On an empty tab, the Add Key button in the middle does the same."),
        Editor("kv_inspector", "InspectorPane", "Edit and bind",
            "Select an element to edit it here, including the key it shows. Select several keys and use Bind Keys in Order to bind them one after another."),
        Editor("kv_tabs", "TabViewport", "Tabs",
            "Tabs hold separate layouts, for example one for 4 keys and one for 8. Click a tab to switch to it."),
        Editor("kv_file", "IconButton_keyviewer_editor_file", "Share layouts",
            "Import a DM Note preset, or export your layout as .qkv for Quartz or .json for DM Note."),
        Editor("kv_keys", "KvCanvas", "Shortcuts",
            "Arrows nudge (Shift: 10 px), Ctrl+D duplicates, Ctrl+Z undoes, F frames the selection and Delete removes it."),
    ];
    internal static IReadOnlyList<TourStep> Reorganize() => [
        Step("arrange_hub", "Arrange overlays",
            "Drag an overlay to move it, or a corner to resize it. It snaps to edges and other overlays; hold Alt to stop snapping, and Ctrl+Z undoes a move.",
            enter: UICore.TourShowHub,
            target: static () => UICore.TourHub),
        Recover(),
        Step("arrange_settings", "Settings",
            "Opens the full menu on top of this screen. Close, or {0}, leaves the arrange screen.",
            enter: UICore.TourShowHub,
            target: static () => TourTargets.Labeled(UICore.TourHub, "SETTINGS")),
    ];
    private static IReadOnlyList<TourStep> Features() => [
        On(CorePages.FeaturesPageKey, "fp_tiles", "Tile_", true, "Switch features",
            "Each tile is one feature. Click it to turn it on or off. A feature that's off hides its pages from the sidebar."),
        On(CorePages.FeaturesPageKey, "fp_open", "Open", false, "Open settings",
            "The gear on a tile opens that feature's settings page."),
        Labeled(CorePages.FeaturesPageKey, "fp_filter", "FEATURES_FILTER", "Filter",
            "Type to narrow the list, or pick All, On or Off to see only those."),
    ];
    private static IReadOnlyList<TourStep> Settings() => [
        Step("st_search", "Search",
            "Type here to find any setting by name, on any page. Up/Down picks a result and Enter jumps to it.",
            when: static () => !UICore.ShellNavHidden,
            enter: static () => TourTargets.Go(CorePages.SettingsPageKey),
            target: SearchBox),
        Labeled(CorePages.SettingsPageKey, "st_menukey", "TOGGLE_KEYBIND", "Menu key",
            "This is the key that opens and closes Quartz. Click it, then press the key you want."),
        Labeled(CorePages.SettingsPageKey, "st_language", "LANGUAGE_DROPDOWN_LABEL", "Language",
            "Pick the menu language here."),
        Labeled(CorePages.SettingsPageKey, "st_scale", "UI_SCALE", "Menu size",
            "Make the whole menu bigger or smaller."),
        Labeled(CorePages.SettingsPageKey, "st_middle", "MIDDLE_CLICK_DEFAULT", "Reset with middle-click",
            "While this is on, middle-clicking a setting puts it back to its default."),
        Labeled(CorePages.SettingsPageKey, "st_accent", "ACCENT_COLOR", "Accent color",
            "Changes the highlight color used across the menu."),
    ];
    private static IReadOnlyList<TourStep> Updates() => [
        Step("updates", "Updates",
            "Quartz looks for updates by itself, and a dot on Settings means one is ready. You can also check, pick a channel and install here.",
            when: static () => TourTargets.PageAvailable(CorePages.SettingsPageKey),
            enter: static () => TourTargets.Go(CorePages.SettingsPageKey),
            target: static () => TourTargets.OnPage(CorePages.SettingsPageKey, static p => TourTargets.Labeled(p, "CHECK_FOR_UPDATES"))),
        Labeled(CorePages.SettingsPageKey, "up_channel", "UPDATE_CHANNEL_LABEL", "Channel",
            "Stable gets only final releases. Beta and Alpha get new builds sooner, with more rough edges."),
    ];
    private static IReadOnlyList<TourStep> Panels() => [
        Page("overlay.panels", "pn_intro", "Panels",
            "Panels show live stats, like accuracy, BPM or deaths, in boxes you place on screen."),
        Labeled("overlay.panels", "pn_create", "PANELS_CREATE", "Create a panel",
            "Adds an empty panel. Open it below to name it and pick its stats."),
        On("overlay.panels", "pn_list", "PanelsList", false, "Your panels",
            "Each panel has its own stats, font and colors. Drag it into place on the arrange screen."),
    ];
    private static IReadOnlyList<TourStep> Combo() => [
        Page("overlay.combo", "cb_intro", "Combo",
            "The combo counter shows how many hits in a row you've made."),
        Labeled("overlay.combo", "cb_size", "COMBO_MASTER_SIZE", "Size",
            "Scales the whole counter. Move it on the arrange screen."),
        Labeled("overlay.combo", "cb_animation", "HEADING_ANIMATION", "Pulse",
            "How the counter pops on each hit. Set its length and scale here."),
    ];
    private static IReadOnlyList<TourStep> Judgement() => [
        Page("overlay.judgement", "jd_intro", "Judgement",
            "Shows a running count of each judgement, from Too Early to Too Late."),
        Labeled("overlay.judgement", "jd_size", "JUDGEMENT_SIZE", "Size and spacing",
            "Change its size, font and spacing here, and move it on the arrange screen."),
    ];
    private static IReadOnlyList<TourStep> Optimizer() => [
        Page("tweaks.optimizer", "optimizer", "Optimizer",
            "Switches that cut stutter, memory use and GPU work. Hover any switch to see what it does before you turn it on."),
        Labeled("tweaks.optimizer", "op_gc", "OPT_SMOOTHGC", "A good start",
            "Smooth GC and Fix Game Memory Leaks help most players. Try one at a time if something looks off."),
    ];
    private static IReadOnlyList<TourStep> Profiles() => [
        Page("profiles.main", "profiles", "Profiles",
            "Profiles are separate sets of settings, for example one for playing and one for recording. Switch between them here."),
        Labeled("profiles.main", "pf_add", "PROFILE_ADD", "New profile",
            "Type a name and add it. The new profile starts from your current settings."),
        Labeled("profiles.main", "pf_import", "PROFILE_IMPORT", "Share profiles",
            "Import a profile someone sent you, or export yours from its row."),
    ];
    private static IReadOnlyList<TourStep> Import() => [
        Page("import.main", "import", "Import",
            "Coming from another mod? Import copies its settings into Quartz."),
        Labeled("import.main", "im_do", "IMPORT_DO", "Import",
            "Pick a mod above, choose what to bring over, then press this."),
    ];
    private static IReadOnlyList<TourStep> Tuf() => [
        Page("tuf.levels", "tuf", "TUF levels",
            "Browse, download and play levels from TUF without leaving the game."),
        Step("tf_tabs", "Packs and settings",
            "Packs holds level packs. Settings picks where downloads go and how much space they may use.",
            when: static () => TourTargets.PageAvailable("tuf.levels"),
            enter: static () => TourTargets.Go("tuf.levels"),
            target: static () => UICore.SubMenu),
    ];
    private static TourStep Arrange() => Step("arrange", "Arrange overlays",
        "{0} opens this screen first. Drag an overlay to move it, or a corner to resize it. Hold Alt to stop snapping; Ctrl+Z undoes a move.",
        when: static () => FeatureService.IsEnabled("overlay"),
        enter: UICore.TourShowHub,
        target: static () => UICore.TourHub);
    private static TourStep Recover() => Step("recover", "Lost an overlay?",
        "This button pulls every overlay that went off the edge back on screen. The ? up here shows this screen's tips again.",
        when: static () => FeatureService.IsEnabled("overlay"),
        enter: UICore.TourShowHub,
        target: static () => TourTargets.Labeled(UICore.TourHub, "REORGANIZE_RECOVER"));
    private static RectTransform SearchBox() => UICore.Panel == null ? null : UICore.Panel.Find("TopBar/Search") as RectTransform;
    private static Func<RectTransform> PageArea(string pageKey) =>
        () => NavRegistry.StateFor(pageKey) == UICore.CurrentMenuState ? UICore.TourPageArea : null;
    internal static TourStep Page(string pageKey, string id, string title, string body) => Step(id, title, body,
        when: () => TourTargets.PageAvailable(pageKey),
        enter: () => TourTargets.Go(pageKey),
        target: PageArea(pageKey));
    internal static TourStep Labeled(string pageKey, string id, string localeKey, string title, string body) => Step(id, title, body,
        when: () => TourTargets.PageAvailable(pageKey),
        enter: () => TourTargets.Go(pageKey),
        target: () => TourTargets.OnPage(pageKey, p => TourTargets.Labeled(p, localeKey)));
    internal static TourStep On(string pageKey, string id, string objectName, bool prefix, string title, string body) => Step(id, title, body,
        when: () => TourTargets.PageAvailable(pageKey),
        enter: () => TourTargets.Go(pageKey),
        target: () => TourTargets.OnPage(pageKey, p => prefix ? TourTargets.NamedPrefix(p, objectName) : TourTargets.Named(p, objectName)));
    private static TourStep Editor(string id, string objectName, string title, string body) =>
        On(KeyViewerPage, id, objectName, false, title, body);
    internal static TourStep Step(
        string id, string title, string body,
        Func<bool> when = null, Action enter = null, Func<RectTransform> target = null
    ) {
        string key = "TOUR_" + id.ToUpperInvariant();
        return new TourStep {
            Id = id,
            TitleKey = key + "_TITLE",
            Title = title,
            BodyKey = key + "_BODY",
            Body = body,
            When = when,
            Enter = enter,
            Target = target,
        };
    }
    private static TourDef Def(
        string id, int order, bool auto, string title, string description,
        string featureId, Func<bool> available, Func<IReadOnlyList<TourStep>> steps
    ) {
        string key = "TOURS_" + id.Replace('.', '_').ToUpperInvariant();
        return new TourDef {
            Id = id,
            Order = order,
            AutoOnVisit = auto,
            Title = title,
            TitleKey = key + "_TITLE",
            Description = description,
            DescriptionKey = key + "_DESC",
            FeatureId = featureId,
            Available = available,
            Steps = steps,
        };
    }
}
