using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Quartz.Compat.Game;
namespace Quartz.Features.Combo;
public enum ComboBreakCondition {
    NonPerfect = 0,
    EarlyLate = 1,
    TooEarlyLate = 2,
    MissOrDeath = 3,
}
public enum ComboHitAction {
    Ignore = 0,
    Increment = 1,
    Break = 2,
}
public static class ComboRule {
    public static readonly IReadOnlyList<ComboBreakCondition> AllBreakConditions = [
        ComboBreakCondition.NonPerfect,
        ComboBreakCondition.EarlyLate,
        ComboBreakCondition.TooEarlyLate,
        ComboBreakCondition.MissOrDeath,
    ];
    public static ComboHitAction EvaluateHit(
        HitKind kind,
        bool isMidspin,
        ComboBreakCondition breakCondition,
        bool countAuto,
        bool xPerfectMode,
        bool isXPerfect
    ) {
        if(isMidspin) return ComboHitAction.Ignore;
        if(kind == HitKind.Auto) return countAuto ? ComboHitAction.Increment : ComboHitAction.Ignore;
        if(xPerfectMode) return kind == HitKind.Perfect && isXPerfect ? ComboHitAction.Increment : ComboHitAction.Break;
        return breakCondition switch {
            ComboBreakCondition.EarlyLate => kind switch {
                HitKind.Perfect or HitKind.EarlyPerfect or HitKind.LatePerfect => ComboHitAction.Increment,
                _ => ComboHitAction.Break,
            },
            ComboBreakCondition.TooEarlyLate => kind switch {
                HitKind.Perfect or HitKind.EarlyPerfect or HitKind.LatePerfect
                    or HitKind.VeryEarly or HitKind.VeryLate => ComboHitAction.Increment,
                _ => ComboHitAction.Break,
            },
            ComboBreakCondition.MissOrDeath => kind switch {
                HitKind.Perfect or HitKind.EarlyPerfect or HitKind.LatePerfect
                    or HitKind.VeryEarly or HitKind.VeryLate => ComboHitAction.Increment,
                HitKind.FailMiss or HitKind.FailOverload
                    or HitKind.OverPress or HitKind.FailedFloor => ComboHitAction.Break,
                _ => ComboHitAction.Ignore,
            },
            _ => kind == HitKind.Perfect ? ComboHitAction.Increment : ComboHitAction.Break,
        };
    }
    public static string SerializeBreakCondition(ComboBreakCondition value) =>
        Enum.IsDefined(typeof(ComboBreakCondition), value)
            ? value.ToString()
            : ComboBreakCondition.NonPerfect.ToString();
    public static ComboBreakCondition ParseBreakCondition(
        JToken token,
        string key,
        ComboBreakCondition fallback = ComboBreakCondition.NonPerfect
    ) {
        JToken raw = token?[key];
        if(raw == null) return fallback;
        if(raw.Type == JTokenType.String) {
            string text = raw.Value<string>();
            if(!string.IsNullOrWhiteSpace(text)
                && Enum.TryParse(text, true, out ComboBreakCondition parsed)
                && Enum.IsDefined(typeof(ComboBreakCondition), parsed)) {
                return parsed;
            }
            return fallback;
        }
        if(raw.Type == JTokenType.Integer) {
            long numeric = raw.Value<long>();
            if(numeric >= int.MinValue && numeric <= int.MaxValue
                && Enum.IsDefined(typeof(ComboBreakCondition), (int)numeric)) {
                return (ComboBreakCondition)(int)numeric;
            }
            return fallback;
        }
        return fallback;
    }
}
