using System.Reflection;
using HarmonyLib;
using Quartz.Addons;
using Quartz.Compat.Game;
using UnityEngine;
namespace Quartz.Features.Replay;

// A restart seek may rebuild twice, at Checkpoint and PlayerControl. Each pass
// calls Reset then AddHit for every past judgment, all in the same frame.
[HarmonyPatch]
internal static class ReplayHitReset {
    private static int frame = -1;
    internal static bool Rebuilding => ReplaySession.Active && frame == Time.frameCount;

    private static bool Prepare() => GameApi.TrackerResetTarget != null;
    private static MethodBase TargetMethod() => GameApi.TrackerResetTarget;
    private static void Postfix() {
        if(!ReplaySession.Active) return;
        Clear();
        frame = Time.frameCount;
        AddonEvents.RaiseReplayJudgmentsReset();
    }

    internal static void Clear() {
        frame = -1;
        Combo.Combo.Reset();
        Judgement.Judgement.Reset();
    }
}
