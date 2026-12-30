#nullable enable
using Quartz.Features.Countdown;
namespace Quartz.Features.Replay;

// ReplayApi serializes the public members by name. Keep transient calculations internal.
internal sealed class QuartzRunState {
    public AttemptRecord? Attempts { get; set; }
    public Dictionary<string, int>? KeyCounts { get; set; }
    public float? InputOffsetMs { get; set; }
    public CountdownReplayState? Countdown { get; set; }
    public ReplayRunStart? Start { get; set; }
}

internal sealed class ReplayRunStart {
    public bool FirstTile { get; set; }
    public float Progress { get; set; }
    public float MapTimeRatio { get; set; }
    public int Checkpoints { get; set; }

    internal bool Valid => Checkpoints >= 0 && Progress is >= 0 and <= 1 && MapTimeRatio is >= 0 and <= 1;
}

internal sealed class AttemptRecord {
    public int Session { get; set; }
    public int Total { get; set; }
    public float BestStart { get; set; }
    public float Best { get; set; }
    public bool Frozen { get; set; }

    internal void Observe(float start, float progress) {
        if(Frozen || !(progress > start && progress <= 1f && progress - start > Best - BestStart)) return;
        BestStart = start;
        Best = progress;
    }
}

// A late map lookup, auto toggle or the first miss can change the visible record.
internal sealed class AttemptRecordChanged {
    public AttemptRecord? Attempts { get; set; }
}
