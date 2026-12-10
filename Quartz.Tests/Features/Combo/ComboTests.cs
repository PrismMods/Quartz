using Newtonsoft.Json.Linq;
using Quartz.Compat.Game;
using Quartz.Features.Combo;
using static Asserts;
static class ComboTests {
    public static void TestNonPerfectDefaultMatchesPurePerfectBehavior() {
        Assert(ComboRule.EvaluateHit(HitKind.Perfect, false, ComboBreakCondition.NonPerfect, true, false, false) == ComboHitAction.Increment, "Perfect increments");
        Assert(ComboRule.EvaluateHit(HitKind.EarlyPerfect, false, ComboBreakCondition.NonPerfect, true, false, false) == ComboHitAction.Break, "EarlyPerfect breaks");
        Assert(ComboRule.EvaluateHit(HitKind.LatePerfect, false, ComboBreakCondition.NonPerfect, true, false, false) == ComboHitAction.Break, "LatePerfect breaks");
        Assert(ComboRule.EvaluateHit(HitKind.VeryEarly, false, ComboBreakCondition.NonPerfect, true, false, false) == ComboHitAction.Break, "VeryEarly breaks");
        Assert(ComboRule.EvaluateHit(HitKind.VeryLate, false, ComboBreakCondition.NonPerfect, true, false, false) == ComboHitAction.Break, "VeryLate breaks");
        Assert(ComboRule.EvaluateHit(HitKind.TooEarly, false, ComboBreakCondition.NonPerfect, true, false, false) == ComboHitAction.Break, "TooEarly breaks");
        Assert(ComboRule.EvaluateHit(HitKind.TooLate, false, ComboBreakCondition.NonPerfect, true, false, false) == ComboHitAction.Break, "TooLate breaks");
        Assert(ComboRule.EvaluateHit(HitKind.Multipress, false, ComboBreakCondition.NonPerfect, true, false, false) == ComboHitAction.Break, "Multipress breaks");
        Assert(ComboRule.EvaluateHit(HitKind.FailMiss, false, ComboBreakCondition.NonPerfect, true, false, false) == ComboHitAction.Break, "FailMiss breaks");
        Assert(ComboRule.EvaluateHit(HitKind.FailOverload, false, ComboBreakCondition.NonPerfect, true, false, false) == ComboHitAction.Break, "FailOverload breaks");
        Assert(ComboRule.EvaluateHit(HitKind.OverPress, false, ComboBreakCondition.NonPerfect, true, false, false) == ComboHitAction.Break, "OverPress breaks");
        Assert(ComboRule.EvaluateHit(HitKind.FailedFloor, false, ComboBreakCondition.NonPerfect, true, false, false) == ComboHitAction.Break, "FailedFloor breaks");
        Assert(ComboRule.EvaluateHit(HitKind.Unknown, false, ComboBreakCondition.NonPerfect, true, false, false) == ComboHitAction.Break, "Unknown breaks");
    }

    public static void TestBreakConditionThresholds() {
        // EarlyLate: EPerfect/Perfect/LPerfect increment, Early/Late and worse break.
        foreach(HitKind k in new[] { HitKind.Perfect, HitKind.EarlyPerfect, HitKind.LatePerfect })
            Assert(ComboRule.EvaluateHit(k, false, ComboBreakCondition.EarlyLate, true, false, false) == ComboHitAction.Increment, $"EarlyLate increments on {k}");
        foreach(HitKind k in new[] { HitKind.VeryEarly, HitKind.VeryLate, HitKind.TooEarly, HitKind.TooLate, HitKind.Multipress, HitKind.FailMiss, HitKind.FailOverload, HitKind.OverPress, HitKind.FailedFloor, HitKind.Unknown })
            Assert(ComboRule.EvaluateHit(k, false, ComboBreakCondition.EarlyLate, true, false, false) == ComboHitAction.Break, $"EarlyLate breaks on {k}");

        // TooEarlyLate: all five tile-clearing hits increment, TooEarly/TooLate and worse break.
        foreach(HitKind k in new[] { HitKind.Perfect, HitKind.EarlyPerfect, HitKind.LatePerfect, HitKind.VeryEarly, HitKind.VeryLate })
            Assert(ComboRule.EvaluateHit(k, false, ComboBreakCondition.TooEarlyLate, true, false, false) == ComboHitAction.Increment, $"TooEarlyLate increments on {k}");
        foreach(HitKind k in new[] { HitKind.TooEarly, HitKind.TooLate, HitKind.Multipress, HitKind.FailMiss, HitKind.FailOverload, HitKind.OverPress, HitKind.FailedFloor, HitKind.Unknown })
            Assert(ComboRule.EvaluateHit(k, false, ComboBreakCondition.TooEarlyLate, true, false, false) == ComboHitAction.Break, $"TooEarlyLate breaks on {k}");

        // MissOrDeath: tile-clearing hits increment, non-tile bad taps ignore, misses/overloads/fails break.
        foreach(HitKind k in new[] { HitKind.Perfect, HitKind.EarlyPerfect, HitKind.LatePerfect, HitKind.VeryEarly, HitKind.VeryLate })
            Assert(ComboRule.EvaluateHit(k, false, ComboBreakCondition.MissOrDeath, true, false, false) == ComboHitAction.Increment, $"MissOrDeath increments on {k}");
        foreach(HitKind k in new[] { HitKind.TooEarly, HitKind.TooLate, HitKind.Multipress, HitKind.Unknown })
            Assert(ComboRule.EvaluateHit(k, false, ComboBreakCondition.MissOrDeath, true, false, false) == ComboHitAction.Ignore, $"MissOrDeath ignores {k}");
        foreach(HitKind k in new[] { HitKind.FailMiss, HitKind.FailOverload, HitKind.OverPress, HitKind.FailedFloor })
            Assert(ComboRule.EvaluateHit(k, false, ComboBreakCondition.MissOrDeath, true, false, false) == ComboHitAction.Break, $"MissOrDeath breaks on {k}");
    }

    public static void TestMidspinAutoAndXPerfectComposition() {
        foreach(ComboBreakCondition cond in ComboRule.AllBreakConditions) {
            Assert(ComboRule.EvaluateHit(HitKind.Auto, isMidspin: true, cond, countAuto: true, xPerfectMode: false, isXPerfect: false) == ComboHitAction.Ignore, $"midspin ignored under {cond} with CountAuto");
            Assert(ComboRule.EvaluateHit(HitKind.Auto, isMidspin: true, cond, countAuto: false, xPerfectMode: true, isXPerfect: false) == ComboHitAction.Ignore, $"midspin ignored under {cond} with XPerfect");
            Assert(ComboRule.EvaluateHit(HitKind.Auto, isMidspin: false, cond, countAuto: true, xPerfectMode: false, isXPerfect: false) == ComboHitAction.Increment, $"Auto increments when CountAuto on under {cond}");
            Assert(ComboRule.EvaluateHit(HitKind.Auto, isMidspin: false, cond, countAuto: false, xPerfectMode: false, isXPerfect: false) == ComboHitAction.Ignore, $"Auto ignored when CountAuto off under {cond}");
            Assert(ComboRule.EvaluateHit(HitKind.Auto, isMidspin: false, cond, countAuto: true, xPerfectMode: true, isXPerfect: false) == ComboHitAction.Increment, $"Auto increments in XPerfect mode when CountAuto on under {cond}");
            Assert(ComboRule.EvaluateHit(HitKind.Auto, isMidspin: false, cond, countAuto: false, xPerfectMode: true, isXPerfect: false) == ComboHitAction.Ignore, $"Auto ignored in XPerfect mode when CountAuto off under {cond}");
            // XPerfect (X Only) overrides looser break conditions.
            Assert(ComboRule.EvaluateHit(HitKind.Perfect, false, cond, true, xPerfectMode: true, isXPerfect: true) == ComboHitAction.Increment, $"XPerfect increments on X under {cond}");
            Assert(ComboRule.EvaluateHit(HitKind.Perfect, false, cond, true, xPerfectMode: true, isXPerfect: false) == ComboHitAction.Break, $"XPerfect breaks on +/- Perfect under {cond}");
            Assert(ComboRule.EvaluateHit(HitKind.EarlyPerfect, false, cond, true, xPerfectMode: true, isXPerfect: false) == ComboHitAction.Break, $"XPerfect breaks on EarlyPerfect under {cond}");
        }
    }

    public static void TestBreakConditionSerializationRoundTrip() {
        foreach(ComboBreakCondition cond in ComboRule.AllBreakConditions) {
            JObject obj = new() { ["BreakCondition"] = ComboRule.SerializeBreakCondition(cond) };
            Assert(ComboRule.ParseBreakCondition(obj, "BreakCondition") == cond, $"round-trips {cond}");
        }
        // Backward compatibility: missing key or null token preserves default NonPerfect.
        Assert(ComboRule.ParseBreakCondition(null, "BreakCondition") == ComboBreakCondition.NonPerfect, "null token defaults to NonPerfect");
        Assert(ComboRule.ParseBreakCondition(new JObject(), "BreakCondition") == ComboBreakCondition.NonPerfect, "missing key defaults to NonPerfect");
        Assert(ComboRule.ParseBreakCondition(new JObject(), "BreakCondition", ComboBreakCondition.MissOrDeath) == ComboBreakCondition.MissOrDeath, "missing key keeps caller fallback");
        // Case-insensitive string & valid numeric values parse; invalid/out-of-range values fall back.
        Assert(ComboRule.ParseBreakCondition(new JObject { ["BreakCondition"] = "missordeath" }, "BreakCondition") == ComboBreakCondition.MissOrDeath, "case-insensitive name parses");
        Assert(ComboRule.ParseBreakCondition(new JObject { ["BreakCondition"] = 2 }, "BreakCondition") == ComboBreakCondition.TooEarlyLate, "valid integer parses");
        Assert(ComboRule.ParseBreakCondition(new JObject { ["BreakCondition"] = "99" }, "BreakCondition") == ComboBreakCondition.NonPerfect, "undefined numeric string falls back");
        Assert(ComboRule.ParseBreakCondition(new JObject { ["BreakCondition"] = 99 }, "BreakCondition") == ComboBreakCondition.NonPerfect, "out-of-range int falls back");
        Assert(ComboRule.ParseBreakCondition(new JObject { ["BreakCondition"] = 9999999999999L }, "BreakCondition") == ComboBreakCondition.NonPerfect, "overflow int falls back");
        Assert(ComboRule.ParseBreakCondition(new JObject { ["BreakCondition"] = "NotARealMode" }, "BreakCondition") == ComboBreakCondition.NonPerfect, "unknown string falls back");
        Assert(ComboRule.SerializeBreakCondition((ComboBreakCondition)99) == "NonPerfect", "undefined enum serializes as NonPerfect");
    }
}
