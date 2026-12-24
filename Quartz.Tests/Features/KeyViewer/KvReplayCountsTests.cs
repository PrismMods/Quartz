using Quartz.Features.KeyViewer;
using static Asserts;

static class KvReplayCountsTests {
    public static void DuplicateKeys() {
        var seen = new Dictionary<int, int>();
        string first = KvReplayCounts.NextId(seen, 97);
        string other = KvReplayCounts.NextId(seen, 98);
        string second = KvReplayCounts.NextId(seen, 97);
        Assert(first != other && first != second, "distinct counter ids");
        var counts = new KvReplayCounts();
        counts.Reset(new() { [first] = 12, [second] = 90 });
        counts.Edge(97, true);
        counts.Edge(97, true);
        Assert(counts.Count(97, first) == 13 && counts.Count(97, second) == 91, "repeat counted twice");
        Assert(counts.Count(98, other) == 0, "another key was counted");
        seen.Clear();
        Assert(first == KvReplayCounts.NextId(seen, 97), "a rebuild must keep the ids");
    }

    public static void Seek() {
        var start = new Dictionary<string, int> { ["97"] = 12 };
        var counts = new KvReplayCounts();
        counts.Reset(start);
        counts.Edge(97, true);
        counts.Reset(start);
        counts.Restore(97, 10);
        Assert(counts.Count(97, "97") == 22, "seek counts from the start");
        counts.Edge(97, true);
        Assert(counts.Count(97, "97") == 23, "held input leaked through the seek");
        counts.Reset(start);
        counts.Restore(97, 1);
        Assert(counts.Count(97, "97") == 13 && start["97"] == 12, "backward seek mutated the snapshot");
        counts.Restore(97, 7);
        Assert(counts.Count(97, "97") == 20, "two native keys mapping to the same box must both count");
        counts.Restore(97, int.MaxValue);
        Assert(counts.Count(97, "97") == int.MaxValue, "combined native counts overflowed");
    }

    public static void HeldState() {
        var counts = new KvReplayCounts();
        counts.Reset(new() { ["97"] = 10 });
        counts.SetHeld(97, true);
        counts.Edge(97, true);
        Assert(counts.Count(97, "97") == 10 && counts.IsHeld(97), "an existing hold was counted again");
        counts.Edge(97, false);
        counts.Edge(97, true);
        Assert(counts.Count(97, "97") == 11, "first new press was lost");
        counts.Reset(null);
        Assert(!counts.IsHeld(97), "seek retained the old hold");
        counts.Restore(97, 42);
        counts.SetHeld(97, true);
        counts.SetHeld(97, false);
        Assert(!counts.IsHeld(97) && counts.Count(97, "97") == 42, "release altered the restored count");
    }

    public static void MissingCounts() {
        var counts = new KvReplayCounts();
        counts.Reset(new() { ["97"] = -3, ["98"] = int.MaxValue });
        Assert(counts.Count(97, "97") == 0, "negative count");
        counts.Edge(98, true);
        Assert(counts.Count(98, "98") == int.MaxValue, "counter wrapped");
        counts.Reset(null);
        Assert(counts.Count(98, "98") == 0, "old run inherited counts");
    }
}
