namespace Quartz.Features.Replay;

// Public methods on this internal type are bound by name by TUFReplay.ReplayApi v2.
internal sealed class QuartzReplayProvider {
    public void OnReplayBegin(bool render) => ReplaySession.Begin(render);

    public void OnReplayClock(long ticks) => ReplaySession.SetClock(ticks);

    public void OnReplayEnd() => ReplaySession.End();
}
