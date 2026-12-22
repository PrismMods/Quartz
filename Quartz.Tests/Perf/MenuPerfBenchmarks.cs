using GTweens.Builders;
using GTweens.Easings;
using GTweens.Extensions;
using GTweens.Tweens;
using Quartz.UI.Search;
using Quartz.Utility;
using static Asserts;
static class MenuPerfBenchmarks {
    private static float sinkFloat;
    private static readonly EasingDelegate OutCubic = PresetEasingDelegateFactory.GetEaseDelegate(Easing.OutCubic);
    private static readonly EasingDelegate OutQuint = PresetEasingDelegateFactory.GetEaseDelegate(Easing.OutQuint);
    private static readonly EasingDelegate OutBack = PresetEasingDelegateFactory.GetEaseDelegate(Easing.OutBack);
    private static readonly EasingDelegate InOutQuad = PresetEasingDelegateFactory.GetEaseDelegate(Easing.InOutQuad);
    private static readonly EasingDelegate InOutBack = PresetEasingDelegateFactory.GetEaseDelegate(Easing.InOutBack);
    private static readonly EasingDelegate OutCirc = PresetEasingDelegateFactory.GetEaseDelegate(Easing.OutCirc);
    private static readonly SearchText[] BenchLabel = [new("Judgement Popup Font", StringUtils.Normalize)];
    private static readonly SearchText[] BenchContext = [new("Judgement", StringUtils.Normalize), new("Visuals", StringUtils.Normalize)];
    private static readonly SearchText BenchDetail = new("Changes the font used for judgement popups during gameplay.", StringUtils.Normalize);
    private static readonly string[][] ExactTokens = SearchMatcher.Tokens("judgement font", StringUtils.Normalize);
    private static readonly string[][] FuzzyTokens = SearchMatcher.Tokens("judgemnt fnot", StringUtils.Normalize);
    private static readonly string ExactPhrase = StringUtils.Normalize("judgement font");
    private static readonly string FuzzyPhrase = StringUtils.Normalize("judgemnt fnot");
    public static void Report() {
        Console.WriteLine("Menu & Tween Benchmarks:");
        Measure("Easing.GetEaseDelegate", static () => Alloc.Consume(PresetEasingDelegateFactory.GetEaseDelegate(Easing.OutExpo)), 65536);
        Measure("Easing.OutCubic", static () => Alloc.Consume(OutCubic(0f, 100f, 0.37f)), 65536);
        Measure("Easing.OutQuint", static () => Alloc.Consume(OutQuint(0f, 100f, 0.37f)), 65536);
        Measure("Easing.OutBack", static () => Alloc.Consume(OutBack(0f, 100f, 0.37f)), 65536);
        Measure("Easing.InOutQuad", static () => Alloc.Consume(InOutQuad(0f, 100f, 0.67f)), 65536);
        Measure("Easing.InOutBack", static () => Alloc.Consume(InOutBack(0f, 100f, 0.67f)), 65536);
        Measure("Easing.OutCirc", static () => Alloc.Consume(OutCirc(0f, 100f, 0.37f)), 65536);
        Measure("GTween.Tween(0..1) create+20t", static () => {
            GTween t = GTweenExtensions.Tween(0f, 1f, static v => sinkFloat = v, 0.2f).SetEasing(Easing.OutExpo);
            t.Start();
            for(int i = 0; i < 20; i++) t.Tick(0.01f);
            Alloc.Consume(sinkFloat);
        }, 4096);
        Measure("GTween.Tween(get,set,to) create+20t", static () => {
            float cur = 0f;
            GTween t = GTweenExtensions.Tween(() => cur, v => cur = v, 1f, 0.2f).SetEasing(Easing.OutSine);
            t.Start();
            for(int i = 0; i < 20; i++) t.Tick(0.01f);
            Alloc.Consume(cur);
        }, 4096);
        Measure("GTweenSequence(2 join+cb) create+20t", static () => {
            int done = 0;
            GTween s = GTweenSequenceBuilder.New()
                .Join(GTweenExtensions.Tween(0f, 1f, static v => sinkFloat = v, 0.2f).SetEasing(Easing.OutExpo))
                .Join(GTweenExtensions.Tween(0f, 1f, static v => sinkFloat = v, 0.15f).SetEasing(Easing.OutSine))
                .AppendCallback(() => done++)
                .Build();
            s.Start();
            for(int i = 0; i < 20; i++) s.Tick(0.01f);
            Alloc.Consume(done);
        }, 2048);
        GTween hotTween = GTweenExtensions.Tween(0f, 1f, static v => sinkFloat = v, 1000f).SetEasing(Easing.OutExpo);
        hotTween.Start();
        Measure("GTween.Tick (steady-state)", () => {
            hotTween.Tick(0.0001f);
            Alloc.Consume(sinkFloat);
        }, 65536);
        Measure("SearchMatcher.Score (exact)", static () =>
            Alloc.Consume(SearchMatcher.Score(ExactTokens, ExactPhrase, BenchLabel, BenchContext, BenchDetail, false)), 16384);
        Measure("SearchMatcher.Score (fuzzy)", static () =>
            Alloc.Consume(SearchMatcher.Score(FuzzyTokens, FuzzyPhrase, BenchLabel, BenchContext, BenchDetail, true)), 4096);
        Measure("SearchMatcher.WithinTypos", static () =>
            Alloc.Consume(SearchMatcher.WithinTypos("judgemnt", "judgementpopupfont")), 8192);
    }
    private static void Measure(string name, Action body, int iterations) {
        long bytes = Alloc.BytesPerOp(body, Math.Min(iterations, 4096));
        double ns = Alloc.NanosecondsPerOp(body, iterations);
        Console.WriteLine($"  {name,-38} {bytes,6} B/op  {ns,8:F1} ns/op");
    }
    public static void TestSteadyStateTweenTickIsAllocationFree() {
        float value = 0f;
        GTween tween = GTweenExtensions.Tween(0f, 1f, v => value = v, 10f).SetEasing(Easing.OutCubic);
        tween.Start();
        long bytes = Alloc.BytesPerOp(() => tween.Tick(0.0001f), 4096);
        Assert(bytes == 0, "steady-state GTween.Tick must allocate 0 B/op, measured " + bytes);
        Assert(value > 0f && value < 1f, "tween must advance value");
    }
    public static void TestSequenceExecutesJoinedAndAppendedCallbacksInOrder() {
        List<string> log = [];
        float a = 0f;
        float b = 0f;
        GTween seq = GTweenSequenceBuilder.New()
            .Join(GTweenExtensions.Tween(0f, 10f, v => a = v, 0.1f))
            .Join(GTweenExtensions.Tween(0f, 20f, v => b = v, 0.2f))
            .AppendCallback(() => log.Add("mid"))
            .Append(GTweenExtensions.Tween(10f, 30f, v => a = v, 0.1f))
            .AppendCallback(() => log.Add("end"))
            .Build();
        seq.Start();
        seq.Tick(0.1f);
        Assert(Math.Abs(a - 10f) < 0.001f, "first joined tween finishes at 0.1s");
        Assert(log.Count == 0, "callback waits for longer joined tween");
        seq.Tick(0.1f);
        Assert(Math.Abs(b - 20f) < 0.001f, "second joined tween finishes at 0.2s");
        seq.Tick(0.01f);
        Assert(log.Count == 1 && log[0] == "mid", "mid callback fires after join group");
        seq.Tick(0.1f);
        Assert(Math.Abs(a - 30f) < 0.001f, "appended tween finishes");
        seq.Tick(0.01f);
        Assert(log.Count == 2 && log[1] == "end", "end callback fires last");
        Assert(seq.IsCompleted, "sequence completes");
    }
    public static void TestFinishedTweenDoesNotRerunSetterOrSnapKilledChildren() {
        int finalSets = 0;
        GTween single = GTweenExtensions.Tween(0f, 1f, v => { if(v == 1f) finalSets++; }, 0.1f);
        single.Start();
        single.Tick(0.2f);
        Assert(single.IsCompleted, "single tween completes");
        Assert(finalSets == 1, "final value is set once, measured " + finalSets);
        float a = 0f;
        float b = 0f;
        GTween killed = GTweenExtensions.Tween(0f, 10f, v => a = v, 1f);
        GTween group = GTweenSequenceBuilder.New()
            .Join(killed)
            .Join(GTweenExtensions.Tween(0f, 20f, v => b = v, 1f))
            .Build();
        group.Start();
        group.Tick(0.1f);
        float frozen = a;
        killed.Kill();
        group.Complete();
        Assert(Math.Abs(b - 20f) < 0.001f, "live child snaps to its end");
        Assert(a == frozen, "killed child keeps its value, measured " + a);
    }
}
