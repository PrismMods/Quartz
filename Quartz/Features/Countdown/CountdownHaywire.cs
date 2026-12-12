using System;
using System.Collections.Generic;
using ADOFAI;
using Quartz.Core;
using UnityEngine;
namespace Quartz.Features.Countdown;
internal static class CountdownHaywire {
    private static readonly List<StretchedFloorState> ModifiedFloors = [];
    private static List<scrFloor> stretchedFloorsRef;
    private static scrFloor stretchedCheckpointFloor;
    private static float originalCheckpointSpeed;
    private static double stretchFactor = 1.0;
    private static double controlEntryTime;
    private static int judgingDepth;
    private static bool audioShiftApplied;
    internal static double TimelineShift { get; private set; }
    internal static bool SpeedOverrideActive { get; private set; }
    internal static bool AttemptPending { get; set; }
    internal static int PendingCheckpoint { get; set; } = -1;
    internal static void RestoreSpeeds() {
        if(ModifiedFloors.Count == 0) return;
        scrLevelMaker maker = scrLevelMaker.instance;
        List<scrFloor> floors = maker?.listFloors;
        if(maker != null && floors != null && ReferenceEquals(floors, stretchedFloorsRef)) {
            foreach(StretchedFloorState state in ModifiedFloors) {
                if(state.Index >= floors.Count) continue;
                scrFloor floor = floors[state.Index];
                floor.speed = state.Speed;
                floor.extraBeats = state.ExtraBeats;
                floor.holdLength = state.HoldLength;
            }
            maker.CalculateFloorEntryTimes();
            RebakeFxStartTimes(floors);
        }
        ClearBookkeeping();
    }
    internal static void ClearBookkeeping() {
        ModifiedFloors.Clear();
        stretchedFloorsRef = null;
        stretchedCheckpointFloor = null;
        originalCheckpointSpeed = 0f;
        stretchFactor = 1.0;
        controlEntryTime = 0.0;
        judgingDepth = 0;
        SpeedOverrideActive = false;
        TimelineShift = 0.0;
        audioShiftApplied = false;
    }
    internal static void ApplyStretch(int checkpoint = -1) {
        try {
            RestoreSpeeds();
            Stretch(checkpoint);
        } catch(Exception e) {
            CountdownWorld.Warn(e, "Haywire");
            try { RestoreSpeeds(); } catch(Exception inner) { CountdownWorld.Warn(inner, "Haywire"); }
            ClearBookkeeping();
        }
    }
    private static void Stretch(int checkpoint) {
        int cp = checkpoint >= 0
            ? checkpoint
            : PendingCheckpoint >= 0 ? PendingCheckpoint : GCS.checkpointNum;
        if(!CountdownFeature.Active || cp == 0) return;
        scrConductor conductor = scrConductor.instance;
        scrLevelMaker maker = scrLevelMaker.instance;
        List<scrFloor> floors = maker?.listFloors;
        if(conductor == null || conductor.song == null || maker == null || floors == null) return;
        if(cp <= 0 || cp >= floors.Count - 1) return;
        scrFloor cpFloor = floors[cp];
        double tickBpm = (double)conductor.bpm
            * cpFloor.speed
            * (cpFloor.numPlanets * 0.5f)
            * conductor.song.pitch
            * conductor.countdownSpeedMultiplier;
        if(tickBpm <= 0.0 || double.IsNaN(tickBpm) || double.IsInfinity(tickBpm)) return;
        CountdownSettings conf = CountdownFeature.Conf;
        double factor = ChoosePow2Factor(tickBpm, conf.MinBpm, Math.Max(conf.MinBpm, conf.MaxBpm));
        if(factor == 1.0) return;
        int firstStretched = Math.Max(1, cp - 5);
        maker.CalculateFloorEntryTimes();
        double firstHitEntryOld = floors[cp + 1].entryTime;
        double firstTileWindowOld = firstHitEntryOld - cpFloor.entryTimeAfterExtraBeats;
        float cpOriginalSpeed = cpFloor.speed;
        float heldBeats = 0f;
        double holdBeatDrift = 0.0;
        for(int i = firstStretched; i <= cp; i++) {
            scrFloor floor = floors[i];
            ModifiedFloors.Add(new StretchedFloorState(i, floor.speed, floor.extraBeats, floor.holdLength));
            floor.speed *= (float)factor;
            if(floor.extraBeats > 0f) {
                heldBeats += floor.extraBeats;
                floor.extraBeats *= (float)factor;
            }
            if(floor.holdLength <= 0) continue;
            int scaledHold = Math.Max(0, (int)Math.Round(floor.holdLength * factor, MidpointRounding.AwayFromZero));
            heldBeats += floor.holdLength * 2;
            holdBeatDrift += (scaledHold / factor - floor.holdLength) * 2;
            floor.holdLength = scaledHold;
        }
        maker.CalculateFloorEntryTimes();
        RebakeFxStartTimes(floors);
        double firstHitEntryNew = floors[cp + 1].entryTime;
        TimelineShift = firstHitEntryNew - firstHitEntryOld;
        stretchedFloorsRef = floors;
        stretchedCheckpointFloor = cpFloor;
        originalCheckpointSpeed = cpOriginalSpeed;
        // Practice starts keep a slower countdown's wider window. Authored checkpoints always use chart timing.
        stretchFactor = factor < 1.0 && cpFloor.GetComponent<ffxCheckpoint>() == null ? 1.0 : factor;
        controlEntryTime = firstHitEntryNew - firstTileWindowOld;
        SpeedOverrideActive = true;
        audioShiftApplied = false;
        CountdownWorld.Log(
            $"haywire clamp: {tickBpm:0.#} BPM -> {tickBpm * factor:0.#} BPM "
                + $"(speed x{factor} on tiles {firstStretched}-{cp}, timeline +{TimelineShift:0.###}s)");
        if(heldBeats > 0f)
            CountdownWorld.Log(
                $"haywire held {heldBeats:0.###} pause/free-roam/hold beats at their real length "
                    + $"(extraBeats and holdLength x{factor} on the stretched tiles"
                    + (Math.Abs(holdBeatDrift) > 0.0005
                        ? $", {holdBeatDrift:+0.###;-0.###} beats of hold rounding"
                        : "")
                    + ")");
    }
    internal static double ClaimAudioShift(scrConductor conductor, double scrubTime) {
        if(audioShiftApplied || !SpeedOverrideActive || TimelineShift == 0.0) return 0.0;
        if(conductor == null || conductor.song == null || conductor.song.clip == null) return 0.0;
        float pitch = conductor.song.pitch;
        if(pitch <= 0f || float.IsNaN(pitch) || float.IsInfinity(pitch)) return 0.0;
        audioShiftApplied = true;
        double countdownLead =
            conductor.separateCountdownTime ? conductor.crotchetAtStart * conductor.countdownTicks : 0.0;
        double baseSongTime = scrubTime + conductor.addoffset - countdownLead;
        double limit = Math.Max(0.0, conductor.song.clip.length - 0.01);
        double target = Math.Min(limit, Math.Max(0.0, baseSongTime - TimelineShift));
        double shift = baseSongTime - target;
        double residual = TimelineShift - shift;
        if(Math.Abs(residual) > 0.0005)
            CountdownWorld.Log(
                $"haywire audio pull-back clamped inside the clip: moved {shift:0.###}s "
                    + $"of {TimelineShift:0.###}s ({residual:0.###}s residual desync)");
        else
            CountdownWorld.Log(
                $"haywire audio pull-back: scrub {scrubTime:0.###}s -> song {target:0.###}s "
                    + $"(shift {shift:0.###}s)");
        return shift;
    }
    internal static void RestoreLogicalClock(scrConductor conductor, double shift) {
        if(conductor == null || conductor.song == null) return;
        float pitch = conductor.song.pitch;
        if(pitch <= 0f || float.IsNaN(pitch) || float.IsInfinity(pitch)) return;
        conductor.dspTimeSong -= shift / pitch;
        if(ADOBase.playerManager == null) return;
        foreach(scrPlayer player in ADOBase.playerManager) {
            if(player != null) player.lastHit += shift;
        }
    }
    internal static void OnScrubCompleted() {
        if(SpeedOverrideActive) AttemptPending = false;
    }
    private static bool IsStretchedCheckpointFloor(scrFloor floor) =>
        SpeedOverrideActive && stretchFactor != 1.0 && floor != null && ReferenceEquals(floor, stretchedCheckpointFloor);
    internal static bool BeginJudging(scrPlanet planet) {
        if(planet == null || !IsStretchedCheckpointFloor(planet.currfloor)) return false;
        judgingDepth++;
        return true;
    }
    internal static void EndJudging() {
        if(judgingDepth > 0) judgingDepth--;
    }
    internal static void UnstretchFloorBpm(ref float floorBpm) {
        if(judgingDepth <= 0 || !SpeedOverrideActive || stretchFactor == 1.0) return;
        floorBpm = (float)(floorBpm / stretchFactor);
    }
    internal static void UnstretchHitAngleAndBpm(ref float hitAngle, float refAngle, ref float floorBpm) {
        if(judgingDepth <= 0 || !SpeedOverrideActive || stretchFactor == 1.0) return;
        hitAngle = refAngle + (float)((hitAngle - refAngle) / stretchFactor);
        floorBpm = (float)(floorBpm / stretchFactor);
    }
    internal static (scrFloor floor, float speed) BeginErrorMeter(ref float angleDiff, scrPlanet planet, scrFloor hitFloor) {
        scrFloor floor = hitFloor ?? planet?.player?.currFloor?.prevfloor;
        if(floor == null || !IsStretchedCheckpointFloor(floor)) return default;
        float stretched = floor.speed;
        floor.speed = originalCheckpointSpeed;
        angleDiff = (float)(angleDiff / stretchFactor);
        return (floor, stretched);
    }
    internal static void EndErrorMeter((scrFloor floor, float speed) state) {
        if(state.floor != null) state.floor.speed = state.speed;
    }
    internal static bool TryCheckStretchedPostHoldFail(scrPlayer player, long? targetTick) {
        if(player == null || !IsStretchedCheckpointFloor(player.currFloor)) return false;
        if(targetTick.HasValue) AsyncInputUtils.AdjustAngle(player, targetTick.Value);
        scrConductor conductor = scrConductor.instance;
        scrController controller = scrController.instance;
        scrLevelMaker maker = scrLevelMaker.instance;
        PlanetarySystem system = player.planetarySystem;
        scrPlanet chosen = system?.chosenPlanet;
        if(conductor == null || conductor.song == null || controller == null || maker == null || system == null || chosen == null) return false;
        double minAngleMargin = scrMisc.GetAdjustedAngleBoundaryInDeg(
            GCS.difficulty,
            (float)((double)conductor.bpm * originalCheckpointSpeed),
            conductor.song.pitch).Counted * 0.01745329238474369;
        double limit = (controller.noFail || player.currFloor.isSafe)
            ? minAngleMargin * 1.01
            : Math.Max(3.1415927410125732, minAngleMargin * 2.0);
        double angleOver = (chosen.angle - chosen.targetExitAngle) / stretchFactor;
        if(!system.isCW) angleOver = -angleOver;
        if(controller.gameworld && maker.listFloors.Count > player.currFloor.seqID + 1 && angleOver > limit)
            player.Die();
        return true;
    }
    internal static bool TryRunStretchedCheckpointUpdate(scrController controller, double startTime) {
        if(!SpeedOverrideActive || stretchFactor == 1.0 || controller == null) return false;
        scrLevelMaker maker = scrLevelMaker.instance;
        List<scrFloor> floors = maker?.listFloors;
        if(floors == null || GCS.checkpointNum <= 0 || GCS.checkpointNum >= floors.Count) return false;
        if(!ReferenceEquals(floors[GCS.checkpointNum], stretchedCheckpointFloor)) return false;
        scrConductor conductor = scrConductor.instance;
        if(conductor == null || conductor.song == null) return false;
        if(ADOBase.isLevelEditor && ADOBase.editor != null && ADOBase.editor.inStrictlyEditingMode) return true;
        double songPos = conductor.songposition_minusi;
        double fadeEnd = stretchedCheckpointFloor.entryTimeAfterExtraBeats;
        double fadeDenom = fadeEnd - startTime;
        double fadeT = fadeDenom > 0.0 ? (songPos - startTime) / fadeDenom : 1.0;
        conductor.song.volume = Mathf.Lerp(0f, controller.startVolume, (float)fadeT);
        if(songPos >= controlEntryTime) controller.ChangeState(States.PlayerControl);
        if(controller.camy != null && controller.camy.followMode && controller.chosenPlanet != null) {
            Vector3 pos = controller.chosenPlanet.transform.position;
            pos.z = controller.camy.transform.position.z;
            controller.camy.topos = pos;
        }
        return true;
    }
    private static void RebakeFxStartTimes(List<scrFloor> floors) {
        scrConductor conductor = scrConductor.instance;
        if(conductor == null) return;
        foreach(scrFloor floor in floors) {
            foreach(ffxPlusBase fx in floor.GetComponents<ffxPlusBase>()) {
                try {
                    fx.SetStartTime(conductor.bpm, fx.degreeOffset);
                } catch(Exception e) {
                    Diag.Ignore(e);
                }
            }
        }
    }
    internal static double ChoosePow2Factor(double bpm, double min, double max) {
        double bestFactor = 1.0;
        double bestDistance = double.MaxValue;
        int bestSteps = int.MaxValue;
        for(int k = -12; k <= 12; k++) {
            double factor = Math.Pow(2.0, k);
            double result = bpm * factor;
            double distance = result < min ? min - result : result > max ? result - max : 0.0;
            int steps = Math.Abs(k);
            if(distance < bestDistance - 0.0001
                || (Math.Abs(distance - bestDistance) <= 0.0001 && steps < bestSteps)) {
                bestDistance = distance;
                bestSteps = steps;
                bestFactor = factor;
            }
        }
        return bestFactor;
    }
}
