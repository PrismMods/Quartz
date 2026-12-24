using System.Collections.Generic;
using ADOFAI;
using HarmonyLib;
namespace Quartz.Features.Countdown;
internal static class CountdownPatches {
    [HarmonyPatch(typeof(scrController), nameof(scrController.Start_Rewind))]
    internal static class StartRewindPatch {
        private static void Postfix() {
            // Opening a level rewinds too; only a play is the run's start.
            bool fromPlay = CountdownHaywire.PendingCheckpoint >= 0;
            CountdownHaywire.PendingCheckpoint = -1;
            if(GCS.checkpointNum != 0 || CountdownReplay.Plan.Stretches) {
                CountdownHaywire.AttemptPending = CountdownHaywire.WantsStretch(GCS.checkpointNum);
                CountdownHaywire.ApplyStretch(GCS.checkpointNum);
            }
            if(fromPlay) CountdownReplay.Plan.Settle(CountdownHaywire.AppliedCheckpoint, CountdownHaywire.AppliedFactor);
        }
    }
    [HarmonyPatch(typeof(scrController), nameof(scrController.Scrub))]
    internal static class InitialScrubPatch {
        private static void Postfix() => CountdownHaywire.OnScrubCompleted();
    }
    [HarmonyPatch(typeof(scrConductor), nameof(scrConductor.ScrubMusicToTime))]
    internal static class HaywireScrubMusicPatch {
        // Priority.First, which the CI stubs lack: OrbitRender's prefix replaces this method in replay renders, and Harmony
        // skips the prefixes after it.
        [HarmonyPriority(800)]
        private static void Prefix(scrConductor __instance, ref double newTime, out double __state) {
            __state = CountdownHaywire.ClaimAudioShift(__instance, newTime);
            newTime -= __state;
        }
        private static void Postfix(scrConductor __instance, double __state) {
            if(__state != 0.0) CountdownHaywire.RestoreLogicalClock(__instance, __state);
            CountdownHaywire.NoteScrubbed(__instance);
        }
    }
    [HarmonyPatch(typeof(scrController), "WaitForStartCo")]
    internal static class HaywireWaitForStartPatch {
        private static void Prefix() {
            if(GCS.checkpointNum == 0 && !CountdownReplay.Plan.Stretches) return;
            CountdownHaywire.AttemptPending = CountdownHaywire.WantsStretch(GCS.checkpointNum);
            CountdownHaywire.ApplyStretch();
        }
    }
    [HarmonyPatch(typeof(scnGame), "Play")]
    internal static class HaywirePlayPatch {
        private static void Prefix(int seqID) {
            CountdownHaywire.PendingCheckpoint = seqID;
            CountdownHaywire.AttemptPending = CountdownHaywire.WantsStretch(seqID);
        }
    }
    [HarmonyPatch(typeof(scnGame), "ApplyEventsToFloors",
        new[] { typeof(List<scrFloor>), typeof(LevelData), typeof(scrLevelMaker), typeof(List<LevelEvent>) })]
    internal static class HaywireApplyEventsPatch {
        private static void Postfix() {
            CountdownHaywire.RestoreSpeeds();
            CountdownHaywire.ClearBookkeeping();
            if(CountdownHaywire.AttemptPending) CountdownHaywire.ApplyStretch();
        }
    }
    [HarmonyPatch(typeof(scrConductor), "SetupConductorWithLevelData")]
    internal static class HaywireSetupConductorPatch {
        private static void Postfix() {
            CountdownHaywire.RestoreSpeeds();
            CountdownHaywire.AttemptPending = false;
            CountdownHaywire.PendingCheckpoint = -1;
        }
    }
}
