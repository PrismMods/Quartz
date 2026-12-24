#nullable enable
using Quartz.Features.Replay;
namespace Quartz.Features.Countdown;

internal static class CountdownReplay {
    internal static readonly CountdownReplayPlan Plan = new();
    private static FeatureContext? temporary;

    // Saving a neutral value distinguishes an unmodified run from an older recording.
    internal static CountdownReplayState Capture() => CountdownHaywire.SpeedOverrideActive
        ? new CountdownReplayState { Checkpoint = CountdownHaywire.AppliedCheckpoint, Factor = CountdownHaywire.AppliedFactor }
        : new CountdownReplayState();

    internal static void Begin() => Plan.Begin();

    internal static void Restore(CountdownReplayState? saved) {
        Plan.Restore(saved);
        if(Plan.Stretches) EnsurePatches();
    }

    // A recorded stretch affects every hit time, even if the user has since disabled
    // Countdown. Borrow just the timing patches without loading a page or changing settings.
    internal static void EnsurePatches() {
        if(temporary != null || FeatureService.Find("countdown")?.Active == true) return;
        temporary = new FeatureContext(new FeatureAttribute("replay.countdown", "gameplay", 0, "Countdown", "SECTION_COUNTDOWN") {
            Patches = [typeof(CountdownPatches).Namespace!],
        });
        temporary.PatchAll();
        temporary.ApplyPatches();
    }

    internal static void ReleasePatches() {
        temporary?.RemovePatches();
        temporary = null;
    }

    internal static void Tick() {
        if(!CountdownHaywire.SpeedOverrideActive || ReplaySession.Rendering) return;
        try { CountdownHaywire.RealignSong(); }
        catch(Exception e) { CountdownWorld.Warn(e, "Replay"); }
    }

    internal static void End() {
        Plan.End();
        ReleasePatches();
        CountdownHaywire.AttemptPending = false;
        CountdownHaywire.PendingCheckpoint = -1;
        try { CountdownHaywire.RestoreSpeeds(); }
        catch(Exception e) {
            CountdownHaywire.ClearBookkeeping();
            CountdownWorld.Warn(e, "Replay restore");
        }
    }
}
