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
    private static HoldRenderInputs SampleHold(object head, object tail, object next) => new() {
        Head = head,
        Tail = tail,
        Next = next,
        StartExtend = -1f,
        NextExtend = -1f,
        TileSize = 1.5f,
        StartX = 3f,
        StartY = 4f,
        HeadX = 1.5f,
        TailX = 4.5f,
        StartRadius = 1f,
        TailRadius = 1f,
        HeadScale = 1f,
        TailScale = 1f,
        ExitAngle = 1.5707963267948966,
        TouchR = 1f,
        TouchA = 1f,
        CompletionEased = 1f,
        Completion = 1f,
        HeadOpacity = 1f,
        TailOpacity = 1f,
        HoldOpacity = 1f,
        RendererEnabled = true,
    };
    public static void TestHoldRenderStateDetectionAndZeroAlloc() {
        object head = new();
        object tail = new();
        object next = new();
        HoldRenderState state = new();
        HoldRenderInputs inputs = SampleHold(head, tail, next);
        Assert(!state.Matches(inputs, 0), "unprimed hold state must miss");
        state.Record(inputs, 0);
        Assert(state.Matches(inputs, 0), "identical hold inputs must match");
        Assert(!state.Matches(inputs, 1), "a new epoch must miss");
        HoldRenderInputs moved = inputs;
        moved.TailY = 0.25f;
        Assert(!state.Matches(moved, 0), "moved tail floor must miss");
        HoldRenderInputs faded = inputs;
        faded.HeadOpacity = 0.5f;
        Assert(!state.Matches(faded, 0), "head opacity change must miss");
        HoldRenderInputs filling = inputs;
        filling.CompletionEased = 0.5f;
        Assert(!state.Matches(filling, 0), "hold progress change must miss");
        HoldRenderInputs hidden = inputs;
        hidden.RendererEnabled = false;
        Assert(!state.Matches(hidden, 0), "externally toggled renderer must miss");
        HoldRenderInputs retargeted = inputs;
        retargeted.Tail = new object();
        Assert(!state.Matches(retargeted, 0), "a different tail floor must miss");
        HoldRenderInputs extending = inputs;
        extending.NextExtend = 0.5f;
        Assert(!state.Matches(extending, 0), "extend animation change must miss");
        HoldRenderInputs nan = inputs;
        nan.HeadScale = float.NaN;
        state.Record(nan, 0);
        Assert(!state.Matches(nan, 0), "NaN inputs must never match");
        state.Record(inputs, 0);
        state.Invalidate();
        Assert(!state.Matches(inputs, 0), "Invalidate must force re-prime");
        state.Record(inputs, 0);
        long bytes = Alloc.BytesPerOp(() => Alloc.Consume(state.Matches(inputs, 0)));
        Assert(bytes == 0, $"HoldRenderState.Matches must allocate 0 B/op, measured {bytes}");
    }
    public static void ReportBenchmarks() {
        ReportFloorMeshKeyBench();
        ReportDecorationLookupBench();
        ReportDecoShaderStateBench();
        ReportDecoTransformStateBench();
        ReportHoldRenderStateBench();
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
    private static void ReportHoldRenderStateBench() {
        HoldRenderState state = new();
        HoldRenderInputs inputs = SampleHold(new object(), new object(), new object());
        state.Record(inputs, 0);
        (long b, double ns) = Measure(() => Alloc.Consume(state.Matches(inputs, 0)), 50000);
        Console.WriteLine($"  HoldRenderState match       : {b,4} B/op, {ns,7:F1} ns/op");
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
