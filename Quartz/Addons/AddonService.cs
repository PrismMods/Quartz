using Newtonsoft.Json.Linq;
using Quartz.Async;
using Quartz.Compat.Interface;
using Quartz.Core;
using Quartz.IO;
using Quartz.IO.Interface;
using Quartz.UI;
using System.Reflection;
using UnityEngine.SceneManagement;
namespace Quartz.Addons;
public sealed class AddonsSettings : ISettingsFile {
    public Dictionary<string, bool> Enabled = new(StringComparer.OrdinalIgnoreCase);
    public JToken Serialize() {
        JObject enabled = new();
        foreach(var kvp in Enabled) enabled[kvp.Key] = kvp.Value;
        return new JObject { [nameof(Enabled)] = enabled };
    }
    public void Deserialize(JToken token) {
        Enabled.Clear();
        if(token?[nameof(Enabled)] is not JObject enabled) return;
        foreach(var prop in enabled.Properties())
            Enabled[prop.Name] = prop.Value.Type == JTokenType.Boolean && (bool)prop.Value;
    }
}
public static class AddonService {
    public sealed class Handle {
        public string Id;
        public string UnitId;
        public string Name;
        public string Version;
        public string Author;
        public string SourcePath;
        public bool Enabled;
        public bool RequiresRestart;
        public string Error;
        public QuartzAddon Instance;
        internal AddonContext Context;
        internal bool Active;
        internal bool Ticks;
        internal object Api;
        internal bool ApiRequested;
        public bool Loaded => Instance != null && Error == null;
    }
    private static readonly List<Handle> handles = [];
    private static readonly Dictionary<string, bool> launchEnabled = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, bool> restartFlags = new(StringComparer.OrdinalIgnoreCase);
    public static IReadOnlyList<Handle> Addons => handles;
    private static SettingsFile<AddonsSettings> confMgr;
    private static UnityEngine.Events.UnityAction<Scene, LoadSceneMode> sceneHandler;
    private static Action<bool, bool> modChangedHandler;
    private static bool initialized;
    public static readonly IRuntimeService Service = new ServiceAdapter();
    public static readonly IRuntimeTick Ticker = new TickAdapter();
    private sealed class ServiceAdapter : IRuntimeService {
        public void Initialize() => AddonService.Initialize();
        public void Dispose() => AddonService.Dispose();
    }
    private sealed class TickAdapter : IRuntimeTick {
        public void Tick() => AddonService.Tick();
    }
    private static void Initialize() {
        if(initialized) return;
        initialized = true;
        confMgr = SettingsFile<AddonsSettings>.Loaded("Addons.json");
        sceneHandler = (scene, _) => AddonEvents.RaiseSceneLoaded(scene);
        SceneManager.sceneLoaded += sceneHandler;
        modChangedHandler = (enabled, _) => {
            AddonEvents.RaiseModEnabledChanged(enabled);
            ApplyActive();
        };
        MainCore.OnModEnabledChanged += modChangedHandler;
        LoadAll();
    }
    private static void Dispose() {
        if(!initialized) return;
        initialized = false;
        UnloadAll();
        AddonEvents.Clear();
        AddonTags.Clear();
        if(sceneHandler != null) {
            SceneManager.sceneLoaded -= sceneHandler;
            sceneHandler = null;
        }
        if(modChangedHandler != null) {
            MainCore.OnModEnabledChanged -= modChangedHandler;
            modChangedHandler = null;
        }
        confMgr?.Save();
        confMgr = null;
    }
    private static void Tick() {
        for(int i = 0; i < handles.Count; i++) {
            Handle handle = handles[i];
            if(!handle.Active || !handle.Ticks) continue;
            try {
                handle.Instance.OnTick();
            } catch(Exception e) {
                handle.Error = $"OnTick threw: {e}";
                MainCore.Log.Err($"[Addon:{handle.Id}] OnTick threw — addon stopped: {e}");
                SafeDisable(handle);
            }
        }
    }
    private static void ApplyActive() {
        foreach(Handle handle in handles) {
            bool should = MainCore.IsModEnabled && handle.Enabled && handle.Loaded;
            if(should == handle.Active) continue;
            if(should) {
                try {
                    handle.Instance.OnEnable();
                    handle.Active = true;
                } catch(Exception e) {
                    handle.Error = $"OnEnable threw: {e}";
                    MainCore.Log.Err($"[Addon:{handle.Id}] OnEnable threw: {e}");
                }
            } else {
                SafeDisable(handle);
            }
        }
    }
    private static void SafeDisable(Handle handle) {
        if(!handle.Active) return;
        handle.Active = false;
        try {
            handle.Instance.OnDisable();
        } catch(Exception e) {
            MainCore.Log.Err($"[Addon:{handle.Id}] OnDisable threw: {e}");
        }
    }
    private static void TeardownHandle(Handle handle) {
        SafeDisable(handle);
        if(handle.Instance != null) {
            try {
                handle.Instance.OnUnload();
            } catch(Exception e) {
                MainCore.Log.Err($"[Addon:{handle.Id}] OnUnload threw: {e}");
            }
        }
        handle.Context?.Cleanup();
        handle.Instance = null;
        handle.Context = null;
        handle.Ticks = false;
        handle.Api = null;
        handle.ApiRequested = false;
    }
    public static bool NeedsRestart(Handle handle) =>
        handle.RequiresRestart
        && launchEnabled.TryGetValue(handle.UnitId, out bool atLaunch)
        && atLaunch != handle.Enabled;
    public static void SetAddonEnabled(Handle handle, bool enabled) {
        if(handle.Enabled == enabled) return;
        handle.Enabled = enabled;
        confMgr.Data.Enabled[handle.UnitId] = enabled;
        confMgr.RequestSave();
        MainThread.Enqueue(Reload);
    }
    public static void Reload() {
        if(!initialized) return;
        UnloadAll();
        AddonEvents.Clear();
        LoadAll();
        ApplyActive();
#if QUARTZ_CLASSIC_UI
        if(UICore.Pages.Count > 0) {
            if(Quartz.UI.Nav.NavRegistry.ByState(UICore.CurrentMenuState) == null)
                UICore.CurrentMenuState = Quartz.UI.Nav.NavRegistry.StateFor(Quartz.UI.Nav.CorePages.AddonsPageKey);
            UICore.Rebuild();
        }
#endif
    }
    public static void OpenAddonsFolder() {
        string path = MainCore.Paths.AddonsPath;
        try {
            Directory.CreateDirectory(path);
            UnityEngine.Application.OpenURL("file://" + path.Replace('\\', '/'));
        } catch(Exception e) {
            MainCore.Log.Err($"[Addons] couldn't open '{path}': {e.Message}");
        }
    }
    public static readonly string[] ImportExtensions = ["qaddon", "dll"];
    public static string ImportAddon(string sourcePath) {
        if(string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath)) return null;
        string ext = Path.GetExtension(sourcePath).TrimStart('.');
        if(!ImportExtensions.Any(e => e.Equals(ext, StringComparison.OrdinalIgnoreCase))) {
            MainCore.Log.Err($"[Addons] can't add '{sourcePath}': only {string.Join("/", ImportExtensions.Select(e => "." + e))} files");
            return null;
        }
        try {
            string root = MainCore.Paths.AddonsPath;
            Directory.CreateDirectory(root);
            string dest = UniqueDestination(Path.Combine(root, Path.GetFileName(sourcePath)));
            File.Copy(sourcePath, dest);
            MainCore.Log.Msg($"[Addons] added '{Path.GetFileName(dest)}'");
            MainThread.Enqueue(Reload);
            return Path.GetFileName(dest);
        } catch(Exception e) {
            MainCore.Log.Err($"[Addons] couldn't add '{sourcePath}': {e}");
            return null;
        }
    }
    private static string UniqueDestination(string path) {
        if(!File.Exists(path) && !Directory.Exists(path)) return path;
        string dir = Path.GetDirectoryName(path);
        string stem = Path.GetFileNameWithoutExtension(path);
        string ext = Path.GetExtension(path);
        for(int i = 2; ; i++) {
            string candidate = Path.Combine(dir, $"{stem} ({i}){ext}");
            if(!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
        }
    }
    public static bool RemoveAddon(Handle handle) {
        if(handle == null) return false;
        string path = handle.SourcePath;
        try {
            if(Directory.Exists(path)) Directory.Delete(path, true);
            else if(File.Exists(path)) File.Delete(path);
        } catch(Exception e) {
            MainCore.Log.Err($"[Addons] couldn't remove '{path}': {e.Message}");
            return false;
        }
        TeardownHandle(handle);
        handles.Remove(handle);
        try {
            string settings = Path.Combine(MainCore.Paths.RootPath, $"Addon.{handle.Id}.json");
            if(File.Exists(settings)) File.Delete(settings);
        } catch(Exception e) {
            MainCore.Log.Wrn($"[Addons] couldn't remove settings for '{handle.Id}': {e.Message}");
        }
        try {
            string data = Path.Combine(MainCore.Paths.AddonsPath, handle.Id);
            if(Directory.Exists(data)) Directory.Delete(data, true);
        } catch(Exception e) {
            MainCore.Log.Wrn($"[Addons] couldn't remove data for '{handle.Id}': {e.Message}");
        }
        confMgr.Data.Enabled.Remove(handle.UnitId);
        confMgr.RequestSave();
        MainCore.Log.Msg($"[Addons] removed '{handle.Name}'");
        MainThread.Enqueue(Reload);
        return true;
    }
    private static void UnloadAll() {
        for(int i = handles.Count - 1; i >= 0; i--) {
            TeardownHandle(handles[i]);
        }
        handles.Clear();
    }
    private static readonly Dictionary<string, (long Ticks, long Length, Assembly Image, string JitError)> images =
        new(StringComparer.Ordinal);
    private static (Assembly Image, string JitError) LoadImageOnce(string path) {
        long ticks = 0;
        long length = -1;
        try {
            FileInfo info = new(path);
            ticks = info.LastWriteTimeUtc.Ticks;
            length = info.Length;
        } catch(Exception e) { Diag.Ignore(e); }
        if(images.TryGetValue(path, out (long Ticks, long Length, Assembly Image, string JitError) cached)
            && cached.Ticks == ticks && cached.Length == length && cached.Image != null)
            return (cached.Image, cached.JitError);
        Assembly loaded = Quartz.Plugins.PluginImage.Load(path);
        string jitError = loaded != null ? PreJitCheck(loaded) : null;
        images[path] = (ticks, length, loaded, jitError);
        return (loaded, jitError);
    }
    private static void LoadAll() {
        string root = MainCore.Paths.AddonsPath;
        List<(string id, string path)> units = [];
        try {
            Directory.CreateDirectory(root);
            foreach(string file in Directory.GetFiles(root)) {
                string name = Path.GetFileName(file);
                if(Skip(name)) continue;
                if(name.EndsWith(".qaddon", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    units.Add((Path.GetFileNameWithoutExtension(file), file));
            }
        } catch(Exception e) {
            MainCore.Log.Err($"[Addons] scan failed: {e}");
            return;
        }
        if(units.Count == 0) return;
        foreach(var unit in units) {
            Handle handle = new() {
                Id = unit.id,
                UnitId = unit.id,
                Name = unit.id,
                Version = "",
                Author = "",
                SourcePath = unit.path,
                Enabled = !confMgr.Data.Enabled.TryGetValue(unit.id, out bool en) || en,
            };
            if(!launchEnabled.ContainsKey(unit.id)) launchEnabled[unit.id] = handle.Enabled;
            handle.RequiresRestart = restartFlags.TryGetValue(unit.id, out bool restart) && restart;
            handles.Add(handle);
            if(!handle.Enabled) continue;
            Assembly assembly = null;
            string jitError = null;
            try {
                (assembly, jitError) = LoadImageOnce(unit.path);
            } catch(Exception e) {
                Diag.Ignore(e);
                handle.Error = $"failed to load {Path.GetExtension(unit.path)}: {e.Message}";
            }
            if(assembly == null) {
                if(handle.Error != null) MainCore.Log.Err($"[Addon:{handle.Id}] {handle.Error}");
                continue;
            }
            if(jitError != null) {
                handle.Error = $"failed compatibility check — rebuild against the current QuartzAddon.dll. {jitError}";
                MainCore.Log.Err($"[Addon:{handle.Id}] {handle.Error}");
                continue;
            }
            InstantiateAddon(handle, assembly);
        }
        RunOnLoads();
    }
    private static string PreJitCheck(Assembly assembly) {
        try {
            const BindingFlags all = BindingFlags.DeclaredOnly | BindingFlags.Instance
                | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            foreach(Type type in Quartz.Plugins.PluginEntryScan.Types(assembly)) {
                if(type.ContainsGenericParameters) continue;
                string err = PreJitMethods(type, type.GetMethods(all))
                    ?? PreJitMethods(type, type.GetConstructors(all));
                if(err != null) return err;
            }
        } catch(Exception e) {
            Diag.Ignore(e);
        }
        return null;
    }
    private static string PreJitMethods(Type type, MethodBase[] methods) {
        for(int i = 0; i < methods.Length; i++) {
            MethodBase method = methods[i];
            if(method.IsAbstract || method.ContainsGenericParameters) continue;
            try {
                System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(method.MethodHandle);
            } catch(Exception e) when(
                e is TypeLoadException or MissingMemberException or MemberAccessException or BadImageFormatException
            ) {
                return type.FullName + "." + method.Name + ": " + e.Message;
            }
        }
        return null;
    }
    private static void RunOnLoads() {
        List<Handle> pending = handles.Where(h => h.Instance != null && h.Error == null).ToList();
        List<Handle> ordered = SortForLoad(pending);
        foreach(Handle handle in ordered) {
            QuartzAddon instance = handle.Instance;
            if(instance == null) continue;
            string blocked = null;
            foreach(string req in instance.Requires ?? []) {
                Handle dep = FindHandle(req);
                blocked = dep switch {
                    null => $"requires '{req}' — install it, then reload",
                    { Enabled: false } => $"requires '{req}' — enable it, then reload",
                    { Loaded: false } => $"requires '{req}', which failed to load",
                    _ => null,
                };
                if(blocked != null) break;
            }
            if(blocked != null) {
                handle.Error = blocked;
                MainCore.Log.Err($"[Addon:{handle.Id}] {blocked}");
                handle.Context?.Cleanup();
                handle.Context = null;
                handle.Instance = null;
                continue;
            }
            try {
                instance.OnLoad();
                MainCore.Log.Msg($"[Addons] loaded '{handle.Name}' v{handle.Version}{(handle.Author.Length > 0 ? $" by {handle.Author}" : "")}");
            } catch(Exception e) {
                handle.Error = $"OnLoad threw: {e}";
                MainCore.Log.Err($"[Addon:{handle.Id}] {handle.Error}");
                handle.Context?.Cleanup();
                handle.Context = null;
                handle.Instance = null;
            }
        }
    }
    private static List<Handle> SortForLoad(List<Handle> pending) {
        Dictionary<Handle, List<Handle>> after = pending.ToDictionary(h => h, _ => new List<Handle>());
        foreach(Handle handle in pending) {
            QuartzAddon instance = handle.Instance;
            if(instance == null) continue;
            IEnumerable<string> befores = (instance.Requires ?? []).Concat(instance.LoadAfter ?? []);
            foreach(string id in befores) {
                Handle dep = FindHandle(id);
                if(dep != null && dep != handle && after.ContainsKey(dep)) after[handle].Add(dep);
            }
        }
        List<Handle> ordered = [];
        HashSet<Handle> done = [];
        HashSet<Handle> visiting = [];
        bool cycle = false;
        void Visit(Handle h) {
            if(done.Contains(h)) return;
            if(!visiting.Add(h)) {
                cycle = true;
                return;
            }
            foreach(Handle dep in after[h]) Visit(dep);
            visiting.Remove(h);
            done.Add(h);
            ordered.Add(h);
        }
        foreach(Handle handle in pending) Visit(handle);
        if(cycle) MainCore.Log.Wrn("[Addons] dependency cycle detected — load order falls back to scan order inside the cycle");
        return ordered;
    }
    internal static Handle FindHandle(string id) {
        if(string.IsNullOrEmpty(id)) return null;
        foreach(Handle handle in handles)
            if(string.Equals(handle.Id, id, StringComparison.OrdinalIgnoreCase)) return handle;
        return null;
    }
    internal static QuartzAddon FindLoaded(string id) {
        Handle handle = FindHandle(id);
        return handle is { Loaded: true } ? handle.Instance : null;
    }
    internal static object ApiOf(string id) {
        Handle handle = FindHandle(id);
        if(handle is not { Loaded: true }) return null;
        if(!handle.ApiRequested) {
            handle.ApiRequested = true;
            try {
                handle.Api = handle.Instance.GetApi();
            } catch(Exception e) {
                MainCore.Log.Err($"[Addon:{handle.Id}] GetApi threw: {e}");
            }
        }
        return handle.Api;
    }
    internal static string OwnerOfAssembly(Assembly assembly) {
        if(assembly == null) return null;
        foreach(Handle handle in handles)
            if(handle.Instance != null && handle.Instance.GetType().Assembly == assembly) return handle.Id;
        return null;
    }
    private static void InstantiateAddon(Handle handle, Assembly assembly) {
        List<Type> addonTypes = Quartz.Plugins.PluginEntryScan.FindAll<QuartzAddon>(assembly);
        if(addonTypes.Count == 0) {
            handle.Error = "no QuartzAddon subclass found — define `public class MyAddon : Quartz.Addons.QuartzAddon`";
            return;
        }
        if(addonTypes.Count > 1)
            MainCore.Log.Wrn($"[Addon:{handle.Id}] {addonTypes.Count} QuartzAddon classes found; using {addonTypes[0].FullName}");
        try {
            QuartzAddon instance = (QuartzAddon)Activator.CreateInstance(addonTypes[0]);
            string id = string.IsNullOrWhiteSpace(instance.Id) ? handle.Id : SanitizeId(instance.Id.Trim());
            if(id.Length == 0) id = handle.Id;
            if(handles.Any(h => h != handle && string.Equals(h.Id, id, StringComparison.OrdinalIgnoreCase))) {
                MainCore.Log.Wrn($"[Addons] duplicate addon id '{id}' ({handle.SourcePath}); suffixing");
                id = $"{id}_{handles.Count}";
            }
            handle.Id = id;
            handle.Name = string.IsNullOrWhiteSpace(instance.Name) ? id : instance.Name;
            handle.Version = instance.Version ?? "";
            handle.Author = instance.Author ?? "";
            handle.RequiresRestart = instance.RequiresRestart;
            restartFlags[handle.UnitId] = handle.RequiresRestart;
            handle.Context = new AddonContext(id);
            instance.Context = handle.Context;
            handle.Instance = instance;
            handle.Ticks = instance.GetType().GetMethod(nameof(QuartzAddon.OnTick))?.DeclaringType != typeof(QuartzAddon);
        } catch(Exception e) {
            handle.Error = $"couldn't create addon instance: {e}";
            MainCore.Log.Err($"[Addon:{handle.Id}] {handle.Error}");
            handle.Context?.Cleanup();
            handle.Context = null;
            handle.Instance = null;
            handle.Ticks = false;
        }
    }
    private static string SanitizeId(string id) {
        Span<char> buf = stackalloc char[id.Length];
        int n = 0;
        foreach(char c in id)
            if(char.IsLetterOrDigit(c) || c is '-' or '_' or '.' or ' ') buf[n++] = c;
        // strip edge dots: "." or ".." would resolve to AddonsPath or its parent on Remove
        return new string(buf[..n]).Trim().Trim('.').Trim();
    }
    private static bool Skip(string name) =>
        name.StartsWith('.') || name.StartsWith('_')
        || name.EndsWith(".example", StringComparison.OrdinalIgnoreCase);
}
