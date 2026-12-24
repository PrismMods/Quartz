using System;
using System.Collections.Generic;
using ADOFAI;
using Quartz.Core;
namespace Quartz.Features.Countdown;
internal static class CountdownHaywire {
    private static readonly List<StretchedFloorState> ModifiedFloors = [];
    private static List<scrFloor> stretchedFloorsRef;
    private static bool audioShiftApplied;
    private static double scrubbedDspTimeSong;
    internal static double TimelineShift { get; private set; }
    internal static bool SpeedOverrideActive { get; private set; }
    internal static bool AttemptPending { get; set; }
    internal static int PendingCheckpoint { get; set; } = -1;
    internal static int AppliedCheckpoint { get; private set; }
    internal static double AppliedFactor { get; private set; } = 1.0;
    // A settled replay stretches as the recorded run did, whatever the settings and the tile a seek starts from.
    internal static bool WantsStretch(int checkpoint) => CountdownReplay.Plan.Settled
        ? CountdownReplay.Plan.Stretches
        : CountdownFeature.Active && checkpoint != 0;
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
        SpeedOverrideActive = false;
        TimelineShift = 0.0;
        AppliedCheckpoint = 0;
        AppliedFactor = 1.0;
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
        if(!WantsStretch(cp)) return;
        CountdownReplayPlan replay = CountdownReplay.Plan;
        if(replay.Settled) cp = replay.Checkpoint;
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
        double factor = replay.Settled ? replay.Factor : FactorFromSettings(tickBpm);
        if(factor == 1.0) return;
        int firstStretched = Math.Max(1, cp - 5);
        maker.CalculateFloorEntryTimes();
        double firstHitEntryOld = floors[cp + 1].entryTime;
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
        TimelineShift = floors[cp + 1].entryTime - firstHitEntryOld;
        stretchedFloorsRef = floors;
        SpeedOverrideActive = true;
        AppliedCheckpoint = cp;
        AppliedFactor = factor;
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
    private static double FactorFromSettings(double tickBpm) {
        CountdownSettings conf = CountdownFeature.Conf;
        return ChoosePow2Factor(tickBpm, conf.MinBpm, Math.Max(conf.MinBpm, conf.MaxBpm));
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
    internal static void NoteScrubbed(scrConductor conductor) {
        if(conductor != null) scrubbedDspTimeSong = conductor.dspTimeSong;
    }
    // TUFReplay's in-place seeks move the song clock and set the clip to the chart's time, without the pull-back above.
    internal static void RealignSong() {
        if(!SpeedOverrideActive || !audioShiftApplied) return;
        scrConductor conductor = scrConductor.instance;
        if(conductor == null || conductor.dspTimeSong == scrubbedDspTimeSong) return;
        NoteScrubbed(conductor);
        if(conductor.song == null || conductor.song.clip == null) return;
        double target = ClipTime(conductor);
        if(Math.Abs(conductor.song.time - target) > 0.02) conductor.song.time = (float)target;
    }
    internal static double ClipTime(scrConductor conductor) {
        double countdown = conductor.separateCountdownTime ? conductor.crotchetAtStart * conductor.countdownTicks : 0.0;
        double chartTime = conductor.songposition_minusi + (scrConductor.calibration_i * conductor.song.pitch) + conductor.addoffset;
        return CountdownReplayPlan.ClipTime(chartTime, countdown, TimelineShift, conductor.song.clip.length);
    }
    internal static void OnScrubCompleted() {
        if(SpeedOverrideActive) AttemptPending = false;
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
