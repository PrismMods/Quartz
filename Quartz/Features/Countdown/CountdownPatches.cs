using System.Collections.Generic;
using ADOFAI;
using HarmonyLib;
namespace Quartz.Features.Countdown;
internal static class CountdownPatches {
    [HarmonyPatch(typeof(scrController), nameof(scrController.Start_Rewind))]
    internal static class StartRewindPatch {
        private static void Postfix() {
            CountdownHaywire.PendingCheckpoint = -1;
            if(GCS.checkpointNum == 0) {
                CountdownHaywire.RestoreSpeeds();
                CountdownHaywire.AttemptPending = false;
                return;
            }
            CountdownHaywire.AttemptPending = CountdownFeature.Active;
            CountdownHaywire.ApplyStretch(GCS.checkpointNum);
        }
    }
    [HarmonyPatch(typeof(scrController), nameof(scrController.Scrub))]
    internal static class InitialScrubPatch {
        private static void Postfix() => CountdownHaywire.OnScrubCompleted();
    }
    [HarmonyPatch(typeof(scrConductor), nameof(scrConductor.ScrubMusicToTime))]
    internal static class HaywireScrubMusicPatch {
        private static void Prefix(scrConductor __instance, ref double newTime, out double __state) {
            __state = CountdownHaywire.ClaimAudioShift(__instance, newTime);
            newTime -= __state;
        }
        private static void Postfix(scrConductor __instance, double __state) {
            if(__state != 0.0) CountdownHaywire.RestoreLogicalClock(__instance, __state);
        }
    }
    [HarmonyPatch(typeof(scrController), "WaitForStartCo")]
    internal static class HaywireWaitForStartPatch {
        private static void Prefix() {
            if(GCS.checkpointNum == 0) {
                CountdownHaywire.RestoreSpeeds();
                CountdownHaywire.AttemptPending = false;
                return;
            }
            CountdownHaywire.AttemptPending = CountdownFeature.Active;
            CountdownHaywire.ApplyStretch();
        }
    }
    [HarmonyPatch(typeof(scnGame), "Play")]
    internal static class HaywirePlayPatch {
        private static void Prefix(int seqID) {
            CountdownHaywire.PendingCheckpoint = seqID;
            CountdownHaywire.AttemptPending = CountdownFeature.Active && seqID != 0;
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
    [HarmonyPatch(typeof(scrPlanet), nameof(scrPlanet.SwitchChosen))]
    internal static class HaywireSwitchChosenPatch {
        private static void Prefix(scrPlanet __instance, out bool __state) =>
            __state = CountdownHaywire.BeginJudging(__instance);
        private static void Finalizer(bool __state) {
            if(__state) CountdownHaywire.EndJudging();
        }
    }
    [HarmonyPatch(typeof(scrMisc), nameof(scrMisc.GetHitMarginInSec))]
    internal static class HaywireHitMarginSecPatch {
        // Priority.First (800): literal avoids referencing a compile-time const missing from IL-derived stubs.
        [HarmonyPriority(800)]
        private static void Prefix(ref float floorBpm) => CountdownHaywire.UnstretchFloorBpm(ref floorBpm);
    }
    [HarmonyPatch(typeof(scrMisc), nameof(scrMisc.GetHitMarginInDeg))]
    internal static class HaywireHitMarginDegPatch {
        [HarmonyPriority(800)]
        private static void Prefix(ref float hitAngle, float refAngle, ref float floorBpm) =>
            CountdownHaywire.UnstretchHitAngleAndBpm(ref hitAngle, refAngle, ref floorBpm);
    }
    [HarmonyPatch(typeof(scrHitErrorMeter), nameof(scrHitErrorMeter.AddHit))]
    internal static class HaywireHitErrorMeterPatch {
        private static void Prefix(ref float angleDiff, scrPlanet planet, scrFloor hitFloor, out (scrFloor floor, float speed) __state) =>
            __state = CountdownHaywire.BeginErrorMeter(ref angleDiff, planet, hitFloor);
        private static void Finalizer((scrFloor floor, float speed) __state) =>
            CountdownHaywire.EndErrorMeter(__state);
    }
    [HarmonyPatch(typeof(scrPlayer), "CheckPostHoldFail")]
    internal static class HaywirePostHoldFailPatch {
        private static bool Prefix(scrPlayer __instance, long? targetTick) =>
            !CountdownHaywire.TryCheckStretchedPostHoldFail(__instance, targetTick);
    }
    [HarmonyPatch(typeof(scrController), "Checkpoint_Update")]
    internal static class HaywireCheckpointUpdatePatch {
        private static bool Prefix(scrController __instance, double ___startTime) =>
            !CountdownHaywire.TryRunStretchedCheckpointUpdate(__instance, ___startTime);
    }
}
