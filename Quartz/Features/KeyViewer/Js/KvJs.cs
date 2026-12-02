using Quartz.Core;
using UnityEngine;
namespace Quartz.Features.KeyViewer.Js;
// The only way in to the plugin runtime. If the JavaScript engine can't load, plugins switch off and the Key
// Viewer keeps working; a failed runtime type stays failed for the session, so nothing retries it.
internal static class KvJs {
    private static string failure;
    internal static string Status => failure ?? Call(static () => KvJsRuntime.Status) ?? "";
    internal static void Reload(KeyViewerSettings settings) => Run(static s => KvJsRuntime.Reload(s), settings);
    internal static void Attach(RectTransform parent) => Run(static p => KvJsRuntime.Attach(p), parent);
    internal static void Detach() => Run(static _ => KvJsRuntime.Detach(), 0);
    internal static void Tick(float time) => Run(static t => KvJsRuntime.Tick(t), time);
    internal static void OnKeyEvent(KeyCode key, bool down) => Run(static e => KvJsRuntime.OnKeyEvent(e.key, e.down), (key, down));
    internal static void ClearPlugins(KeyViewerSettings settings) => Run(static s => KvJsRuntime.ClearPlugins(s), settings);
    // Shutdown runs even after a failure: the runtime type may have initialised fine and failed later.
    internal static void Shutdown() {
        if(!KvJsAssemblies.Loaded) return;
        try { KvJsRuntime.Shutdown(); } catch(Exception e) when(IsLoadFailure(e)) { Diag.Ignore(e); }
    }
    internal static bool ImportPlugin(KeyViewerSettings settings, out string error) {
        string message = null;
        bool ok = Call(() => KvJsRuntime.ImportPlugin(settings, out message));
        error = failure ?? message;
        return ok;
    }
    internal static int ReloadFiles(KeyViewerSettings settings, out string error) {
        string message = null;
        int count = Call(() => KvJsRuntime.ReloadFiles(settings, out message));
        error = failure ?? message;
        return count;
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
        failure = MainCore.Tr.Get("KEYVIEWER_JS_UNAVAILABLE", "JavaScript plugins are unavailable: the engine could not be loaded.");
        MainCore.Log.Wrn("[KeyViewerJS] the JavaScript engine failed to load; plugins are off for this session, the Key Viewer keeps running: " + e);
    }
}
