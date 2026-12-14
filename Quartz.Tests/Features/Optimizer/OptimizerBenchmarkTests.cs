using System.Diagnostics;
using Quartz.Features.Optimizer;
using static Asserts;
static class OptimizerBenchmarkTests {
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
    public static void ReportBenchmarks() {
        ReportFloorMeshKeyBench();
        ReportTextureModTimeBench();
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
    private static (long bytesPerOp, double nsPerOp) Measure(Action body, int iterations) {
        long bytes = Alloc.BytesPerOp(body, Math.Min(iterations, 4096));
        Stopwatch sw = Stopwatch.StartNew();
        for(int i = 0; i < iterations; i++) body();
        sw.Stop();
        double ns = sw.Elapsed.TotalNanoseconds / iterations;
        return (bytes, ns);
    }
}
