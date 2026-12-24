using Quartz.Features.AprilFools;
using Quartz.Features.Countdown;
using Quartz.Features.KeyViewer;
using Quartz.UI.Utility;
using UnityEngine;
using Attempts = Quartz.Features.PlayCount.PlayCount;

namespace Quartz.Features.Replay;

// Public methods on this internal type are bound by name by TUFReplay.ReplayApi v2.
internal sealed class QuartzReplayProvider {
    public QuartzRunState CaptureRunState() => new() {
        Attempts = Attempts.CaptureRecord(),
        KeyCounts = KeyViewerOverlay.CaptureReplayCounts(),
        InputOffsetMs = Calibration.Calibration.CaptureOffset(),
        Countdown = CountdownReplay.Capture(),
    };

    public void OnReplayBegin(bool render) {
        ReplaySession.Begin(render);
        CountdownReplay.Begin();
        Attempts.BeginReplay();
        KeyCaptureCoordinator.CancelCurrent();
        if(QuizOverlay.IsOpen) QuizOverlay.Close();
        KeyViewerOverlay.BeginReplay(static () => ReplaySession.Seconds);
    }

    public void OnReplayState(QuartzRunState state, long ticks) {
        ReplaySession.SetClock(ticks);
        ReplaySession.InputOffsetMs = state?.InputOffsetMs;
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

    public void OnBeforeFrameCapture() => KeyViewerOverlay.RefreshReplay();

    public void OnReplayEnd() {
        try { KeyViewerOverlay.EndReplay(); }
        finally {
            CountdownReplay.End();
            Attempts.EndReplay();
            ReplaySession.End();
        }
    }
}
