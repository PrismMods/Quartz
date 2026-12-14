using Quartz.Core;
using Quartz.Features;
using Quartz.UI.Nav;
namespace Quartz.UI.Tour;
public sealed class TourDef : ITourEntry {
    public string Id { get; set; }
    public int Order { get; set; }
    public bool AutoOnVisit { get; set; }
    public string Title;
    public string TitleKey;
    public string Description;
    public string DescriptionKey;
    public string FeatureId;
    public Func<bool> Available;
    public Func<IReadOnlyList<TourStep>> Steps;
}
public static class TourCatalog {
    public const string Basics = "basics";
    public const string Arrange = "arrange";
    public const string Updates = "updates";
    public const string KeyViewerPage = "overlay.keyviewer";
    private static readonly TourRegistry<TourDef> registry = new();
    private static bool defaultsAdded;
    public static void Register(TourDef def) {
        EnsureDefaults();
        registry.Register(def);
    }
    public static TourDef Get(string id) {
        EnsureDefaults();
        return registry.Get(id);
    }
    public static IReadOnlyList<TourDef> All {
        get {
            EnsureDefaults();
            return registry.Ordered();
        }
    }
    public static bool Exists(TourDef def) {
        if(def == null) return false;
        if(def.FeatureId != null && FeatureService.Find(def.FeatureId) == null) return false;
        try {
            return def.Available == null || def.Available();
        } catch(Exception e) {
            Diag.Warn(e, "Tour/Available " + def.Id);
            return false;
        }
    }
    public static bool Ready(TourDef def) =>
        Exists(def)
        && (def.FeatureId == null || FeatureService.IsEnabled(def.FeatureId))
        && (NavRegistry.ByKey(def.Id) == null || TourTargets.PageAvailable(def.Id));
    public static string FeatureName(TourDef def) {
        FeatureService.Handle handle = def?.FeatureId == null ? null : FeatureService.Find(def.FeatureId);
        return handle == null ? "" : MainCore.Tr.Get(handle.Info.NameKey, handle.Info.Name);
    }
    public static bool Done(string id) {
        Quartz.IO.CoreSettings conf = MainCore.Conf;
        if(conf == null) return false;
        return id == Basics ? conf.TourDone : conf.TourSeen.Contains(id);
    }
    public static void MarkDone(string id) {
        Quartz.IO.CoreSettings conf = MainCore.Conf;
        if(conf == null || string.IsNullOrEmpty(id)) return;
        if(id == Basics) conf.TourDone = true;
        else conf.TourSeen.Add(id);
        MainCore.ConfMgr.RequestSave();
    }
    public static void ResetProgress() {
        Quartz.IO.CoreSettings conf = MainCore.Conf;
        if(conf == null) return;
        conf.TourDone = false;
        conf.TourSeen.Clear();
        MainCore.ConfMgr.RequestSave();
    }
    public static void Start(string id) => Start(Get(id));
    public static void Start(TourDef def) {
        if(def?.Steps == null || !Ready(def)) return;
        IReadOnlyList<TourStep> steps = null;
        try {
            steps = def.Steps();
        } catch(Exception e) {
            Diag.Warn(e, "Tour/Steps " + def.Id);
        }
        if(steps != null) TourRunner.Start(steps, def.Id);
    }
    internal static void AutoStart(string pageKey, bool basicsPending) {
        if(pageKey == null || MainCore.Conf == null) return;
        TourDef def = Get(pageKey);
        bool registered = def != null && registry.AutoFor(pageKey) != null && Ready(def);
        if(TourProgress.ShouldAutoStartPage(registered, Done(pageKey), MainCore.Conf.PageTips, TourRunner.Active, basicsPending))
            Start(def);
    }
    private static void EnsureDefaults() {
        if(defaultsAdded) return;
        defaultsAdded = true;
        TourScripts.RegisterDefaults(registry);
    }
}
