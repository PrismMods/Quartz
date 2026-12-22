using Quartz.Core;
using Quartz.UI.Utility;
using UnityEngine;
namespace Quartz.Features.KeyViewer.Layout;
internal static class KvQuickActions {
    private const int KeyboardKeyThreshold = 40;
    private static readonly KvHistory history = new() { Pushed = static () => UndoTimeline.Push(Undo, Redo) };
    private static string streaming;
    internal static event Action Changed;
    internal static bool CanUndo => history.CanUndo;
    /// <summary>The new menu is recording this change as one of its own undo steps, so none is kept here.</summary>
    internal static bool Recorded { get; set; }
    private static KvDocument Doc => KvStore.Current;
    internal static string HandTab => Doc.SelectedTab;
    internal static string FootTab => Doc.SelectedFootTab;
    private static void Snapshot() {
        streaming = null;
        try {
            KeyViewerOverlay.CaptureLiveCounts();
            if(Recorded) return;
            history.Push(Doc.ToJson());
        } catch(Exception e) {
            Diag.Warn(e, "KeyViewer/QuickSnapshot");
        }
    }
    private static void Commit() {
        KvStore.RequestSave();
        KeyViewerOverlay.RequestLayoutRebuild();
        Changed?.Invoke();
    }
    internal static bool Undo() => Restore(history.Undo(SafeJson()));
    internal static bool Redo() => Restore(history.Redo(SafeJson()));
    private static string SafeJson() {
        try {
            return Doc.ToJson();
        } catch(Exception e) {
            Diag.Warn(e, "KeyViewer/QuickUndo");
            return null;
        }
    }
    private static bool Restore(string json) {
        if(json == null) return false;
        streaming = null;
        try {
            KvStore.Replace(KvDocument.Parse(json));
        } catch(Exception e) {
            Diag.Warn(e, "KeyViewer/QuickRestore");
            return false;
        }
        KeyViewerOverlay.RequestLayoutRebuild();
        Changed?.Invoke();
        return true;
    }
    internal static int CurrentStyle => KvQuickSetup.StyleOf(Doc, HandTab);
    internal static bool LayoutCustomized => KvQuickSetup.IsCustomized(Doc, HandTab);
    internal static int FootCount {
        get {
            KvDocument doc = Doc;
            string foot = doc.SelectedFootTab;
            if(foot == null) return 0;
            int n = 0;
            foreach(KvElement el in doc.Elements(foot, KvElementKind.Key))
                if(!el.Hidden) n++;
            return n;
        }
    }
    internal static void ApplyLayout(int style) {
        Snapshot();
        Generate(Doc, Doc.SelectedTab, style);
        Commit();
    }
    private static void Generate(KvDocument doc, string tab, int style) {
        int previous = KvQuickSetup.StyleOf(doc, tab);
        List<KvElement> before = doc.AllElements(tab);
        int beforeKeys = doc.Elements(tab, KvElementKind.Key).Count;
        KvMigration.GenerateStockTab(doc, tab, style);
        bool byOrder = style != KvPresets.Style108 && previous != KvPresets.Style108
            && beforeKeys <= KeyboardKeyThreshold;
        KvQuickSetup.CarryOver(doc, before, doc.AllElements(tab), byOrder);
        Reapply(doc, tab, false);
        KvQuickSetup.Stamp(doc, tab, style);
    }
    internal static bool Streaming => streaming != null;
    private static bool AtTabLimit => Doc.CustomTabCount >= KvDocument.MaxCustomTabs;
    internal static int LayoutKeys(KvDocument doc, string tab) {
        int bound = KvQuickSetup.BoundKeyCount(doc, tab, static el => el.KeyCodeValue != KeyCode.None);
        if(bound > 0 || doc == null || !doc.HasTab(tab)) return bound;
        int shown = 0;
        foreach(KvElement el in doc.Elements(tab, KvElementKind.Key))
            if(!el.Hidden) shown++;
        return shown;
    }
    internal static void SelectLayout(string tab) {
        KvDocument doc = Doc;
        if(!doc.HasTab(tab) || doc.IsFootTab(tab) || doc.SelectedTab == tab) return;
        Snapshot();
        doc.SelectedTab = tab;
        Commit();
    }
    internal static bool PickStock(int style, string name) {
        KvDocument doc = Doc;
        bool customized = LayoutCustomized;
        if(!customized && CurrentStyle == style) return true;
        if(customized && AtTabLimit) return false;
        Snapshot();
        KvQuickSetup.PickLayout(doc, name, tab => Generate(doc, tab, style));
        Commit();
        return true;
    }
    internal static bool AddLayout(int style, string name) {
        KvDocument doc = Doc;
        if(AtTabLimit) return false;
        Snapshot();
        KvQuickSetup.AddLayoutTab(doc, name, tab => Generate(doc, tab, style));
        Commit();
        return true;
    }
    internal static bool DuplicateLayout(string source) {
        KvDocument doc = Doc;
        if(!doc.HasTab(source)) return true;
        if(AtTabLimit) return false;
        Snapshot();
        string copy = doc.DuplicateTab(source);
        if(copy != null) doc.SelectedTab = copy;
        Commit();
        return true;
    }
    internal static string RenameLayout(string tab, string name) {
        KvDocument doc = Doc;
        if(!doc.HasTab(tab) || string.IsNullOrWhiteSpace(name) || doc.TabName(tab) == name.Trim()) return null;
        Snapshot();
        string result = doc.RenameTab(tab, name);
        Commit();
        return result;
    }
    internal static bool DeleteLayout(string tab) {
        KvDocument doc = Doc;
        if(!doc.HasTab(tab) || doc.IsFootTab(tab) || doc.HandTabCount <= 1) return false;
        Snapshot();
        bool removed = doc.RemoveTab(tab);
        Commit();
        return removed;
    }
    internal static bool SetFootCount(int count) {
        KvDocument doc = Doc;
        count = Mathf.Clamp(count, 0, KvPresets.MaxFootCount);
        if(count == 0) {
            if(doc.SelectedFootTab == null) return true;
            Snapshot();
            doc.SelectedFootTab = null;
            Commit();
            return true;
        }
        string foot = doc.SelectedFootTab;
        if(foot == null)
            foreach(string tab in doc.Tabs)
                if(doc.IsFootTab(tab)) { foot = tab; break; }
        if(foot == null && doc.CustomTabCount >= KvDocument.MaxCustomTabs) return false;
        Snapshot();
        if(foot == null) {
            foot = doc.NewTabId();
            doc.EnsureTab(foot, doc.UniqueTabName(MainCore.Tr.Get("KEYVIEWER_EDITOR_FOOT_TAB", "Foot")));
            doc.SetFootTab(foot, true);
        }
        List<KvElement> before = doc.AllElements(foot);
        KvMigration.GenerateStockFootTab(doc, foot, doc.SelectedTab, count);
        KvQuickSetup.CarryOver(doc, before, doc.AllElements(foot), true);
        Reapply(doc, foot, true);
        KvQuickSetup.Stamp(doc, foot, count);
        doc.SelectedFootTab = foot;
        Commit();
        return true;
    }
    private static void Reapply(KvDocument doc, string tab, bool foot) {
        if(KvQuickSetup.ActiveTheme(doc) is KvQuickTheme theme) KvQuickSetup.ApplyTheme(doc, tab, theme, foot);
        if(KvQuickSetup.Outline(doc) is bool outline) KvQuickSetup.SetOutline(doc, tab, outline);
        if(KvQuickSetup.Gap(doc) is float gap) KvQuickSetup.SetGap(doc, tab, gap);
    }
    private static void EachTab(KvDocument doc, Action<string, bool> apply) {
        foreach(string tab in new[] { doc.SelectedTab, doc.SelectedFootTab }) {
            if(tab == null) continue;
            bool clean = KvQuickSetup.IsUntouched(doc, tab);
            apply(tab, doc.IsFootTab(tab));
            KvQuickSetup.RestampAfter(doc, tab, clean);
        }
    }
    internal static string ThemeId => KvQuickSetup.Theme(Doc);
    internal static void ApplyTheme(KvQuickTheme theme) {
        if(theme == null) return;
        KvDocument doc = Doc;
        Snapshot();
        EachTab(doc, (tab, foot) => KvQuickSetup.ApplyTheme(doc, tab, theme, foot));
        KvQuickSetup.RememberTheme(doc, theme.Id);
        Commit();
    }
    internal static KvQuickTheme ActiveTheme => KvQuickSetup.ActiveTheme(Doc);
    internal static KvQuickTheme CustomTheme => KvQuickSetup.CustomTheme(Doc);
    internal static string BaseColor => KvQuickSetup.BaseColor(Doc);
    internal static void SetCustom(KvQuickTheme theme, string baseColor, string key, bool final) {
        if(theme == null) return;
        KvDocument doc = Doc;
        if(streaming != key) {
            Snapshot();
            streaming = key;
        }
        EachTab(doc, (tab, foot) => KvQuickSetup.ApplyTheme(doc, tab, theme, foot));
        KvQuickSetup.RememberCustom(doc, theme, baseColor);
        if(final) streaming = null;
        if(final) Commit();
        else {
            KeyViewerOverlay.RequestLayoutRebuild();
            Changed?.Invoke();
        }
    }
    internal static bool Outline => KvQuickSetup.OutlineOn(Doc, HandTab);
    internal static void SetOutline(bool on) {
        KvDocument doc = Doc;
        Snapshot();
        EachTab(doc, (tab, _) => KvQuickSetup.SetOutline(doc, tab, on));
        KvQuickSetup.RememberOutline(doc, on);
        Commit();
    }
    internal static float Gap => KvQuickSetup.GapOf(Doc, HandTab) ?? 0f;
    internal static bool HasGap => KvQuickSetup.GapOf(Doc, HandTab) != null;
    internal static void SetGap(float gap, bool final) {
        KvDocument doc = Doc;
        if(streaming != "gap") {
            Snapshot();
            streaming = "gap";
        }
        EachTab(doc, (tab, _) => KvQuickSetup.SetGap(doc, tab, gap));
        KvQuickSetup.RememberGap(doc, gap);
        if(final) streaming = null;
        if(final) Commit();
        else {
            KeyViewerOverlay.RequestLayoutRebuild();
            Changed?.Invoke();
        }
    }
    internal static bool HasStat(string statType) => KvQuickSetup.HasStat(Doc, HandTab, statType);
    internal static bool StatShown(string statType) => KvQuickSetup.StatShown(Doc, HandTab, statType);
    internal static void SetStatShown(string statType, bool shown) {
        KvDocument doc = Doc;
        Snapshot();
        EachTab(doc, (tab, _) => KvQuickSetup.SetStatShown(doc, tab, statType, shown));
        Commit();
    }
    internal static List<KvElement> BindOrder() => KvQuickSetup.BindOrder(Doc, HandTab, FootTab);
    internal static void BeginBinding() => Snapshot();
    internal static void Bind(KvElement el, KeyCode key) {
        if(el == null) return;
        KvDocument doc = Doc;
        string tab = null;
        foreach(string t in new[] { doc.SelectedTab, doc.SelectedFootTab })
            if(t != null && doc.Elements(t, KvElementKind.Key).Contains(el)) tab = t;
        bool clean = tab != null && KvQuickSetup.IsUntouched(doc, tab);
        el.BindKey(key);
        el.DisplayText = "";
        if(tab != null) KvQuickSetup.RestampAfter(doc, tab, clean);
        Commit();
    }
}
