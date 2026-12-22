using System.Diagnostics;
using System.Runtime.CompilerServices;
static class Alloc {
    private static class Sink<T> { internal static T Value; }
    public static long BytesPerOp(Action body, int iterations = 4096) =>
        BytesFor(body, iterations) / iterations;
    public static double NsPerOp(Action body, int iterations = 4096) {
        if(body == null) throw new ArgumentNullException(nameof(body));
        if(iterations < 1) throw new ArgumentOutOfRangeException(nameof(iterations));
        for(int i = 0; i < Math.Min(64, iterations); i++) body();
        long start = Stopwatch.GetTimestamp();
        for(int i = 0; i < iterations; i++) body();
        long elapsed = Stopwatch.GetTimestamp() - start;
        return elapsed * 1_000_000_000.0 / Stopwatch.Frequency / iterations;
    }
    public static double NanosecondsPerOp(Action body, int iterations = 16384) => NsPerOp(body, iterations);
    public static (long BytesPerOp, double NsPerOp) Measure(Action body, int iterations = 256, int warmup = 16) {
        if(body == null) throw new ArgumentNullException(nameof(body));
        if(iterations < 1) throw new ArgumentOutOfRangeException(nameof(iterations));
        for(int i = 0; i < warmup; i++) body();
        long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
        long beforeTicks = Stopwatch.GetTimestamp();
        for(int i = 0; i < iterations; i++) body();
        long afterTicks = Stopwatch.GetTimestamp();
        long afterBytes = GC.GetAllocatedBytesForCurrentThread();
        double ns = (afterTicks - beforeTicks) * 1_000_000_000.0 / Stopwatch.Frequency / iterations;
        return ((afterBytes - beforeBytes) / iterations, ns);
    }
    public static long BytesFor(Action body, int iterations = 4096) {
        if(body == null) throw new ArgumentNullException(nameof(body));
        if(iterations < 1) throw new ArgumentOutOfRangeException(nameof(iterations));
        Warm(body);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for(int i = 0; i < iterations; i++) body();
        long after = GC.GetAllocatedBytesForCurrentThread();
        return after - before;
    }
    private static void Warm(Action body) {
        for(int i = 0; i < 64; i++) body();
        long a = GC.GetAllocatedBytesForCurrentThread();
        long b = GC.GetAllocatedBytesForCurrentThread();
        if(a != b) throw new InvalidOperationException("allocation counter is not stable on this runtime; measurements would be noise");
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Consume<T>(T value) => Sink<T>.Value = value;
    public static void SelfTest() {
        long viaSink = BytesPerOp(static () => Consume(1.5f));
        if(viaSink != 0)
            throw new InvalidOperationException("Alloc.Consume must not allocate for a value type, measured " + viaSink + " B/op");
        long viaBox = BytesPerOp(static () => Consume<object>(1.5f));
        if(viaBox <= 0)
            throw new InvalidOperationException("the harness failed to see a known boxing allocation, measured " + viaBox + " B/op");
    }
}
