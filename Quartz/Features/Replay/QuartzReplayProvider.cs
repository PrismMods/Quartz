using Quartz.Core;
using Quartz.Features.AprilFools;
using Quartz.Features.Countdown;
using Quartz.Features.KeyViewer;
using Quartz.Features.Overlay;
using Quartz.Game.Stats;
using Quartz.UI;
using Quartz.UI.Utility;
using UnityEngine;
using Attempts = Quartz.Features.PlayCount.PlayCount;

namespace Quartz.Features.Replay;

// Public methods on this internal type are bound by name by TUFReplay.ReplayApi v2.
internal sealed class QuartzReplayProvider {
    private readonly ReplayCanvases canvases = new();
    internal Func<int> ReadRenderFps;

    public QuartzRunState CaptureRunState() => new() {
        Attempts = Attempts.CaptureRecord(),
        KeyCounts = KeyViewerOverlay.CaptureReplayCounts(),
        InputOffsetMs = Calibration.Calibration.CaptureOffset(),
        Countdown = CountdownReplay.Capture(),
        Start = ProgressTracker.Snapshot(),
    };

    public void OnReplayBegin(bool render) {
        ReplaySession.Begin(render);
        OverlayMotion.ResetClock();
        CountdownReplay.Begin();
        Attempts.BeginReplay();
        KeyCaptureCoordinator.CancelCurrent();
        if(QuizOverlay.IsOpen) QuizOverlay.Close();
        if(render && MainCore.Runtime != null) {
            if(UICore.IsOpen) UICore.Close(noAnimate: true);
            OverlayCalibration.BeginRender();
        }
        KeyViewerOverlay.BeginReplay(static () => ReplaySession.Seconds);
    }

    public void OnReplayState(QuartzRunState state, long ticks) {
        ReplaySession.SetClock(ticks);
        ReplaySession.InputOffsetMs = state?.InputOffsetMs;
        ReplaySession.RememberStart(state?.Start);
        // Result-screen seeks restore input without rebuilding hits. Play and
        // the hit tracker's Reset own the run and judgment resets.
        Bpm.ResetClock();
        CountdownReplay.Restore(state?.Countdown);
        Attempts.ResetReplay(state?.Attempts);
        KeyViewerOverlay.ResetReplay(state?.KeyCounts);
    }

    public void OnReplayEvent(AttemptRecordChanged change, long ticks) {
        if(change.Attempts != null) Attempts.UpdateReplay(change.Attempts);
    }

    public void OnReplayClock(long ticks) {
        ReplaySession.SetClock(ticks);
        CountdownReplay.Tick();
    }

    public void OnReplayKey(KeyCode key, int? nativeKey, bool down, long ticks) =>
        KeyViewerOverlay.ReplayKey(key, nativeKey, down, ticks / (double)TimeSpan.TicksPerSecond);

    public void OnReplayKeyCount(KeyCode key, int? nativeKey, int presses, long ticks) =>
        KeyViewerOverlay.RestoreReplayCount(key, nativeKey, presses);

    public void OnReplayKeyState(KeyCode key, int? nativeKey, bool down, long ticks) =>
        KeyViewerOverlay.RestoreReplayHold(key, nativeKey, down);

    public IEnumerable<Canvas> GetReplayCanvases() {
        ReplaySession.RenderFps = ReadRenderFps?.Invoke() ?? 0;
        return canvases.Collect();
    }

    public void OnBeforeFrameCapture() => KeyViewerOverlay.RefreshReplay();

    public void OnReplayEnd() {
        try {
            try { KeyViewerOverlay.EndReplay(); }
            finally { CountdownReplay.End(); }
        } finally {
            ReplaySession.End();
            Attempts.EndReplay();
            Bpm.ResetClock();
            OverlayMotion.ResetClock();
            Combo.Combo.PulseStartTime = -1f;
            OverlayCalibration.EndRender();
            canvases.Restore();
        }
    }
}
