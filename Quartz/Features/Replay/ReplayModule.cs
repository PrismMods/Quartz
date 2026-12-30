#nullable enable
using System.Reflection;
using System.Threading;
using Quartz.Compat.Interface;
using Quartz.Core;
using Quartz.Features.KeyLimiter;
using Quartz.UI;
using InputLimiter = Quartz.Features.KeyLimiter.KeyLimiter;
using Attempts = Quartz.Features.PlayCount.PlayCount;

namespace Quartz.Features.Replay;

internal sealed class ReplayModule : IRuntimeTick {
    private readonly QuartzReplayProvider provider = new();
    private ReplayConnection? connection;
    private ReplayInputPause? inputPause;
    private Assembly? pending;
    private bool enabled;
    private bool joinedLate;

    internal void Enable() {
        if(enabled) return;
        enabled = true;
        AppDomain.CurrentDomain.AssemblyLoad += AssemblyLoaded;
        foreach(Assembly assembly in AppDomain.CurrentDomain.GetAssemblies()) {
            if(assembly.GetName().Name == "TUFReplay") {
                pending = assembly;
                break;
            }
        }
        Tick();
    }

    // AssemblyLoad can run off the main thread. Only hand off the assembly here.
    private void AssemblyLoaded(object? sender, AssemblyLoadEventArgs args) {
        if(args.LoadedAssembly.GetName().Name == "TUFReplay")
            Interlocked.Exchange(ref pending, args.LoadedAssembly);
    }

    public void Tick() {
        if(!enabled) return;
        if(Volatile.Read(ref pending) != null) {
            Assembly? assembly = Interlocked.Exchange(ref pending, null);
            if(assembly != null && connection == null) Connect(assembly);
        }
        // ReplayApi snapshots its providers at begin. Re-enabling Quartz during playback
        // must not count the run, even though this provider won't get its end callback.
        if(joinedLate && connection != null && !connection.IsReplaying()) {
            joinedLate = false;
            provider.OnReplayEnd();
        }
        // Never omit a live input the game can judge. During playback, keep
        // injected keys out of the menu even if gameplay filtering is off.
        inputPause?.Set(ReplaySession.Active ? UICore.IsOpen :
            InputLimiter.IsMenuBlockActive() && (InputLimiter.FeatureActive || ChatterBlocker.ShouldFilter()));
    }

    private void Connect(Assembly assembly) {
        try {
            connection = ReplayConnection.Register(assembly.GetType("TUFReplay.ReplayApi"), provider);
            if(connection == null) return;
            ReplayCalibration.Apply();
            provider.ReadRenderFps = connection.RenderFps;
            Attempts.RecordChanged += RecordChanged;
            AppDomain.CurrentDomain.AssemblyLoad -= AssemblyLoaded;
            joinedLate = connection.IsReplaying();
            if(joinedLate) provider.OnReplayBegin(connection.IsRendering());
            inputPause = ReplayInputPause.Bind(assembly.GetType("TUFReplay.NativeInputPause"));
            ReplaySession.PlaybackCheck = assembly.GetType("TUFReplay.ReplayRuntime")?.GetProperty("IsPlaybackActive")?
                .GetGetMethod()?.CreateDelegate(typeof(Func<bool>)) as Func<bool>;
        } catch(Exception e) { Diag.Warn(e, "TUFReplay connection"); }
    }

    private void RecordChanged() {
        if(connection != null && !ReplaySession.Active && connection.IsRecording())
            connection.AddEvent(new AttemptRecordChanged { Attempts = Attempts.CaptureRecord() });
    }

    internal void Disable() {
        Attempts.RecordChanged -= RecordChanged;
        enabled = false;
        AppDomain.CurrentDomain.AssemblyLoad -= AssemblyLoaded;
        Interlocked.Exchange(ref pending, null);
        inputPause?.Set(false);
        inputPause = null;
        ReplaySession.PlaybackCheck = null;
        ReplayCalibration.Remove();
        connection?.Unregister();
        provider.ReadRenderFps = null;
        connection = null;
        joinedLate = false;
        if(ReplaySession.Active) provider.OnReplayEnd();
    }
}
