using Attempts = Quartz.Features.PlayCount.PlayCount;

namespace Quartz.Features.Replay;

// Public methods on this internal type are bound by name by TUFReplay.ReplayApi v2.
internal sealed class QuartzReplayProvider {
    public QuartzRunState CaptureRunState() => new() {
        Attempts = Attempts.CaptureRecord(),
    };

    public void OnReplayBegin(bool render) {
        ReplaySession.Begin(render);
        Attempts.BeginReplay();
    }

    public void OnReplayState(QuartzRunState state, long ticks) {
        ReplaySession.SetClock(ticks);
        Attempts.ResetReplay(state?.Attempts);
    }

    public void OnReplayEvent(AttemptRecordChanged change, long ticks) {
        if(change.Attempts != null) Attempts.UpdateReplay(change.Attempts);
    }

    public void OnReplayClock(long ticks) => ReplaySession.SetClock(ticks);

    public void OnReplayEnd() {
        Attempts.EndReplay();
        ReplaySession.End();
    }
}
