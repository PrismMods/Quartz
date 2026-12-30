#nullable enable
using System;
namespace Quartz.Features.Countdown;
/// <summary>
/// The countdown stretch a recorded run was played with, saved with the run by TUFReplay. Stretching moves the entry time
/// of every tile after the checkpoint, and the run's keys and hits are timed on that moved timeline.
/// </summary>
internal sealed class CountdownReplayState {
    public int Checkpoint;
    public double Factor = 1.0;
    internal bool Stretches => Factor != 1.0;
    internal bool IsValid => Stretches ? Checkpoint > 0 && IsPow2Factor(Factor) : Checkpoint == 0;
    // ChoosePow2Factor only ever picks these; anything else did not come from the feature.
    private static bool IsPow2Factor(double factor) {
        if(double.IsNaN(factor) || double.IsInfinity(factor) || factor <= 0.0) return false;
        for(int k = -12; k <= 12; k++)
            if(factor == Math.Pow(2.0, k)) return true;
        return false;
    }
}
/// <summary>
/// Which stretch a replay uses. A saved one decides from the start. Without one (an older recording), the run's first
/// start picks it from the current settings, and later seeks keep it: they must not stretch at the tile they land on.
/// </summary>
internal sealed class CountdownReplayPlan {
    internal bool Active { get; private set; }
    internal bool Settled { get; private set; }
    internal int Checkpoint { get; private set; }
    internal double Factor { get; private set; } = 1.0;
    internal bool Stretches => Factor != 1.0;
    internal void Begin() {
        End();
        Active = true;
    }
    internal void End() {
        Active = false;
        Settled = false;
        Checkpoint = 0;
        Factor = 1.0;
    }
    /// <summary>Takes the saved stretch. TUFReplay hands it over again after each seek, null included, so null changes nothing.</summary>
    internal void Restore(CountdownReplayState? saved) {
        if(Active && saved is { IsValid: true }) Set(saved.Checkpoint, saved.Factor);
    }
    /// <summary>The run's first start has applied its stretch; a factor of 1 is none.</summary>
    internal void Settle(int checkpoint, double factor) {
        if(Active && !Settled) Set(checkpoint, factor);
    }
    private void Set(int checkpoint, double factor) {
        Checkpoint = checkpoint;
        Factor = factor;
        Settled = true;
    }
    /// <summary>Where in its clip the song belongs on a stretched timeline: <paramref name="shift"/> seconds behind the chart.</summary>
    internal static double ClipTime(double chartTime, double countdown, double shift, double length) =>
        Math.Min(Math.Max(0.0, length - 0.01), Math.Max(0.0, chartTime - countdown - shift));
}
