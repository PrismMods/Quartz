using Quartz.Features.KeyViewer.Layout;
using static Asserts;
static class KvArrangeTests {
    public static void TestNewElementLandsBesideWhatIsAlreadyThere() {
        KvRect fresh = new(100f, 0f, 60f, 60f);
        Assert(KvArrange.FreeShiftX(fresh, [], 0f) == 0f, "an empty spot keeps the element where it was asked for");
        List<KvRect> taken = [new(100f, 0f, 60f, 60f), new(165f, 0f, 60f, 60f)];
        Assert(KvArrange.FreeShiftX(fresh, taken, 0f) == 130f, "a taken spot steps right past every element in the way");
        Assert(KvArrange.FreeShiftX(fresh, [new(0f, 200f, 60f, 60f)], 0f) == 0f, "an element on another row does not push it");
    }
    public static void TestDuplicateBuildsARow() {
        KvRect key = new(0f, 0f, 60f, 60f);
        Assert(KvArrange.DuplicateShiftX(key, []) == 65f, "a copy goes one width plus the gap to the right");
        Assert(KvArrange.DuplicateShiftX(key, [new(65f, 0f, 60f, 60f)]) == 130f, "a copy skips past a neighbour already there");
        KvRect group = KvArrange.Bounds([new(0f, 0f, 60f, 60f), new(65f, 0f, 60f, 60f)]);
        Assert(group.W == 125f && group.H == 60f, "bounds cover the whole group");
        Assert(KvArrange.DuplicateShiftX(group, []) == 130f, "a group copy moves by the group's width");
    }
    static KvElement Box(float x, float y, float w, float h) =>
        KvElement.Wrap(new Newtonsoft.Json.Linq.JObject { ["dx"] = x, ["dy"] = y, ["width"] = w, ["height"] = h }, KvElementKind.Key);
    public static void TestAlignUsesTheSelectionBounds() {
        KvElement a = Box(0f, 0f, 60f, 60f), b = Box(100f, 30f, 40f, 20f);
        KvArrange.Align([a, b], KvAlign.CenterX);
        Assert(a.X == 40f && b.X == 50f, "centers meet on the middle of the group's bounds");
        KvArrange.Align([a, b], KvAlign.CenterY);
        Assert(a.Y == 0f && b.Y == 20f, "middles meet on the middle of the group's bounds");
        KvArrange.Align([a, b], KvAlign.Right);
        Assert(a.X + a.W == 100f && b.X + b.W == 100f, "right edges meet the rightmost edge");
        KvArrange.Align([a, b], KvAlign.Top);
        Assert(a.Y == 0f && b.Y == 0f, "top edges meet the topmost edge");
        KvElement solo = Box(7f, 7f, 10f, 10f);
        KvArrange.Align([solo], KvAlign.Left);
        Assert(solo.X == 7f, "a single element has nothing to align to");
    }
    public static void TestSpreadKeepsTheEndsAndEvensTheMiddle() {
        KvElement a = Box(0f, 0f, 10f, 10f), b = Box(15f, 0f, 10f, 10f), c = Box(100f, 0f, 10f, 10f);
        KvArrange.Spread([c, a, b], true);
        Assert(a.X == 0f && c.X == 100f, "the outermost elements stay");
        Assert(b.X == 50f, "the middle one sits halfway");
    }
    public static void TestReadingOrderGoesAcrossThenDown() {
        KvElement topRight = Box(70f, 2f, 60f, 60f), topLeft = Box(0f, 0f, 60f, 60f);
        KvElement bottom = Box(0f, 70f, 60f, 60f), tall = Box(140f, 0f, 60f, 130f);
        List<KvElement> order = KvArrange.ReadingOrder([bottom, tall, topRight, topLeft]);
        Assert(order[0] == topLeft && order[1] == topRight, "a slightly uneven row still reads left to right");
        Assert(order[2] == bottom && order[3] == tall, "the next row also reads left to right");
        Assert(KvArrange.ReadingOrder(null).Count == 0, "nothing selected binds nothing");
    }
}
