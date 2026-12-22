using Newtonsoft.Json.Linq;
using Quartz.UI.Tour;
using static Asserts;
static class TourTests {
    public static void TestStepsRunInOrderAndSkipUnavailable() {
        bool[] on = [true, false, true, true];
        TourSequence tour = new(on.Length, i => on[i]);
        Assert(!tour.Started && tour.Position == 0, "nothing shown before Start");
        Assert(tour.Start() && tour.Index == 0, "starts on the first step");
        Assert(tour.Total == 3 && tour.Position == 1, "counter skips the unavailable step");
        Assert(tour.Next() && tour.Index == 2 && tour.Position == 2, "Next jumps over the unavailable step");
        Assert(tour.Next() && tour.Index == 3 && tour.IsLast, "reaches the last step");
        Assert(!tour.Next() && tour.Index == 3, "Next past the end reports the finish and stays");
    }
    public static void TestBackStopsAtTheFirstStep() {
        TourSequence tour = new(3, static _ => true);
        tour.Start();
        Assert(tour.IsFirst, "first step knows it is first");
        Assert(!tour.Back() && tour.Index == 0, "Back on the first step goes nowhere");
        tour.Next();
        tour.Next();
        Assert(tour.Back() && tour.Index == 1, "Back steps one back");
        Assert(tour.Back() && tour.Index == 0 && !tour.Back(), "and stops at the start");
    }
    public static void TestMissingTargetSkipsInTheDirectionOfTravel() {
        TourSequence tour = new(4, static _ => true);
        tour.Start();
        Assert(tour.MarkMissing() && tour.Index == 1, "a missing first step moves forward");
        Assert(tour.Total == 3 && tour.Position == 1, "the missing step leaves the counter");
        tour.Next();
        tour.Next();
        Assert(tour.Index == 3, "at the end");
        tour.Back();
        Assert(tour.Index == 2, "went back once");
        Assert(tour.MarkMissing() && tour.Index == 1, "a missing step on the way back keeps going back");
        Assert(!tour.Back(), "step 0 stays missing for Back too");
        TourSequence edge = new(2, static _ => true);
        edge.Start();
        edge.Next();
        edge.Back();
        Assert(edge.MarkMissing() && edge.Index == 1, "missing while going back with nothing before turns forward");
        Assert(!edge.MarkMissing(), "nothing left means the tour is over");
    }
    public static void TestEmptyAndThrowingToursDoNotStart() {
        Assert(!new TourSequence(0, null).Start(), "an empty tour does not start");
        Assert(!new TourSequence(3, static _ => false).Start(), "a tour with no available step does not start");
        TourSequence throwing = new(2, static i => i == 0 ? throw new InvalidOperationException("gone") : true);
        Assert(throwing.Start() && throwing.Index == 1, "a step whose check throws is skipped");
    }
    public static void TestProgressRoundTripsAndOldFilesLoad() {
        JObject saved = [];
        TourProgress.Write(saved, true);
        Assert(TourProgress.Read(JObject.Parse(saved.ToString())), "finished tour survives a save and load");
        TourProgress.Write(saved, false);
        Assert(!TourProgress.Read(JObject.Parse(saved.ToString())), "unfinished tour survives a save and load");
        Assert(!TourProgress.Read(JObject.Parse("""{"IsFirstRun":false}""")), "a settings file from before the tour loads as not done");
        Assert(!TourProgress.Read(JObject.Parse("""{"TourDone":"maybe"}""")), "a garbled value loads as not done");
        Assert(TourProgress.ShouldAutoStart(true, false), "a first run starts the tour");
        Assert(!TourProgress.ShouldAutoStart(true, true), "a finished or skipped tour never starts again");
        Assert(!TourProgress.ShouldAutoStart(false, false), "an existing install is not ambushed by the tour");
    }
    public static void TestCardStaysOnScreen() {
        TourBox screen = new(0f, 0f, 1280f, 720f);
        TourBox left = new(-560f, 0f, 120f, 600f);
        TourBox card = TourPlacement.Place(screen, left, 400f, 200f);
        Assert(card.Left >= left.Right, "a card next to a left sidebar goes to its right");
        TourBox right = new(560f, 0f, 120f, 100f);
        card = TourPlacement.Place(screen, right, 400f, 200f);
        Assert(card.Right <= right.Left, "a card next to a right-edge target goes to its left");
        TourBox huge = new(0f, 0f, 1280f, 720f);
        card = TourPlacement.Place(screen, huge, 400f, 200f);
        Assert(Inside(screen, card), "a target filling the screen still keeps the card on screen");
        card = TourPlacement.Place(screen, null, 400f, 200f);
        Assert(card.X == 0f && card.Y == 0f, "no target centers the card");
        TourBox tiny = new(0f, 0f, 300f, 200f);
        float width = TourPlacement.CardWidth(tiny.W, 400f);
        card = TourPlacement.Place(tiny, new TourBox(0f, 90f, 40f, 20f), width, 500f);
        Assert(width <= tiny.W - 2f * TourPlacement.Margin, "card narrows to fit a small screen");
        Assert(card.Y == 0f, "a card taller than the screen centers instead of running off");
    }
    private sealed class Entry(string id, int order, bool auto, string tag = null) : ITourEntry {
        public string Id { get; } = id;
        public int Order { get; } = order;
        public bool AutoOnVisit { get; } = auto;
        public string Tag { get; } = tag;
    }
    public static void TestPageToursRegisterByPageId() {
        TourRegistry<Entry> tours = new();
        tours.Register(new Entry("basics", 0, false));
        tours.Register(new Entry("overlay.panels", 50, true));
        tours.Register(new Entry("overlay.keyviewer", 40, false, "editor chapter"));
        Assert(tours.AutoFor("overlay.panels") != null, "a page tour starts on its page");
        Assert(tours.AutoFor("overlay.keyviewer") == null, "a manual-only tour never auto-starts");
        Assert(tours.AutoFor("settings.main") == null && tours.Get(null) == null, "an unregistered page has no tour");
        tours.Register(new Entry("overlay.keyviewer", 40, true, "page tour"));
        Assert(tours.Get("overlay.keyviewer").Tag == "page tour", "a later registration for the same page replaces the fallback");
        Assert(tours.AutoFor("overlay.keyviewer") != null, "and it auto-starts once registered as a page tour");
        IReadOnlyList<Entry> ordered = tours.Ordered();
        Assert(ordered.Count == 3, "replacing does not add a duplicate");
        Assert(ordered[0].Id == "basics" && ordered[1].Id == "overlay.keyviewer" && ordered[2].Id == "overlay.panels", "listed by order");
        bool threw = false;
        try {
            tours.Register(new Entry("", 0, false));
        } catch(ArgumentException) {
            threw = true;
        }
        Assert(threw, "a tour without an id is rejected");
    }
    public static void TestPageTourShowsOncePerPage() {
        HashSet<string> seen = ["overlay.panels"];
        JObject saved = new() { [TourProgress.SeenKey] = TourProgress.WriteSeen(seen) };
        HashSet<string> loaded = TourProgress.ReadSeen(JObject.Parse(saved.ToString()));
        Assert(loaded.Contains("overlay.panels") && loaded.Count == 1, "seen pages survive a save and load");
        Assert(TourProgress.ShouldAutoStartPage(true, false, true, false, false), "an unseen page shows its tour");
        Assert(!TourProgress.ShouldAutoStartPage(true, loaded.Contains("overlay.panels"), true, false, false), "a finished or skipped page tour never shows again");
        Assert(!TourProgress.ShouldAutoStartPage(true, false, false, false, false), "page tips turned off stop every page tour");
        Assert(!TourProgress.ShouldAutoStartPage(false, false, true, false, false), "a page without a tour shows nothing");
        Assert(TourProgress.ReadSeen(JObject.Parse("""{"TourSeen":"overlay.panels"}""")).Count == 0, "a garbled list loads as nothing seen");
        Assert(TourProgress.ReadSeen(JObject.Parse("""{"TourSeen":[1,null,"","tuf.levels"]}""")).SetEquals(["tuf.levels"]), "junk entries are dropped");
    }
    public static void TestBasicsAndPageToursNeverOverlap() {
        Assert(!TourProgress.ShouldAutoStartPage(true, false, true, true, false), "no page tour while another tour runs");
        Assert(!TourProgress.ShouldAutoStartPage(true, false, true, false, true), "no page tour while the basics tour waits to start");
    }
    public static void TestOldTourDoneFilesMigrate() {
        JObject old = JObject.Parse("""{"IsFirstRun":false,"TourDone":true}""");
        Assert(TourProgress.Read(old), "a finished old tour counts as basics done");
        Assert(!TourProgress.ShouldAutoStart(true, TourProgress.Read(old)), "so basics are not shown again");
        Assert(TourProgress.ReadSeen(old).Count == 0 && TourProgress.ReadTips(old), "page tips start on with nothing seen");
        Assert(TourProgress.ShouldAutoStartPage(true, false, TourProgress.ReadTips(old), false, false), "so page tours still show on first visit");
        Assert(TourProgress.ReadTips(JObject.Parse("""{"PageTips":false}""")) == false, "turning page tips off is saved");
    }
    private static bool Inside(TourBox bounds, TourBox card) =>
        card.Left >= bounds.Left && card.Right <= bounds.Right && card.Bottom >= bounds.Bottom && card.Top <= bounds.Top;
}
