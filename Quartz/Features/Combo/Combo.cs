using System;
using System.Reflection;
using HarmonyLib;
using MonsterLove.StateMachine;
using Quartz.Compat.Game;
using Quartz.Core;
using Quartz.Features.Interop;
using UnityEngine;
namespace Quartz.Features.Combo;
internal static class Combo {
    internal static int Count;
    internal static float PulseStartTime = -1f;
    private static string cachedPopEaseName;
    private static int cachedPopEaseIndex;
    private static string cachedSettleEaseName;
    private static int cachedSettleEaseIndex;
    private static int ResolvePopEase(string name) {
        if(ReferenceEquals(name, cachedPopEaseName)) return cachedPopEaseIndex;
        cachedPopEaseName = name;
        return cachedPopEaseIndex = ComboEase.Resolve(name);
    }
    private static int ResolveSettleEase(string name) {
        if(ReferenceEquals(name, cachedSettleEaseName)) return cachedSettleEaseIndex;
        cachedSettleEaseName = name;
        return cachedSettleEaseIndex = ComboEase.Resolve(name);
    }
    private static void Reset() {
        Count = 0;
        PulseStartTime = -1f;
    }
    internal static (float scale, float intensity) EvaluatePulse(float peakDelta, float duration) {
        ComboSettings conf = ComboOverlay.Conf;
        if(conf != null && conf.NoPopAnim) {
            PulseStartTime = -1f;
            return (1f, 0f);
        }
        if(PulseStartTime < 0f || duration <= 0f) return (1f, 0f);
        float peak = 1f + Mathf.Max(0f, peakDelta);
        float outDur = duration * Mathf.Clamp01(conf?.PopShare ?? 0.3f);
        float settleDur = duration - outDur;
        float elapsed = Time.realtimeSinceStartup - PulseStartTime;
        if(elapsed <= outDur) {
            float t = outDur <= 0f ? 1f : elapsed / outDur;
            float eased = ComboEase.Evaluate(ResolvePopEase(conf?.PopEase), t);
            return (Mathf.LerpUnclamped(1f, peak, eased), eased);
        }
        float settleElapsed = elapsed - outDur;
        if(settleDur <= 0f || settleElapsed >= settleDur) {
            PulseStartTime = -1f;
            return (1f, 0f);
        }
        float k = ComboEase.Evaluate(ResolveSettleEase(conf?.SettleEase), settleElapsed / settleDur);
        return (Mathf.LerpUnclamped(peak, 1f, k), 1f - k);
    }
    [HarmonyPatch(typeof(scnGame), "Play")]
    private static class ResetOnRunStartPatch {
        private static void Postfix() {
            if(!MainCore.IsModEnabled) return;
            Reset();
        }
    }
    [HarmonyPatch(typeof(scrController), "Start")]
    private static class ResetOnControllerStartPatch {
        private static void Postfix(scrController __instance) {
            if(!MainCore.IsModEnabled) return;
            if(__instance.gameworld) Reset();
        }
    }
    [HarmonyPatch(typeof(scrController), "StartLoadingScene")]
    private static class ResetOnRunExitPatch {
        private static void Postfix() {
            if(!MainCore.IsModEnabled) return;
            Reset();
        }
    }
    [HarmonyPatch(typeof(StateBehaviour), "ChangeState", new[] { typeof(Enum) })]
    private static class ResetOnFailPatch {
        private static void Postfix(Enum newState) {
            if(!MainCore.IsModEnabled || newState is not States state) return;
            if(state is States.Fail or States.Fail2) Reset();
        }
    }
    [HarmonyPatch]
    private static class AddHitPatch {
        private static MethodBase TargetMethod() => GameApi.AddHitTarget;
        private static void Postfix(HitMargin hit) {
            if(!MainCore.IsModEnabled) return;
            ComboSettings conf = ComboOverlay.Conf;
            if(conf == null) return;
            // Since 3.4.0 the game reports a midspin as its own judgement and no longer counts it as a perfect; HitKinds files it
            // under auto hits, which Count Auto Hits would add. A midspin neither adds to the combo nor breaks it. (Older games
            // have no Midspin margin and report a perfect, which counts as their perfect count does.)
            if(HitKinds.IsMidspin(hit)) return;
            HitKind kind = HitKinds.Of(hit);
            if(conf.CustomBreak) {
                if(kind == HitKind.Auto) {
                    if(conf.CountAuto) Hit(conf);
                } else if((conf.KeepMask & ComboSettings.ChoosableMask & 1 << KeepBit(hit, kind)) != 0) Hit(conf);
                else Break();
                return;
            }
            bool xpComboMode = conf.XPerfectComboEnabled && XPerfectBridge.Active;
            bool isXPerfect = xpComboMode && kind == HitKind.Perfect
                && XPerfectBridge.JudgeFor(hit) == XPerfectBridge.Judge.X;
            ComboHitAction action = ComboRule.EvaluateHit(
                kind,
                isMidspin: false,
                conf.BreakCondition,
                conf.CountAuto,
                xpComboMode,
                isXPerfect
            );
            if(action == ComboHitAction.Increment) {
                Count++;
                PulseStartTime = conf.NoPopAnim ? -1f : Time.realtimeSinceStartup;
            } else if(action == ComboHitAction.Break) {
                Reset();
            }
        }
        private static void Hit(ComboSettings conf) {
            Count++;
            PulseStartTime = conf.NoPopAnim ? -1f : Time.realtimeSinceStartup;
        }
        private static void Break() {
            Count = 0;
            PulseStartTime = -1f;
        }
        // The tile a hit lands on in the Combo page's judgement bar: XPerfect's grade for a Perfect it grades, else the kind.
        private static int KeepBit(HitMargin hit, HitKind kind) {
            if(kind == HitKind.Perfect && XPerfectBridge.Active)
                switch(XPerfectBridge.JudgeFor(hit)) {
                    case XPerfectBridge.Judge.X: return HideJudgements.JudgementPopupHider.XPerfectPerfectBit;
                    case XPerfectBridge.Judge.Plus: return HideJudgements.JudgementPopupHider.PlusPerfectBit;
                    case XPerfectBridge.Judge.Minus: return HideJudgements.JudgementPopupHider.MinusPerfectBit;
                }
            return (int)kind;
        }
    }
}
