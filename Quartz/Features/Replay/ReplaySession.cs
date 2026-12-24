namespace Quartz.Features.Replay;

// Updated on Unity's main thread by ReplayApi. Input hooks only read Active.
internal static class ReplaySession {
    private static volatile bool active;
    internal static bool Active => active;
    // Includes opening the level and returning to the editor. Only read at scene transitions.
    internal static Func<bool> PlaybackCheck { private get; set; }
    internal static bool PlaybackBusy => Active || PlaybackCheck?.Invoke() == true;
    internal static bool Rendering { get; private set; }
    internal static int RenderFps { get; set; }
    internal static double Seconds { get; private set; }
    internal static float? InputOffsetMs { get; set; }
    internal static ReplayRunStart Start { get; private set; }

    // A seek may call Play again from another checkpoint. The first Play also
    // supplies a fallback for recordings made before Quartz saved run data.
    internal static void RememberStart(ReplayRunStart start) {
        if(Active && Start == null && start is { Valid: true }) Start = start;
    }

    // Only restore the fraction. TUFReplay owns the preset, including any override
    // the renderer applies. Missing or inconsistent data leaves that value alone.
    internal static float CalibrationSeconds(float seconds) =>
        InputOffsetMs is float ms && Math.Abs(ms - seconds * 1000f) <= 0.501f ? ms / 1000f : seconds;

    internal static void Begin(bool render) {
        Start = null;
        RenderFps = 0;
        Seconds = 0;
        InputOffsetMs = null;
        Rendering = render;
        active = true;
    }

    internal static void SetClock(long ticks) => Seconds = ticks / (double)TimeSpan.TicksPerSecond;

    internal static void End() {
        active = false;
        Start = null;
        InputOffsetMs = null;
        Rendering = false;
        RenderFps = 0;
        Seconds = 0;
    }
}
