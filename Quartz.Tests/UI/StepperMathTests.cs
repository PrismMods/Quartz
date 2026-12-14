using Quartz.UI.Utility;
using static Asserts;
static class StepperMathTests {
    private static bool Near(float a, float b) => Math.Abs(a - b) < 0.00001f;
    public static void TestSnapAndStep() {
        Assert(Near(StepperMath.Snap(1.234f, 0.2f, 4f, 0.01f), 1.23f), "snaps to the nearest step");
        Assert(Near(StepperMath.Snap(1.15f, 0.1f, 4f, 0.05f), 1.15f), "a value already on a step stays put");
        Assert(StepperMath.Snap(7.5f, 0f, 30f, 1f) == 8f, "halfway rounds away from zero");
        Assert(StepperMath.Snap(-5f, 0f, 30f, 1f) == 0f, "clamps below the minimum");
        Assert(StepperMath.Snap(99f, 0f, 30f, 1f) == 30f, "clamps above the maximum");
        Assert(StepperMath.Snap(float.NaN, 10f, 20f, 1f) == 10f, "NaN falls back to the minimum");
        Assert(StepperMath.Step(5f, 1, 0f, 30f, 1f) == 6f, "plus adds one step");
        Assert(StepperMath.Step(5f, -1, 0f, 30f, 1f) == 4f, "minus takes one step");
        Assert(StepperMath.Step(30f, 1, 0f, 30f, 1f) == 30f, "plus stops at the maximum");
        Assert(StepperMath.Step(0f, -3, 0f, 30f, 1f) == 0f, "minus stops at the minimum, whatever the direction size");
        Assert(Near(StepperMath.Step(1f, 1, 0.2f, 4f, 0.01f), 1.01f), "fine steps stay exact");
    }
    public static void TestScrub() {
        Assert(StepperMath.Scrub(5f, 0f, 0f, 30f, 1f) == 5f, "no movement keeps the start");
        Assert(StepperMath.Scrub(5f, 40f, 0f, 30f, 1f) == 15f, "a small range moves a quarter step per pixel");
        Assert(StepperMath.Scrub(10f, StepperMath.ScrubRangePixels, 10f, 1000f, 1f) == 1000f, "the full drag width covers a large range");
        Assert(StepperMath.Scrub(500f, -10000f, 10f, 1000f, 1f) == 10f, "dragging far left clamps to the minimum");
    }
    public static void TestParse() {
        Assert(StepperMath.TryParse("12 px", out float a) && a == 12f, "a unit suffix is ignored");
        Assert(StepperMath.TryParse("1.5x", out float b) && b == 1.5f, "a glued suffix is ignored");
        Assert(StepperMath.TryParse("  -3 ", out float c) && c == -3f, "sign and spaces are fine");
        Assert(StepperMath.TryParse("1,5", out float comma) && comma == 1.5f, "a comma decimal point is read as a dot");
        Assert(StepperMath.TryParse(".5", out float d) && d == 0.5f, "a bare decimal point is fine");
        Assert(StepperMath.TryParse("50 %", out float e) && e == 50f, "a percent sign is ignored");
        Assert(StepperMath.TryParse("2.5.1", out float f) && f == 2.5f, "a second point ends the number");
        Assert(!StepperMath.TryParse("abc", out _), "no digits is not a number");
        Assert(!StepperMath.TryParse("", out _), "empty is not a number");
        Assert(!StepperMath.TryParse(null, out _), "null is not a number");
        Assert(!StepperMath.TryParse("-.", out _), "a sign and a point alone are not a number");
    }
}
