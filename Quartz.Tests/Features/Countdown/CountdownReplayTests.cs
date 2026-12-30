using Quartz.Features.Countdown;
using static Asserts;
static class CountdownReplayTests {
    private static CountdownReplayState Saved(int checkpoint, double factor) => new() { Checkpoint = checkpoint, Factor = factor };
    private static CountdownReplayPlan Begun() {
        CountdownReplayPlan plan = new();
        plan.Begin();
        return plan;
    }
    public static void TestSavedStateValidation() {
        Assert(new CountdownReplayState().IsValid, "no stretch is valid");
        Assert(Saved(40, 0.5).IsValid && Saved(1, 4096.0).IsValid && Saved(1, 1.0 / 4096.0).IsValid, "powers of two in range are valid");
        foreach(double bad in new[] { 0.0, -2.0, 0.75, 3.0, 8192.0, double.NaN, double.PositiveInfinity })
            Assert(!Saved(40, bad).IsValid, $"factor {bad} is refused");
        Assert(!Saved(0, 0.5).IsValid && !Saved(-3, 0.5).IsValid, "a stretch needs a checkpoint");
        Assert(!Saved(40, 1.0).IsValid, "no stretch has no checkpoint");
    }
    public static void TestSavedStretchSurvivesSeeks() {
        CountdownReplayPlan plan = Begun();
        plan.Restore(Saved(40, 0.5));
        plan.Settle(40, 0.5);
        plan.Restore(Saved(40, 0.5));
        plan.Settle(300, 0.25);
        Assert(plan.Settled && plan.Checkpoint == 40 && plan.Factor == 0.5, "a seek keeps the run's own stretch");
    }
    public static void TestSavedNoneBlocksStretch() {
        CountdownReplayPlan plan = Begun();
        plan.Restore(new CountdownReplayState());
        plan.Settle(300, 0.25);
        Assert(plan.Settled && !plan.Stretches, "a run saved without a stretch never gets one");
    }
    public static void TestOlderRunKeepsFirstStart() {
        CountdownReplayPlan plan = Begun();
        plan.Restore(null);
        Assert(!plan.Settled, "nothing saved leaves the first start to the settings");
        plan.Settle(40, 0.5);
        plan.Restore(null);
        plan.Settle(300, 0.25);
        Assert(plan.Checkpoint == 40 && plan.Factor == 0.5, "null after a seek does not start over");
        plan = Begun();
        plan.Restore(Saved(40, 3.0));
        Assert(!plan.Settled, "damaged data counts as nothing saved");
        plan.Settle(0, 1.0);
        plan.Settle(300, 0.25);
        Assert(!plan.Stretches, "a run from the first tile never stretches at a seek");
    }
    public static void TestLivePlayIsUntouched() {
        CountdownReplayPlan plan = new();
        plan.Restore(Saved(40, 0.5));
        plan.Settle(40, 0.5);
        Assert(!plan.Active && !plan.Settled && !plan.Stretches, "nothing applies outside a replay");
        plan.Begin();
        plan.Restore(Saved(40, 0.5));
        plan.End();
        Assert(!plan.Active && !plan.Settled && plan.Checkpoint == 0 && !plan.Stretches, "ending clears the plan");
        plan.Begin();
        Assert(plan.Active && !plan.Settled, "the next replay starts clean");
    }
    public static void TestClipTimeFollowsShift() {
        static double At(double shift, double length = 100.0) => CountdownReplayPlan.ClipTime(30.0, 2.0, shift, length);
        Assert(At(0.0) == 28.0, "without a shift the clip is at the chart's time");
        Assert(At(5.0) == 23.0, "the clip plays the shift behind the chart");
        Assert(At(-5.0) == 33.0, "a shorter countdown moves it ahead");
        Assert(At(40.0) == 0.0 && Math.Abs(At(0.0, 20.0) - 19.99) < 1e-9, "it stays inside the clip");
    }
}
