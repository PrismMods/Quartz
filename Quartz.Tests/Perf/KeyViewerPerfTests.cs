using System.Diagnostics;
using Quartz.Features.KeyViewer;
using Quartz.Features.KeyViewer.Js;
using static Asserts;
static class KeyViewerPerfTests {
    private const string SampleCss = """
        .key[data-state="inactive"] {
            background-color: rgba(46, 46, 47, 0.9);
            border: 3px solid #717171;
            border-radius: 10px;
            color: #797979;
            font-size: 18px;
            transition: 120ms;
        }
        .key[data-state="active"] {
            background: linear-gradient(135deg, #ff5588, #5588ff);
            border: 3px solid white;
            color: #FFFFFF;
            transform: scale(0.95) translateY(2px);
            box-shadow: 0px 0px 12px rgba(255, 85, 136, 0.6);
            animation-duration: 2.5s;
        }
        .key.accent[data-state="active"] {
            background-color: hsl(210, 80%, 60%);
            color: cyan;
        }
        .key.blue.special[data-state="active"] {
            color: #00FFFF;
        }
        .counter[data-state="inactive"] {
            color: rgba(200, 200, 200, 0.85);
            font-size: 14px;
        }
        .counter[data-state="active"] {
            color: #FFFFFF;
            --counter-stroke-width: 1.5px;
            --counter-stroke-color: rgba(0, 0, 0, 0.7);
        }
        """;
    private static readonly string[] SampleClasses108 = BuildClasses108();
    private static readonly string[] SampleTemplateChunks = [
        "<div style=\"display:flex;gap:8px;padding:6px;background:rgba(17,17,20,0.9)\"><span style=\"color:",
        "\">",
        "</span><span style=\"font-weight:bold\">",
        "</span></div>",
    ];
    private static readonly object[] SampleTemplateArgs = ["#86EFAC", "KPS", "42"];
    private static string[] BuildClasses108() {
        string[] classes = new string[108];
        for(int i = 0; i < 108; i++) {
            classes[i] = i < 90 ? "" : i < 100 ? "accent" : "blue special";
        }
        return classes;
    }
    private static double NsPerOp(Action body, int iterations) {
        for(int i = 0; i < 256; i++) body();
        long start = Stopwatch.GetTimestamp();
        for(int i = 0; i < iterations; i++) body();
        long elapsed = Stopwatch.GetTimestamp() - start;
        return elapsed * 1_000_000_000.0 / Stopwatch.Frequency / iterations;
    }
    private static void PrintBench(string label, Action body, int allocIters = 4096, int timeIters = 50_000) {
        long bytes = Alloc.BytesPerOp(body, allocIters);
        double ns = NsPerOp(body, timeIters);
        Console.WriteLine($"  {label,-42} {bytes,8} B/op  {ns,10:F1} ns/op");
    }
    public static void ReportBenchmarks() {
        Console.WriteLine("KeyViewer benchmarks:");
        PrintBench("TryParseColor(#86EFAC)", static () => {
            KeyViewerStylesheet.TryParseColor("#86EFAC", out CssColor c);
            Alloc.Consume(c);
        });
        PrintBench("TryParseColor(rgba(46, 46, 47, 0.9))", static () => {
            KeyViewerStylesheet.TryParseColor("rgba(46, 46, 47, 0.9)", out CssColor c);
            Alloc.Consume(c);
        });
        PrintBench("TryParseColor(hsl(210, 80%, 60%))", static () => {
            KeyViewerStylesheet.TryParseColor("hsl(210, 80%, 60%)", out CssColor c);
            Alloc.Consume(c);
        });
        PrintBench("TryParseColor(white)", static () => {
            KeyViewerStylesheet.TryParseColor("white", out CssColor c);
            Alloc.Consume(c);
        });
        KeyViewerStylesheet sheet = KeyViewerStylesheet.Parse(SampleCss);
        PrintBench("ResolveKeyAndCounter x108 keys", () => {
            for(int i = 0; i < SampleClasses108.Length; i++) {
                sheet.ResolveKeyAndCounter(SampleClasses108[i], out CssKeyStyleSet k, out CssCounterStyleSet c);
                Alloc.Consume(k);
                Alloc.Consume(c);
            }
        }, allocIters: 256, timeIters: 2_000);
        PrintBench("KeyViewerStylesheet.Parse(SampleCss)", static () => {
            Alloc.Consume(KeyViewerStylesheet.Parse(SampleCss));
        }, allocIters: 256, timeIters: 2_000);
        KvJsTemplate.Get(SampleTemplateChunks);
        PrintBench("KvJsTemplate.Get (cache hit)", static () => {
            Alloc.Consume(KvJsTemplate.Get(SampleTemplateChunks));
        });
        KvJsTemplate tpl = KvJsTemplate.Get(SampleTemplateChunks);
        PrintBench("KvJsTemplate.Instantiate", () => {
            Alloc.Consume(tpl.Instantiate(SampleTemplateArgs));
        }, allocIters: 2048, timeIters: 20_000);
    }
    public static void TestCssColorParseIsAllocationFree() {
        Assert(KeyViewerStylesheet.TryParseColor("#86EFAC", out CssColor hex) && hex.Has, "hex color must parse");
        Assert(KeyViewerStylesheet.TryParseColor("rgba(46, 46, 47, 0.9)", out CssColor rgba) && rgba.Has, "rgba color must parse");
        Assert(KeyViewerStylesheet.TryParseColor("hsl(210, 80%, 60%)", out CssColor hsl) && hsl.Has, "hsl color must parse");
        Assert(KeyViewerStylesheet.TryParseColor("WHITE", out CssColor named) && named.Has, "named color must parse");
        long hexBytes = Alloc.BytesPerOp(static () => {
            KeyViewerStylesheet.TryParseColor("#86EFAC", out CssColor c);
            Alloc.Consume(c);
        });
        long rgbaBytes = Alloc.BytesPerOp(static () => {
            KeyViewerStylesheet.TryParseColor("rgba(46, 46, 47, 0.9)", out CssColor c);
            Alloc.Consume(c);
        });
        long hslBytes = Alloc.BytesPerOp(static () => {
            KeyViewerStylesheet.TryParseColor("hsl(210, 80%, 60%)", out CssColor c);
            Alloc.Consume(c);
        });
        long namedBytes = Alloc.BytesPerOp(static () => {
            KeyViewerStylesheet.TryParseColor("WHITE", out CssColor c);
            Alloc.Consume(c);
        });
        Assert(hexBytes == 0, "hex color parse must not allocate, measured " + hexBytes + " B/op");
        Assert(rgbaBytes == 0, "rgba color parse must not allocate, measured " + rgbaBytes + " B/op");
        Assert(hslBytes == 0, "hsl color parse must not allocate, measured " + hslBytes + " B/op");
        Assert(namedBytes == 0, "named color parse must not allocate, measured " + namedBytes + " B/op");
    }
    public static void TestStylesheetResolveWarmIsAllocationFree() {
        KeyViewerStylesheet sheet = KeyViewerStylesheet.Parse(SampleCss);
        for(int i = 0; i < SampleClasses108.Length; i++) {
            sheet.ResolveKeyAndCounter(SampleClasses108[i], out _, out _);
        }
        long bytes = Alloc.BytesPerOp(() => {
            for(int i = 0; i < SampleClasses108.Length; i++) {
                sheet.ResolveKeyAndCounter(SampleClasses108[i], out CssKeyStyleSet k, out CssCounterStyleSet c);
                Alloc.Consume(k);
                Alloc.Consume(c);
            }
        }, iterations: 256);
        Assert(bytes == 0, "warm stylesheet resolve across 108 keys must not allocate, measured " + bytes + " B/op");
    }
    public static void TestJsTemplateCacheHitIsAllocationFree() {
        KvJsTemplate first = KvJsTemplate.Get(SampleTemplateChunks);
        KvJsTemplate second = KvJsTemplate.Get(SampleTemplateChunks);
        Assert(ReferenceEquals(first, second), "cached JS template lookup must return the same instance");
        KvJsTemplate copy = KvJsTemplate.Get((string[])SampleTemplateChunks.Clone());
        Assert(ReferenceEquals(first, copy), "equal chunks in a different array must hit the same cached template");
        KvJsTemplate bold = KvJsTemplate.Get(["<b>", "aXbZc"]);
        KvJsTemplate italic = KvJsTemplate.Get(["<b>", "aYbWc"]);
        Assert(!ReferenceEquals(bold, italic), "chunks differing only in the middle must not share a template");
        long bytes = Alloc.BytesPerOp(static () => Alloc.Consume(KvJsTemplate.Get(SampleTemplateChunks)));
        Assert(bytes == 0, "warm JS template cache hit must not allocate, measured " + bytes + " B/op");
    }
}
