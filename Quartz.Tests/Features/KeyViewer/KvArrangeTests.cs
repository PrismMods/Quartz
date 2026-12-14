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
}
