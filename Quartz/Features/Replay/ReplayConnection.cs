#nullable enable
using System.Reflection;
using Quartz.Core;

namespace Quartz.Features.Replay;

// A provider is identified by its id across loaders, flavours and updates. FlavorGuard
// only allows one build of Quartz to run at a time.
internal sealed class ReplayConnection {
    private const string Id = "Quartz";
    private readonly Action<string> unregister;
    internal readonly Func<bool> IsReplaying;
    internal readonly Func<bool> IsRendering;
    internal readonly Func<bool> IsRecording;
    internal readonly Func<int>? RenderFps;
    private readonly Func<object, bool> addEvent;

    private ReplayConnection(Type api) {
        unregister = (Action<string>)api.GetMethod("Unregister", [typeof(string)])!
            .CreateDelegate(typeof(Action<string>));
        IsReplaying = Getter(api, "IsReplaying");
        IsRendering = Getter(api, "IsRendering");
        IsRecording = Getter(api, "IsRecording");
        RenderFps = api.GetProperty("RenderFps")?.GetGetMethod()?.CreateDelegate(typeof(Func<int>)) as Func<int>;
        object store = api.GetMethod("GetEventStore", [typeof(string)])!.Invoke(null, [Id])!;
        addEvent = (Func<object, bool>)store.GetType().GetMethod("AddEvent", [typeof(object)])!
            .CreateDelegate(typeof(Func<object, bool>), store);
    }

    private static Func<bool> Getter(Type api, string name) =>
        (Func<bool>)api.GetProperty(name)!.GetGetMethod()!.CreateDelegate(typeof(Func<bool>));

    internal static ReplayConnection? Register(Type? api, object provider) {
        if(api == null) return null;
        try {
            if(api.GetField("ApiVersion")?.GetValue(null) is not int version || version < 2) return null;
            // Resolve everything before Register so a malformed API cannot leave a provider behind.
            var connection = new ReplayConnection(api);
            var register = (Func<string, object, bool>)api.GetMethod("Register", [typeof(string), typeof(object)])!
                .CreateDelegate(typeof(Func<string, object, bool>));
            return register(Id, provider) ? connection : null;
        } catch(Exception e) {
            Diag.Warn(e, "TUFReplay registration");
            return null;
        }
    }

    internal void AddEvent(object value) {
        try { addEvent(value); }
        catch(Exception e) { Diag.Warn(e, "TUFReplay event"); }
    }

    internal void Unregister() {
        try { unregister(Id); }
        catch(Exception e) { Diag.Warn(e, "TUFReplay unregistration"); }
    }
}
