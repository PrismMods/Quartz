using Quartz.Features.Replay;

namespace Quartz.Features.PlayCount;

public sealed partial class PlayCount {
    // A replay can end on the results screen. Only a new live Play may write to
    // playDatas again, even if the player has just disabled and re-enabled Quartz.
    private static bool replayRun;
    private static AttemptRecord replayRecord;
    private static bool replayFailed;
    internal static event Action RecordChanged;

    internal static AttemptRecord CaptureRecord() => new() {
        Session = sessionAttempts,
        Total = currentMapData?.TotalAttempts ?? 0,
        BestStart = BestStartForCurrentMap(),
        Best = BestForCurrentMap(),
        Frozen = runHadFail || runUsedAuto,
    };

    internal static void BeginReplay() {
        replayRun = true;
        ResetReplay(null);
    }

    internal static void ResetReplay(AttemptRecord record) {
        replayRecord = record ?? new AttemptRecord();
        replayFailed = replayRecord.Frozen;
    }

    internal static void UpdateReplay(AttemptRecord record) {
        // A late map lookup can improve the saved best without undoing the
        // progress already shown for this attempt.
        record.Observe(replayRecord.BestStart, replayRecord.Best);
        replayRecord = record;
        replayFailed |= record.Frozen;
    }

    internal static void EndReplay() => replayRecord = null;
}
