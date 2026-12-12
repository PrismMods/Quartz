using Quartz.UI.Utility;
using static Asserts;
static class IndexIndicatorLayoutTests {
    public static void TestBarFallback() {
        float exact = IndexIndicatorLayout.RequiredWidth(5);
        Assert(exact == 66f, "one wide pill, four narrow ones, four gaps");
        Assert(!IndexIndicatorLayout.UseBar(5, exact), "pills that just fit stay pills");
        Assert(IndexIndicatorLayout.UseBar(5, exact - 1f), "one unit short falls back to the bar");
        Assert(!IndexIndicatorLayout.UseBar(1, 1f), "a single item never needs a bar");
        Assert(!IndexIndicatorLayout.UseBar(50, 0f), "no width yet means no decision yet");
        Assert(IndexIndicatorLayout.BarDotX(0, 50, 200f) == 0f, "first item sits at the left edge");
        Assert(IndexIndicatorLayout.BarDotX(49, 50, 200f) == 200f - IndexIndicatorLayout.BarDotWidth, "last item ends at the right edge");
        Assert(IndexIndicatorLayout.BarDotX(-1, 50, 200f) == 0f, "no selection");
    }
}
