using System.Reflection;
using HarmonyLib;
using Quartz.Async;
using Quartz.Compat.Interface;
using Quartz.Core;
using Quartz.UI;
namespace Quartz.Features;
public static class FeatureService {
    public sealed class Handle {
        public FeatureAttribute Info;
        public Type Entry;
        public string Id => Info.Id;
        public string Name => Info.Name;
        public bool Enabled;
        public bool Paused;
        public string Error;
        public QuartzFeature Instance;
        internal FeatureContext Context;
        internal bool Active;
        internal bool Ticks;
        public bool Loaded => Instance != null && Error == null;
    }
    // The KeyViewer flavour runs only these.
    private static readonly string[] KeyViewerIds = ["overlay", "keyviewer"];
    private static List<Handle> all;
    private static List<Handle> features;
    private static Dictionary<string, Handle> featuresById;
    private static readonly List<Handle> ticking = [];
    private static bool tickingDirty = true;
    private static List<Type> allPatchClasses;
    private static List<Type> unownedPatchClasses;
    private static Dictionary<FeatureAttribute, List<Type>> patchesByFeature;
    private static (string Exact, string Prefix)[][] ownerPrefixes;
    private static List<Handle> All => all ??= Scan();
    private static List<Handle> FeatureList {
        get {
            if(features != null) return features;
            List<Handle> list = All.FindAll(h => !Info.KeyViewerOnly || Array.IndexOf(KeyViewerIds, h.Id) >= 0);
            Dictionary<string, Handle> map = new(list.Count, StringComparer.Ordinal);
            for(int i = 0; i < list.Count; i++) map.TryAdd(list[i].Id, list[i]);
            featuresById = map;
            features = list;
            return features;
        }
    }
    public static IReadOnlyList<Handle> Features => FeatureList;
    private static FeatureState state;
    public static FeatureState State => state ??= FeatureState.Load();
    private static Action<bool, bool> modChangedHandler;
    private static bool initialized;
    public static readonly IRuntimeService Service = new ServiceAdapter();
    public static readonly IRuntimeTick Ticker = new TickAdapter();
    private sealed class ServiceAdapter : IRuntimeService {
        public void Initialize() => FeatureService.Initialize();
        public void Dispose() => FeatureService.Dispose();
    }
    private sealed class TickAdapter : IRuntimeTick {
        public void Tick() => FeatureService.Tick();
    }
    private static List<Handle> Scan() {
        List<Handle> found = [];
        List<Type> patchTypes = [];
        foreach(Type type in AccessTools.GetTypesFromAssembly(MainCore.Asm)) {
            if(Core.Service.HarmonyService.IsPatchClass(type)) patchTypes.Add(type);
            if(!type.IsClass || type.IsNested || type.IsAbstract) continue;
            if(!Attribute.IsDefined(type, typeof(FeatureAttribute), false)) continue;
            if(!typeof(QuartzFeature).IsAssignableFrom(type)) continue;
            FeatureAttribute info = type.GetCustomAttribute<FeatureAttribute>(false);
            if(info == null) continue;
            info.Patches ??= [type.Namespace];
            found.Add(new Handle { Info = info, Entry = type });
        }
        found.Sort(static (a, b) => {
            int byOrder = a.Info.Order.CompareTo(b.Info.Order);
            return byOrder != 0 ? byOrder : string.CompareOrdinal(a.Id, b.Id);
        });
        List<Handle> ordered = [];
        HashSet<string> placed = new(StringComparer.Ordinal);
        while(ordered.Count < found.Count) {
            bool progressed = false;
            for(int i = 0; i < found.Count; i++) {
                Handle handle = found[i];
                if(placed.Contains(handle.Id) || !DepsSatisfied(handle.Info.Deps, placed)) continue;
                ordered.Add(handle);
                placed.Add(handle.Id);
                progressed = true;
            }
            if(progressed) continue;
            for(int i = 0; i < found.Count; i++) {
                Handle handle = found[i];
                if(!placed.Add(handle.Id)) continue;
                handle.Error = "part of a dependency cycle or needs a feature that doesn't exist";
                ordered.Add(handle);
            }
        }
        var prefixes = new (string Exact, string Prefix)[ordered.Count][];
        var byFeature = new Dictionary<FeatureAttribute, List<Type>>(ordered.Count);
        var perHandleLists = new List<Type>[ordered.Count];
        for(int i = 0; i < ordered.Count; i++) {
            prefixes[i] = BuildPrefixes(ordered[i].Info.Patches);
            List<Type> list = [];
            perHandleLists[i] = list;
            byFeature[ordered[i].Info] = list;
        }
        List<Type> unowned = [];
        for(int p = 0; p < patchTypes.Count; p++) {
            Type patchType = patchTypes[p];
            string ns = patchType.Namespace ?? "";
            bool claimed = false;
            for(int i = 0; i < prefixes.Length; i++) {
                if(!MatchesNamespaces(ns, prefixes[i])) continue;
                perHandleLists[i].Add(patchType);
                claimed = true;
            }
            if(!claimed) unowned.Add(patchType);
        }
        allPatchClasses = patchTypes;
        ownerPrefixes = prefixes;
        patchesByFeature = byFeature;
        unownedPatchClasses = unowned;
        return ordered;
    }
    private static bool DepsSatisfied(string[] deps, HashSet<string> placed) {
        for(int i = 0; i < deps.Length; i++)
            if(!placed.Contains(deps[i])) return false;
        return true;
    }
    private static (string Exact, string Prefix)[] BuildPrefixes(string[] namespaces) {
        if(namespaces == null || namespaces.Length == 0) return [];
        var rules = new (string Exact, string Prefix)[namespaces.Length];
        for(int i = 0; i < namespaces.Length; i++) {
            string owned = namespaces[i];
            rules[i] = (owned, owned + ".");
        }
        return rules;
    }
    private static bool MatchesNamespaces(string ns, (string Exact, string Prefix)[] rules) {
        for(int i = 0; i < rules.Length; i++)
            if(ns == rules[i].Exact || ns.StartsWith(rules[i].Prefix, StringComparison.Ordinal)) return true;
        return false;
    }
    internal static bool OwnsPatchClass(Type type) {
        _ = All;
        string ns = type.Namespace ?? "";
        for(int i = 0; i < ownerPrefixes.Length; i++)
            if(MatchesNamespaces(ns, ownerPrefixes[i])) return true;
        return false;
    }
    internal static IReadOnlyList<Type> UnownedPatchClasses() {
        _ = All;
        return unownedPatchClasses;
    }
    internal static IEnumerable<Type> PatchClasses(FeatureAttribute info) {
        _ = All;
        if(patchesByFeature.TryGetValue(info, out List<Type> list)) return list;
        List<Type> matched = [];
        (string Exact, string Prefix)[] rules = BuildPrefixes(info.Patches);
        for(int i = 0; i < allPatchClasses.Count; i++) {
            Type type = allPatchClasses[i];
            if(MatchesNamespaces(type.Namespace ?? "", rules)) matched.Add(type);
        }
        return matched;
    }
    private static void Initialize() {
        if(initialized) return;
        initialized = true;
        state = FeatureState.Load();
        RegisterBuiltinTranslations();
        bool split = FeatureDefaults.InheritSplits(state.Features);
        if(FeatureMasters.Migrate(state, FeatureMasters.ReadFile) | split) state.Save();
        List<Handle> list = FeatureList;
        for(int i = 0; i < list.Count; i++) {
            Handle handle = list[i];
            handle.Enabled = state.IsEnabled(handle.Id);
            handle.Paused = handle.Enabled && !state.IsActive(handle.Id);
        }
        modChangedHandler = (_, isDispose) => {
            if(!isDispose && SliceNext) sliceAt = 0;
            else ApplyActive(!isDispose);
            SliceNext = false;
        };
        MainCore.OnModEnabledChanged += modChangedHandler;
        Sync();
    }
    private static readonly HashSet<string> builtinTranslationResources = new(StringComparer.Ordinal);
    internal static bool HasBuiltinTranslation(string resourceName) =>
        !string.IsNullOrEmpty(resourceName) && builtinTranslationResources.Contains(resourceName);
    private static void RegisterBuiltinTranslations() {
        builtinTranslationResources.Clear();
        foreach(string name in MainCore.Asm.GetManifestResourceNames()) {
            if(!name.StartsWith("Quartz.Features.", StringComparison.Ordinal) || !name.Contains(".Lang.")
                || !name.EndsWith(".json", StringComparison.Ordinal)) continue;
            try {
                using System.IO.Stream stream = MainCore.Asm.GetManifestResourceStream(name);
                if(stream == null) continue;
                if(MainCore.Tr.Merge(stream, "builtin " + name)) builtinTranslationResources.Add(name);
            } catch(Exception e) {
                MainCore.Log.Wrn($"[Features] couldn't read translations '{name}': {e.Message}");
            }
        }
    }
    private static void Dispose() {
        if(!initialized) return;
        initialized = false;
        for(int i = Features.Count - 1; i >= 0; i--) Teardown(Features[i]);
        if(modChangedHandler != null) {
            MainCore.OnModEnabledChanged -= modChangedHandler;
            modChangedHandler = null;
        }
        state?.Save();
        state = null;
    }
    /// <summary>Set by the menu's power button: the next power change applies the features a few per frame instead of
    /// all in one (~0.8-1.5 s) frame.</summary>
    internal static bool SliceNext;
    // The next feature a sliced power change still has to apply; -1 when none is running.
    private static int sliceAt = -1;
    private const double SliceMs = 6;
    private static void ApplySlice() {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        IReadOnlyList<Handle> all = Features;
        while(sliceAt < all.Count) {
            ApplyOne(all[sliceAt++], true);
            if(watch.Elapsed.TotalMilliseconds >= SliceMs) return;   // ponytail: one slow feature still costs its frame
        }
        sliceAt = -1;
    }
    private static void RebuildTicking() {
        tickingDirty = false;
        ticking.Clear();
        List<Handle> list = FeatureList;
        for(int i = 0; i < list.Count; i++) {
            Handle handle = list[i];
            if(handle.Active && handle.Ticks) ticking.Add(handle);
        }
    }
    private static void Tick() {
        if(sliceAt >= 0) ApplySlice();
        if(tickingDirty) RebuildTicking();
        for(int i = 0; i < ticking.Count; i++) {
            Handle handle = ticking[i];
            if(!handle.Active || !handle.Ticks) continue;
            try {
                handle.Instance.OnTick();
            } catch(Exception e) {
                handle.Error = $"OnTick threw: {e}";
                MainCore.Log.Err($"[Feature:{handle.Id}] OnTick threw — feature stopped: {e}");
                SafeDisable(handle);
            }
        }
    }
    public static Handle Find(string id) {
        if(string.IsNullOrEmpty(id)) return null;
        _ = FeatureList;
        return featuresById.TryGetValue(id, out Handle handle) ? handle : null;
    }
    public static bool IsEnabled(string id) => Find(id) is { Enabled: true, Paused: false };
    public static bool IsActive(string id) => Find(id) is { Enabled: true, Paused: false };
    // On also enables dependencies; off also disables dependents.
    public static void SetEnabled(string id, bool enabled) {
        Handle handle = Find(id);
        if(handle == null) return;
        HashSet<string> affected = new(StringComparer.Ordinal);
        Collect(handle, enabled, affected);
        foreach(string other in affected) {
            Handle target = Find(other);
            if(target == null) continue;
            target.Enabled = enabled;
            target.Paused = false;
            if(enabled) target.Error = null;
            State.SetEnabled(other, enabled);
        }
        State.Save();
#if QUARTZ_CLASSIC_UI
        string category = Quartz.UI.Nav.NavRegistry.CategoryKeyFor(UICore.CurrentMenuState);
        MainThread.Enqueue(() => {
            Sync();
            RebuildUI(category);
        });
#else
        MainThread.Enqueue(Sync);
#endif
    }
    // Switches a loaded feature on or off without unloading it or hiding its tab.
    public static void SetActive(string id, bool active) {
        Handle handle = Find(id);
        if(handle == null || !handle.Enabled) return;
        bool paused = !active;
        if(handle.Paused == paused && (!active || handle.Error == null)) return;
        handle.Paused = paused;
        if(active) handle.Error = null;
        State.SetActive(id, active);
        State.Save();
#if QUARTZ_CLASSIC_UI
        FeaturePages.SyncSwitches(id, active);
#endif
        MainThread.Enqueue(static () => {
            ApplyActive();
            Quartz.Game.KeyBindSync.Raise();
        });
    }
#if DEBUG && !IL2CPP
    // Self-tests only: SetEnabled for this session, never written to FeatureState or Features.json, so a run can bring up
    // the features its checks open and put the player's switches back after. Runs on the main thread, as the self-test does.
    internal static void SetEnabledForRun(string id, bool enabled) {
        Handle handle = Find(id);
        if(handle == null) return;
        HashSet<string> affected = new(StringComparer.Ordinal);
        Collect(handle, enabled, affected);
        foreach(string other in affected) {
            if(Find(other) is not Handle target) continue;
            target.Enabled = enabled;
            target.Paused = false;
            if(enabled) target.Error = null;
        }
#if QUARTZ_CLASSIC_UI
        string category = Quartz.UI.Nav.NavRegistry.CategoryKeyFor(UICore.CurrentMenuState);
        Sync();
        RebuildUI(category);
#else
        Sync();
#endif
    }
#endif
    private static void Collect(Handle handle, bool enabled, HashSet<string> into) {
        if(!into.Add(handle.Id)) return;
        if(enabled) {
            foreach(string dep in handle.Info.Deps)
                if(Find(dep) is Handle needed) Collect(needed, true, into);
            return;
        }
        List<Handle> list = FeatureList;
        for(int i = 0; i < list.Count; i++) {
            Handle other = list[i];
            if(Array.IndexOf(other.Info.Deps, handle.Id) >= 0) Collect(other, false, into);
        }
    }
    private static void Sync() {
        List<Handle> list = FeatureList;
        for(int i = list.Count - 1; i >= 0; i--) {
            Handle handle = list[i];
            if(handle.Instance != null && !ShouldRun(handle)) Teardown(handle);
        }
        for(int i = 0; i < list.Count; i++) {
            Handle handle = list[i];
            if(handle.Instance == null && handle.Error == null && ShouldRun(handle)) Instantiate(handle);
        }
        ApplyActive();
    }
    private static bool ShouldRun(Handle handle) {
        if(!handle.Enabled) return false;
        foreach(string dep in handle.Info.Deps)
            if(Find(dep) is not { Loaded: true }) return false;
        return true;
    }
#if QUARTZ_CLASSIC_UI
    // A page that vanished with its feature hands over to the next page in the same category.
    private static void RebuildUI(string category) {
        if(UICore.Pages.Count == 0) return;
        if(Quartz.UI.Nav.NavRegistry.ByState(UICore.CurrentMenuState) == null) {
            IReadOnlyList<Quartz.UI.Nav.NavPage> siblings = Quartz.UI.Nav.NavRegistry.PagesIn(category);
            UICore.CurrentMenuState = siblings.Count > 0 ? siblings[0].State : Quartz.UI.Nav.NavRegistry.FirstVisibleState();
        }
        UICore.Rebuild();
    }
#endif
    private static void Instantiate(Handle handle) {
        try {
            QuartzFeature instance = (QuartzFeature)Activator.CreateInstance(handle.Entry);
            handle.Context = new FeatureContext(handle.Info);
            instance.Context = handle.Context;
            handle.Instance = instance;
            handle.Ticks = handle.Entry.GetMethod(nameof(QuartzFeature.OnTick))?.DeclaringType != typeof(QuartzFeature);
            instance.OnLoad();
            // Unwind eager OnLoad side effects (e.g. Optimizer, AutoDeafen, ChartKeyLimiter) when loaded paused.
            if(!ShouldBeActive(handle)) StopInactive(handle);
        } catch(Exception e) {
            handle.Error = $"OnLoad threw: {e}";
            MainCore.Log.Err($"[Feature:{handle.Id}] {handle.Error}");
            handle.Context?.Cleanup();
            handle.Context = null;
            handle.Instance = null;
            handle.Ticks = false;
        }
    }
    private static bool ShouldBeActive(Handle handle) =>
        MainCore.IsModEnabled && handle.Enabled && handle.Loaded && !handle.Paused;
    private static void ApplyActive(bool unpatchOnDisable = true) {
        sliceAt = -1;   // this full pass covers whatever a sliced one had left
        List<Handle> list = FeatureList;
        for(int i = 0; i < list.Count; i++) ApplyOne(list[i], unpatchOnDisable);
    }
    private static void ApplyOne(Handle handle, bool unpatchOnDisable) {
        bool should = ShouldBeActive(handle);
        if(should == handle.Active) return;
        if(should) {
            try {
                FeatureContext context = handle.Context;
                context?.ApplyPatches();
                // Mark active before OnEnable so a throwing enable still unwinds its patches.
                handle.Active = true;
                tickingDirty = true;
                handle.Instance.OnEnable();
                context?.RunEnableSteps();
            } catch(Exception e) {
                handle.Error = $"OnEnable threw: {e}";
                MainCore.Log.Err($"[Feature:{handle.Id}] OnEnable threw: {e}");
                SafeDisable(handle);
            }
        } else {
            SafeDisable(handle, unpatchOnDisable);
        }
    }
    private static void SafeDisable(Handle handle, bool unpatch = true) {
        if(!handle.Active) return;
        handle.Active = false;
        tickingDirty = true;
        if(unpatch) handle.Context?.RemovePatches();
        StopInactive(handle);
    }
    private static void StopInactive(Handle handle) {
        try {
            handle.Context?.RunDisableSteps();
            handle.Instance?.OnDisable();
        } catch(Exception e) {
            MainCore.Log.Err($"[Feature:{handle.Id}] OnDisable threw: {e}");
        }
    }
    private static void Teardown(Handle handle) {
        SafeDisable(handle);
        if(handle.Instance != null) {
            try {
                handle.Instance.OnUnload();
            } catch(Exception e) {
                MainCore.Log.Err($"[Feature:{handle.Id}] OnUnload threw: {e}");
            }
        }
        handle.Context?.Cleanup();
        handle.Instance = null;
        handle.Context = null;
        handle.Ticks = false;
        tickingDirty = true;
    }
}
