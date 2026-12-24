#nullable enable
using Quartz.Features.Countdown;
namespace Quartz.Features.Replay;

// ReplayApi serializes the public members by name. Keep transient calculations internal.
internal sealed class QuartzRunState {
    public AttemptRecord? Attempts { get; set; }
    public Dictionary<string, int>? KeyCounts { get; set; }
    public float? InputOffsetMs { get; set; }
    public CountdownReplayState? Countdown { get; set; }
}

internal sealed class AttemptRecord {
    public int Session { get; set; }
    public int Total { get; set; }
    public float BestStart { get; set; }
    public float Best { get; set; }

    internal void Observe(float start, float progress) {
        if(!(progress > start && progress <= 1f && progress - start > Best - BestStart)) return;
        BestStart = start;
        Best = progress;
    }
}

// The map's final identity can arrive after a run has started recording.
internal sealed class AttemptRecordChanged {
    public AttemptRecord? Attempts { get; set; }
}
