#nullable enable
using Quartz.Features.Replay;
using Quartz.Features.Overlay;
using static Asserts;

static class ReplayConnectionTests {
    public static void Connect() {
        object provider = new();
        var connection = ReplayConnection.Register(typeof(Api), provider);
        Assert(connection != null && Api.Provider == provider, "v2 provider was not registered");
        Assert(!connection.IsReplaying(), "an idle provider should be idle");
        Api.Rendering = true;
        Assert(connection.IsReplaying() && connection.IsRendering(), "bound getters must remain live");
        Api.Rendering = false;
        var change = new AttemptRecordChanged { Attempts = new AttemptRecord { Total = 9 } };
        Assert(connection.IsRecording(), "recording flag");
        connection.AddEvent(change);
        Assert(Api.Store.Last == change, "event store must belong to the provider");
        connection.Unregister();
        Assert(Api.Provider == null, "provider was left registered");
    }

    public static void OptionalApi() {
        object provider = new();
        Assert(ReplayConnection.Register(null, provider) == null, "missing");
        Assert(ReplayConnection.Register(typeof(Legacy), provider) == null, "incompatible");
        Assert(!Legacy.Called, "should not call an old API");
        Assert(ReplayConnection.Register(typeof(Incomplete), provider) == null, "no unregister");
        Assert(!Incomplete.Called, "must bind teardown before registering");
        Api.Accept = false;
        try {
            Assert(ReplayConnection.Register(typeof(Api), provider) == null, "refused registration");
            Assert(Api.Provider == null, "rejected provider leaked");
        } finally { Api.Accept = true; }
    }

    public static void Canvases() {
        foreach(string name in new[] { "QuartzKeyViewerCanvas", "QuartzProgressBarCanvas", "QuartzPanelsCanvas",
            "QuartzSongTitleCanvas", "QuartzComboCanvas", "QuartzPracticeCanvas", "QuartzJudgementCanvas", "QuartzAddonCanvas test" })
            Assert(OverlayCanvases.IncludeInRender(name), "missing from video: " + name);
        foreach(string name in new[] { "QuartzUpdateToastCanvas", "FirstRunHelperCanvas", "QuartzReorganizeCanvas",
            "QuartzDecoLoadCanvas", "QuartzCanvas", "QuartzAddonCanvasDialog" })
            Assert(!OverlayCanvases.IncludeInRender(name), "control canvas in video: " + name);
    }

    public static void Clock() {
        ReplaySession.Begin(true);
        try {
            Assert(ReplaySession.Active && ReplaySession.Rendering, "render session");
            ReplaySession.RenderFps = 144;
            ReplaySession.SetClock(12_500_000);
            Assert(ReplaySession.Seconds == 1.25, "expected 100 ns ticks");
            ReplaySession.Begin(false);
            Assert(ReplaySession.RenderFps == 0, "old video frame rate leaked");
            Assert(ReplaySession.Active && !ReplaySession.Rendering && ReplaySession.Seconds == 0, "new replay");
        } finally { ReplaySession.End(); }
        Assert(!ReplaySession.Active && !ReplaySession.Rendering, "session did not end");
    }

    public static void StartAfterSeek() {
        var failed = new AttemptRecord { Frozen = true, Best = 0.3f };
        failed.Observe(0f, 0.9f);
        Assert(failed.Best == 0.3f, "a seek beyond the first miss inflated the saved best");
        var recorded = new ReplayRunStart { Progress = 0.25f, MapTimeRatio = 0.2f, Checkpoints = 2 };
        var later = new ReplayRunStart { Progress = 0.75f, MapTimeRatio = 0.9f, Checkpoints = 3 };
        ReplaySession.Begin(false);
        try {
            ReplaySession.RememberStart(recorded);
            ReplaySession.RememberStart(later);
            Assert(ReplaySession.Start == recorded, "restart replaced the original start");
            ReplaySession.Begin(true);
            ReplaySession.RememberStart(null);
            ReplaySession.RememberStart(new ReplayRunStart { Progress = float.NaN });
            Assert(ReplaySession.Start == null, "invalid data must allow the first Play to set the start");
            ReplaySession.RememberStart(later);
            ReplaySession.RememberStart(null);
            Assert(ReplaySession.Start == later, "a legacy seek lost its first Play");
        } finally { ReplaySession.End(); }
        ReplaySession.RememberStart(recorded);
        Assert(ReplaySession.Start == null, "live run inherited a checkpoint");
    }

    public static void Pause() {
        Assert(ReplayInputPause.Bind(null) == null, "optional API");
        Assert(ReplayInputPause.Bind(typeof(Legacy)) == null, "missing release");
        var pause = ReplayInputPause.Bind(typeof(NativePause));
        Assert(pause != null, "input pause did not bind");
        NativePause.Calls.Clear();
        pause.Set(false);
        pause.Set(true);
        pause.Set(true);
        pause.Set(false);
        pause.Set(false);
        Assert(NativePause.Calls.SequenceEqual(["+Quartz.Menu", "-Quartz.Menu"]), "unbalanced pause");
    }

    private static class NativePause {
        public const int ApiVersion = 1;
        internal static readonly List<string> Calls = new();
        public static void Request(string owner) => Calls.Add("+" + owner);
        public static void Release(string owner) => Calls.Add("-" + owner);
    }

    public static void Calibration() {
        ReplaySession.Begin(true);
        try {
            Assert(ReplaySession.CalibrationSeconds(0.024f) == 0.024f, "missing offset");
            ReplaySession.InputOffsetMs = -12.4f;
            Assert(ReplaySession.CalibrationSeconds(-0.012f) == -12.4f / 1000f, "fraction was lost");
            Assert(ReplaySession.CalibrationSeconds(0.020f) == 0.020f, "overrode a different preset");
        } finally { ReplaySession.End(); }
        Assert(ReplaySession.InputOffsetMs == null, "the next run inherited an offset");
    }

    public static void BestProgress() {
        var record = new AttemptRecord { Session = 3, Total = 7, BestStart = 0.25f, Best = 0.75f };
        record.Observe(0.75f, 1f);
        record.Observe(0f, float.NaN);
        record.Observe(0f, float.PositiveInfinity);
        Assert(record.BestStart == 0.25f && record.Best == 0.75f, "a shorter span must not win");
        record.Observe(0f, 0.625f);
        Assert(record.BestStart == 0f && record.Best == 0.625f, "the recorded span can improve");
        Assert(record.Total == 7 && record.Session == 3, "observing progress cannot count attempts");
    }

    private sealed class Store {
        internal object? Last;
        public bool AddEvent(object value) {
            Last = value;
            return true;
        }
    }

    private static class Api {
        public const int ApiVersion = 2;
        internal static object? Provider;
        internal static bool Rendering;
        internal static bool Accept = true;
        internal static readonly Store Store = new();
        public static bool IsRecording => !Rendering;
        public static Store GetEventStore(string id) => id == "Quartz" ? Store : throw new ArgumentException(id);
        public static bool IsReplaying => Rendering;
        public static bool IsRendering => Rendering;
        public static bool Register(string id, object provider) {
            if(id != "Quartz" || !Accept) return false;
            Provider = provider;
            return true;
        }
        public static void Unregister(string id) {
            if(id == "Quartz") Provider = null;
        }
    }

    private static class Legacy {
        public const int ApiVersion = 1;
        public static bool IsReplaying => false;
        public static bool IsRendering => false;
        internal static bool Called;
        public static bool Register(string id, object provider) => Called = true;
        public static void Unregister(string id) { }
    }

    private static class Incomplete {
        public const int ApiVersion = 2;
        public static bool IsReplaying => false;
        public static bool IsRendering => false;
        internal static bool Called;
        public static bool Register(string id, object provider) => Called = true;
    }
}
