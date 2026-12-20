using HarmonyLib;
using Quartz.Core;
using UnityEngine;
using System.Reflection;
using Quartz.Compat.Game;
namespace Quartz.Features.Judgement;
internal static class Judgement {
    internal const int Slots = 9;
    internal static readonly Color[] SlotColors = [
        new(0.78f, 0.35f, 1f, 1f),
        new(1f, 0.22f, 0.22f, 1f),
        new(1f, 0.44f, 0.31f, 1f),
        new(0.63f, 1f, 0.31f, 1f),
        new(0.38f, 1f, 0.31f, 1f),
        new(0.63f, 1f, 0.31f, 1f),
        new(1f, 0.44f, 0.31f, 1f),
        new(1f, 0.22f, 0.22f, 1f),
        new(0.78f, 0.35f, 1f, 1f),
    ];
    private static readonly JudgementTally tally = new();
    internal static void Reset() => tally.Reset();
    internal static int SlotCount(int slot) => tally.SlotCount(slot);
    [HarmonyPatch]
    private static class AddHitPatch {
        private static MethodBase TargetMethod() => GameApi.AddHitTarget;
        private static void Postfix(HitMargin hit) {
            if(MainCore.IsModEnabled) tally.Record(hit);
        }
    }
    [HarmonyPatch(typeof(scnGame), "Play")]
    private static class ResetOnRunStartPatch {
        private static void Postfix() {
            if(MainCore.IsModEnabled) Reset();
        }
    }
    [HarmonyPatch(typeof(scrController), "Start")]
    private static class ResetOnControllerStartPatch {
        private static void Postfix(scrController __instance) {
            if(MainCore.IsModEnabled && __instance.gameworld) Reset();
        }
    }
    [HarmonyPatch(typeof(scrController), "StartLoadingScene")]
    private static class ResetOnRunExitPatch {
        private static void Postfix() {
            if(MainCore.IsModEnabled) Reset();
        }
    }
}
