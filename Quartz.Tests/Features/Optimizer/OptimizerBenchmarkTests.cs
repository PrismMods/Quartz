using System.Diagnostics;
using Quartz.Features.Optimizer;
using static Asserts;
static class OptimizerBenchmarkTests {
    private sealed class FakeEvent { }
    private sealed class FakeDeco(FakeEvent ev) {
        public readonly FakeEvent Source = ev;
    }
    private static readonly Func<FakeDeco, FakeEvent> FakeEventOf = static d => d.Source;
    public static void TestFloorMeshKeyEqualityAndZeroAlloc() {
        FloorMeshKey a = new(false, 90f, 180f, 1.0f, 1.5f, 40);
        FloorMeshKey b = new(false, 90f, 180f, 1.0f, 1.5f, 40);
        FloorMeshKey negZero = new(false, -0.0f, 180f, 1.0f, 1.5f, 40);
        FloorMeshKey posZero = new(false, 0.0f, 180f, 1.0f, 1.5f, 40);
        FloorMeshKey diffAngle = new(false, 90f, 270f, 1.0f, 1.5f, 40);
        FloorMeshKey spriteA = new(true, 10f, 20f, 1f, 2f, 3);
        FloorMeshKey spriteB = new(true, 90f, 180f, 5f, 6f, 40);
        Assert(a.Equals(b) && a.GetHashCode() == b.GetHashCode(), "identical floor mesh keys must match");
        Assert(negZero.Equals(posZero) && negZero.GetHashCode() == posZero.GetHashCode(), "-0f and +0f must normalize to the same key");
        Assert(!a.Equals(diffAngle), "different angles must produce distinct keys");
        Assert(spriteA.Equals(spriteB) && spriteA.GetHashCode() == spriteB.GetHashCode(), "sprite keys must collapse geometry fields");
        Assert(!spriteA.Equals(a), "sprite key must not collide with mesh key");
        Dictionary<FloorMeshKey, int> structMap = new() { [a] = 42 };
        Dictionary<string, int> stringMap = new() { ["90,180,1,1.5,40"] = 42 };
        long structBytes = Alloc.BytesPerOp(() => {
            FloorMeshKey k = new(false, 90f, 180f, 1.0f, 1.5f, 40);
            structMap.TryGetValue(k, out int v);
            Alloc.Consume(v);
        });
        long stringBytes = Alloc.BytesPerOp(() => {
            string k = $"{90f},{180f},{1.0f},{1.5f},{40}";
            stringMap.TryGetValue(k, out int v);
            Alloc.Consume(v);
        });
        Assert(structBytes == 0, $"FloorMeshKey lookup must allocate 0 B/op, measured {structBytes}");
        Assert(stringBytes > 0, $"vanilla string key lookup must allocate >0 B/op, measured {stringBytes}");
    }
    public static void TestVerifiedKeyCacheZeroAllocAndReset() {
        VerifiedKeyCache cache = new();
        Assert(!cache.Contains(null) && !cache.Contains("") && !cache.Contains("bg.png"), "empty cache must miss");
        cache.Mark("bg.png");
        Assert(cache.Contains("bg.png") && cache.Count == 1, "marked key must hit");
        Assert(!cache.Contains("BG.PNG"), "cache must match ordinal like TextureManager.customSprites");
        long hitBytes = Alloc.BytesPerOp(() => Alloc.Consume(cache.Contains("bg.png")));
        Assert(hitBytes == 0, $"VerifiedKeyCache.Contains must allocate 0 B/op, measured {hitBytes}");
        cache.Clear();
        Assert(!cache.Contains("bg.png") && cache.Count == 0, "Clear must invalidate all verified keys");
    }
    public static void TestDecorationEventIndexHandlesReordersAndZeroAlloc() {
        List<FakeDeco> list = [];
        FakeEvent[] events = new FakeEvent[32];
        for(int i = 0; i < events.Length; i++) {
            events[i] = new FakeEvent();
            list.Add(new FakeDeco(events[i]));
        }
        DecorationEventIndex<FakeEvent, FakeDeco> index = new();
        Assert(index.FindIndex(list, events[17], FakeEventOf) == 17, "initial index lookup must match");
        Assert(ReferenceEquals(index.Find(list, events[31], FakeEventOf), list[31]), "initial item lookup must match");
        Assert(index.FindIndex(list, new FakeEvent(), FakeEventOf) == -1, "unknown key must return -1");
        FakeDeco moved = list[31];
        list.RemoveAt(31);
        list.Insert(2, moved);
        Assert(index.FindIndex(list, events[31], FakeEventOf) == 2, "self-validating index must recover after silent reorder");
        Assert(index.FindIndex(list, events[17], FakeEventOf) == 18, "shifted entries must recover after silent reorder");
        list.RemoveAt(2);
        Assert(index.FindIndex(list, events[31], FakeEventOf) == -1, "removed entry must return -1");
        FakeEvent added = new();
        list.Add(new FakeDeco(added));
        index.Invalidate();
        Assert(index.FindIndex(list, added, FakeEventOf) == list.Count - 1, "appended entry must resolve after Invalidate");
        long hitBytes = Alloc.BytesPerOp(() => Alloc.Consume(index.Find(list, events[17], FakeEventOf)));
        Assert(hitBytes == 0, $"warm DecorationEventIndex.Find must allocate 0 B/op, measured {hitBytes}");
    }
    public static void TestDecoShaderStateTransitionsAndZeroAlloc() {
        DecoShaderState state = new();
        object sprite = new();
        object mat = new();
        Assert(!state.MatchesInvisible(), "unprimed state must not skip invisible update");
        Assert(!state.MatchesVisible(sprite, mat, 1f, 1f, 1f, 1f, 1f, 1f, 1f), "unprimed state must not skip visible update");
        state.RecordInvisible();
        Assert(state.MatchesInvisible(), "recorded invisible state must match");
        Assert(!state.MatchesVisible(sprite, mat, 1f, 1f, 1f, 1f, 1f, 1f, 1f), "invisible state must not match visible");
        state.RecordVisible(sprite, mat, 1f, 0.5f, 0.25f, 1f, 0.8f, 2f, 3f);
        Assert(state.MatchesVisible(sprite, mat, 1f, 0.5f, 0.25f, 1f, 0.8f, 2f, 3f), "identical visible inputs must match");
        Assert(!state.MatchesVisible(new object(), mat, 1f, 0.5f, 0.25f, 1f, 0.8f, 2f, 3f), "changed sprite must miss");
        Assert(!state.MatchesVisible(sprite, new object(), 1f, 0.5f, 0.25f, 1f, 0.8f, 2f, 3f), "changed material must miss");
        Assert(!state.MatchesVisible(sprite, mat, 1f, 0.5f, 0.25f, 1f, 0.7f, 2f, 3f), "changed opacity must miss");
        Assert(!state.MatchesVisible(sprite, mat, 1f, 0.5f, 0.25f, 1f, 0.8f, 1f, 3f), "changed repeatX must miss");
        state.MarkShaderActive();
        Assert(state.HadShader && !state.Primed, "active shader must clear primed and flag HadShader");
        Assert(!state.MatchesVisible(sprite, mat, 1f, 0.5f, 0.25f, 1f, 0.8f, 2f, 3f), "HadShader must block skip until cleaned");
        state.RecordVisible(sprite, mat, 1f, 0.5f, 0.25f, 1f, 0.8f, 2f, 3f);
        long bytes = Alloc.BytesPerOp(() => Alloc.Consume(state.MatchesVisible(sprite, mat, 1f, 0.5f, 0.25f, 1f, 0.8f, 2f, 3f)));
        Assert(bytes == 0, $"DecoShaderState.MatchesVisible must allocate 0 B/op, measured {bytes}");
    }
    public static void TestDecoTransformStateDetectionAndZeroAlloc() {
        DecoTransformState state = new();
        Assert(!state.Matches(1f, 2f, 0f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 1f, false, false, 0f, 0f, 0f, 0f, 0f), "unprimed transform state must miss");
        state.Record(1f, 2f, 0.5f, -0.5f, 0.2f, 0.3f, 10f, 20f, 1.5f, 2f, 1f, 1f, 1f, true, true, 5f, 6f, 45f, 5f, 100f);
        Assert(state.Matches(1f, 2f, 0.5f, -0.5f, 0.2f, 0.3f, 10f, 20f, 1.5f, 2f, 1f, 1f, 1f, true, true, 5f, 6f, 45f, 5f, 100f), "identical transform inputs must match");
        Assert(!state.Matches(1.1f, 2f, 0.5f, -0.5f, 0.2f, 0.3f, 10f, 20f, 1.5f, 2f, 1f, 1f, 1f, true, true, 5f, 6f, 45f, 5f, 100f), "changed pivotX must miss");
        Assert(!state.Matches(1f, 2f, 0.5f, -0.5f, 0.2f, 0.3f, 10f, 25f, 1.5f, 2f, 1f, 1f, 1f, true, true, 5f, 6f, 45f, 5f, 100f), "changed rotAngle must miss");
        Assert(!state.Matches(1f, 2f, 0.5f, -0.5f, 0.2f, 0.3f, 10f, 20f, 1.5f, 2f, 1f, 1f, 1f, true, true, 5.5f, 6f, 45f, 5f, 100f), "changed camX must miss");
        Assert(!state.Matches(1f, 2f, 0.5f, -0.5f, 0.2f, 0.3f, 10f, 20f, 1.5f, 2f, 1f, 1f, 1f, true, true, 5f, 6f, 45f, 6f, 100f), "changed camOrtho must miss");
        state.Invalidate();
        Assert(!state.Matches(1f, 2f, 0.5f, -0.5f, 0.2f, 0.3f, 10f, 20f, 1.5f, 2f, 1f, 1f, 1f, true, true, 5f, 6f, 45f, 5f, 100f), "Invalidate must force re-prime");
        state.Record(1f, 2f, 0.5f, -0.5f, 0.2f, 0.3f, 10f, 20f, 1.5f, 2f, 1f, 1f, 1f, true, true, 5f, 6f, 45f, 5f, 100f);
        long bytes = Alloc.BytesPerOp(() => Alloc.Consume(state.Matches(1f, 2f, 0.5f, -0.5f, 0.2f, 0.3f, 10f, 20f, 1.5f, 2f, 1f, 1f, 1f, true, true, 5f, 6f, 45f, 5f, 100f)));
        Assert(bytes == 0, $"DecoTransformState.Matches must allocate 0 B/op, measured {bytes}");
    }
    public static void TestDecoTagMatcherMatchesAndAllocatesNothing() {
        HashSet<string> expected = ["laser", "hazard", "kill"];
        HashSet<string> actualHit = ["bg", "hazard"];
        HashSet<string> actualMiss = ["bg", "fg"];
        Assert(DecoTagMatcher.SharesAnyTag(expected, actualHit), "overlapping tags must match");
        Assert(!DecoTagMatcher.SharesAnyTag(expected, actualMiss), "disjoint tags must not match");
        Assert(!DecoTagMatcher.SharesAnyTag(null, actualHit) && !DecoTagMatcher.SharesAnyTag(expected, null), "null sets must not throw or match");
        long loopBytes = Alloc.BytesPerOp(() => Alloc.Consume(DecoTagMatcher.SharesAnyTag(expected, actualMiss)));
        long linqBytes = Alloc.BytesPerOp(() => Alloc.Consume(expected.Any(t => actualMiss.Contains(t))));
        Assert(loopBytes == 0, $"DecoTagMatcher.SharesAnyTag must allocate 0 B/op, measured {loopBytes}");
        Assert(linqBytes > 0, $"vanilla LINQ .Any(lambda) must allocate >0 B/op, measured {linqBytes}");
    }
    public static void ReportBenchmarks() {
        ReportFloorMeshKeyBench();
        ReportTextureModTimeBench();
        ReportDecorationLookupBench();
        ReportDecoShaderStateBench();
        ReportDecoTransformStateBench();
        ReportHitboxTagMatchBench();
    }
    private static void ReportFloorMeshKeyBench() {
        const int n = 20000;
        float[] a0 = [0f, 90f, 180f, 270f, 45f, 135f, 225f, 315f];
        float[] a1 = [180f, 270f, 0f, 90f, 225f, 315f, 45f, 135f];
        Dictionary<string, int> stringMap = [];
        Dictionary<FloorMeshKey, int> structMap = [];
        for(int i = 0; i < a0.Length; i++) {
            stringMap[$"{a0[i]},{a1[i]},{1.05f},{1.53f},{40}"] = i;
            structMap[new FloorMeshKey(false, a0[i], a1[i], 1.05f, 1.53f, 40)] = i;
        }
        int idx = 0;
        (long strB, double strNs) = Measure(() => {
            int i = idx++ & 7;
            string k = $"{a0[i]},{a1[i]},{1.05f},{1.53f},{40}";
            stringMap.TryGetValue(k, out int v);
            Alloc.Consume(v);
        }, n);
        idx = 0;
        (long keyB, double keyNs) = Measure(() => {
            int i = idx++ & 7;
            FloorMeshKey k = new(false, a0[i], a1[i], 1.05f, 1.53f, 40);
            structMap.TryGetValue(k, out int v);
            Alloc.Consume(v);
        }, n);
        Console.WriteLine($"  FloorMeshKey vanilla string : {strB,4} B/op, {strNs,7:F1} ns/op");
        Console.WriteLine($"  FloorMeshKey struct cache   : {keyB,4} B/op, {keyNs,7:F1} ns/op");
    }
    private static void ReportTextureModTimeBench() {
        string temp = Path.GetTempFileName();
        try {
            DateTime saved = new FileInfo(temp).LastWriteTimeUtc;
            Dictionary<string, DateTime> map = new(StringComparer.Ordinal) { ["deco.png"] = saved };
            VerifiedKeyCache verified = new();
            verified.Mark("deco.png");
            (long statB, double statNs) = Measure(() => {
                bool exists = map.ContainsKey("deco.png");
                DateTime mtime = new FileInfo(temp).LastWriteTimeUtc;
                bool ok = exists && DateTime.Compare(map["deco.png"], mtime) == 0;
                Alloc.Consume(ok);
            }, 4096);
            (long cacheB, double cacheNs) = Measure(() => {
                bool ok = verified.Contains("deco.png") && map.TryGetValue("deco.png", out DateTime _);
                Alloc.Consume(ok);
            }, 20000);
            Console.WriteLine($"  TextureModTime FileInfo stat: {statB,4} B/op, {statNs,7:F1} ns/op");
            Console.WriteLine($"  TextureModTime key cache    : {cacheB,4} B/op, {cacheNs,7:F1} ns/op");
        } finally {
            if(File.Exists(temp)) File.Delete(temp);
        }
    }
    private static void ReportDecorationLookupBench() {
        foreach(int count in new[] { 500, 2000 }) {
            List<FakeDeco> list = new(count);
            FakeEvent[] events = new FakeEvent[count];
            for(int i = 0; i < count; i++) {
                events[i] = new FakeEvent();
                list.Add(new FakeDeco(events[i]));
            }
            DecorationEventIndex<FakeEvent, FakeDeco> index = new();
            Alloc.Consume(index.Find(list, events[0], FakeEventOf));
            int cursor = 0;
            (long findB, double findNs) = Measure(() => {
                FakeEvent target = events[cursor++ % count];
                FakeDeco found = list.Find(d => d.Source == target);
                Alloc.Consume(found);
            }, 4096);
            cursor = 0;
            (long idxB, double idxNs) = Measure(() => {
                FakeEvent target = events[cursor++ % count];
                FakeDeco found = index.Find(list, target, FakeEventOf);
                Alloc.Consume(found);
            }, 20000);
            Console.WriteLine($"  DecoLookup N={count,-4} Find(lambda): {findB,4} B/op, {findNs,7:F1} ns/op");
            Console.WriteLine($"  DecoLookup N={count,-4} O(1) index  : {idxB,4} B/op, {idxNs,7:F1} ns/op");
        }
    }
    private static void ReportDecoShaderStateBench() {
        DecoShaderState state = new();
        object sprite = new();
        object mat = new();
        state.RecordVisible(sprite, mat, 1f, 0.5f, 0.25f, 1f, 0.8f, 2f, 3f);
        (long b, double ns) = Measure(() => {
            Alloc.Consume(state.MatchesVisible(sprite, mat, 1f, 0.5f, 0.25f, 1f, 0.8f, 2f, 3f));
        }, 50000);
        Console.WriteLine($"  DecoShaderState match check : {b,4} B/op, {ns,7:F1} ns/op");
    }
    private static void ReportDecoTransformStateBench() {
        DecoTransformState state = new();
        state.Record(1f, 2f, 0.5f, -0.5f, 0f, 0f, 10f, 20f, 1.5f, 2f, 1f, 1f, 1f, false, false, 0f, 0f, 0f, 0f, 0f);
        (long b, double ns) = Measure(() => {
            Alloc.Consume(state.Matches(1f, 2f, 0.5f, -0.5f, 0f, 0f, 10f, 20f, 1.5f, 2f, 1f, 1f, 1f, false, false, 0f, 0f, 0f, 0f, 0f));
        }, 50000);
        Console.WriteLine($"  DecoTransformState match    : {b,4} B/op, {ns,7:F1} ns/op");
    }
    private static void ReportHitboxTagMatchBench() {
        HashSet<string> expected = ["laser", "hazard", "kill"];
        HashSet<string> actual = ["bg", "fg", "layer2"];
        (long linqB, double linqNs) = Measure(() => {
            Alloc.Consume(expected.Any(t => actual.Contains(t)));
        }, 20000);
        (long loopB, double loopNs) = Measure(() => {
            Alloc.Consume(DecoTagMatcher.SharesAnyTag(expected, actual));
        }, 50000);
        Console.WriteLine($"  HitboxTag vanilla LINQ Any  : {linqB,4} B/op, {linqNs,7:F1} ns/op");
        Console.WriteLine($"  HitboxTag zero-alloc loop   : {loopB,4} B/op, {loopNs,7:F1} ns/op");
    }
    private static (long bytesPerOp, double nsPerOp) Measure(Action body, int iterations) {
        long bytes = Alloc.BytesPerOp(body, Math.Min(iterations, 4096));
        Stopwatch sw = Stopwatch.StartNew();
        for(int i = 0; i < iterations; i++) body();
        sw.Stop();
        double ns = sw.Elapsed.TotalNanoseconds / iterations;
        return (bytes, ns);
    }
}
