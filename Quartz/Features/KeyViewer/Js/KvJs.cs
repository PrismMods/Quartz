using Quartz.Core;
using UnityEngine;
namespace Quartz.Features.KeyViewer.Js;
// The only way in to the plugin runtime. If the JavaScript engine can't load, plugins switch off and the Key
// Viewer keeps working; a failed runtime type stays failed for the session, so nothing retries it.
internal static class KvJs {
    private static string failure;
    private static volatile bool active;
    private static RectTransform attachedParent;
    internal static bool Active => active;
    internal static string Status => failure
        ?? (KvJsAssemblies.Loaded ? Call(static () => KvJsRuntime.Status) ?? "" : "0 plugin(s), 0 panel(s)");
    internal static void Reload(KeyViewerSettings settings) {
        bool want = HasActivePlugins(settings);
        if(!want) {
            active = false;
            if(!KvJsAssemblies.Loaded) return;
            Run(static s => KvJsRuntime.Reload(s), settings);
            return;
        }
        bool wasActive = active;
        Run(static s => KvJsRuntime.Reload(s), settings);
        active = failure == null && KvJsAssemblies.Loaded;
        if(active && !wasActive && attachedParent != null)
            Run(static p => KvJsRuntime.Attach(p), attachedParent);
    }
    internal static void Attach(RectTransform parent) {
        attachedParent = parent;
        if(!active) return;
        Run(static p => KvJsRuntime.Attach(p), parent);
    }
    internal static void Detach() {
        attachedParent = null;
        if(!active) return;
        Run(static _ => KvJsRuntime.Detach(), 0);
    }
    internal static void Tick(float time) {
        if(!active) return;
        Run(static t => KvJsRuntime.Tick(t), time);
    }
    internal static void OnKeyEvent(KeyCode key, bool down) {
        if(!active) return;
        Run(static e => KvJsRuntime.OnKeyEvent(e.key, e.down), (key, down));
    }
    internal static void ClearPlugins(KeyViewerSettings settings) {
        active = false;
        if(!KvJsAssemblies.Loaded) {
            settings?.JsPlugins.Clear();
            return;
        }
        Run(static s => KvJsRuntime.ClearPlugins(s), settings);
    }
    // Shutdown runs even after a failure: the runtime type may have initialised fine and failed later.
    internal static void Shutdown() {
        active = false;
        attachedParent = null;
        if(!KvJsAssemblies.Loaded) return;
        try { KvJsRuntime.Shutdown(); } catch(Exception e) when(IsLoadFailure(e)) { Diag.Ignore(e); }
    }
    internal static bool ImportPlugin(KeyViewerSettings settings, out string error) {
        bool wasActive = active;
        string message = null;
        bool ok = Call(() => KvJsRuntime.ImportPlugin(settings, out message));
        active = failure == null && KvJsAssemblies.Loaded && HasActivePlugins(settings);
        if(active && !wasActive && attachedParent != null)
            Run(static p => KvJsRuntime.Attach(p), attachedParent);
        error = failure ?? message;
        return ok;
    }
    internal static int ReloadFiles(KeyViewerSettings settings, out string error) {
        bool wasActive = active;
        string message = null;
        int count = Call(() => KvJsRuntime.ReloadFiles(settings, out message));
        active = failure == null && KvJsAssemblies.Loaded && HasActivePlugins(settings);
        if(active && !wasActive && attachedParent != null)
            Run(static p => KvJsRuntime.Attach(p), attachedParent);
        error = failure ?? message;
        return count;
    }
    private static bool HasActivePlugins(KeyViewerSettings settings) {
        if(settings is not { JsPluginsEnabled: true } || settings.JsPlugins == null) return false;
        for(int i = 0; i < settings.JsPlugins.Count; i++) {
            KvJsPluginRecord plugin = settings.JsPlugins[i];
            if(plugin is { Enabled: true } && !string.IsNullOrWhiteSpace(plugin.Content)) return true;
        }
        return false;
    }
    private static void Run<T>(Action<T> action, T arg) {
        if(!Ready()) return;
        try { action(arg); } catch(Exception e) when(IsLoadFailure(e)) { Fail(e); }
    }
    private static T Call<T>(Func<T> func) {
        if(!Ready()) return default;
        try { return func(); } catch(Exception e) when(IsLoadFailure(e)) { Fail(e); return default; }
    }
    // Loading first means no call can reach the runtime before the engine it needs is in place.
    private static bool Ready() {
        if(failure != null) return false;
        if(KvJsAssemblies.EnsureLoaded()) return true;
        failure = MainCore.Tr.Get("KEYVIEWER_JS_UNAVAILABLE", "JavaScript plugins are unavailable: the engine could not be loaded.");
        return false;
    }
    private static bool IsLoadFailure(Exception e) => Quartz.Plugins.AssemblyIdentity.IsLoadFailure(e);
    private static void Fail(Exception e) {
        active = false;
        failure = MainCore.Tr.Get("KEYVIEWER_JS_UNAVAILABLE", "JavaScript plugins are unavailable: the engine could not be loaded.");
        MainCore.Log.Wrn("[KeyViewerJS] the JavaScript engine failed to load; plugins are off for this session, the Key Viewer keeps running: " + e);
    }
}
