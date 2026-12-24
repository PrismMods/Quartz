namespace Quartz.Features.Replay;

// Updated on Unity's main thread by ReplayApi. Input hooks only read Active.
internal static class ReplaySession {
    private static volatile bool active;
    internal static bool Active => active;
    internal static bool Rendering { get; private set; }
    internal static double Seconds { get; private set; }

    internal static void Begin(bool render) {
        Seconds = 0;
        Rendering = render;
        active = true;
    }

    internal static void SetClock(long ticks) => Seconds = ticks / (double)TimeSpan.TicksPerSecond;

    internal static void End() {
        active = false;
        Rendering = false;
        Seconds = 0;
    }
}
