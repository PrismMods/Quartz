#nullable enable
using Quartz.Core;

namespace Quartz.Features.Replay;

// TUFReplay owns the settle delay and combines requests from all mods. Only ever
// release our own request, including when Quartz is disabled with the menu open.
internal sealed class ReplayInputPause {
    private const string Owner = "Quartz.Menu";
    private readonly Action<string> request;
    private readonly Action<string> release;
    private bool held;

    private ReplayInputPause(Action<string> request, Action<string> release) {
        this.request = request;
        this.release = release;
    }

    internal static ReplayInputPause? Bind(Type? api) {
        if(api == null) return null;
        try {
            if(api.GetField("ApiVersion")?.GetValue(null) is not int version || version < 1) return null;
            Action<string>? Find(string name) => api.GetMethod(name, [typeof(string)])?
                .CreateDelegate(typeof(Action<string>)) as Action<string>;
            var request = Find("Request");
            var release = Find("Release");
            return request == null || release == null ? null : new ReplayInputPause(request, release);
        } catch(Exception e) {
            Diag.Warn(e, "TUFReplay input pause");
            return null;
        }
    }

    internal void Set(bool pause) {
        if(held == pause) return;
        held = pause;
        try { (pause ? request : release)(Owner); }
        catch(Exception e) { Diag.Warn(e, "TUFReplay input pause"); }
    }
}
