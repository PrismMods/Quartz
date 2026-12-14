using System.Diagnostics;
using System.Globalization;
using System.Text;
using Quartz.Features.Judgement;
using Quartz.Features.Panels;
using static Asserts;
static class HudOverlayPerfTests {
    private static readonly string[] LegacyPctFormats = ["0", "0.0", "0.00", "0.000", "0.0000", "0.00000", "0.000000"];
    private static readonly string[] LegacyTrimmedFormats = ["0", "0.#", "0.##", "0.###", "0.####", "0.#####", "0.######"];
    private static void AssertEq(string expected, string actual, string message) =>
        Assert(string.Equals(expected, actual, StringComparison.Ordinal), $"{message}: expected '{expected}', got '{actual}'");
    private static double NsPerOp(Action body, int iterations = 20000) {
        for(int i = 0; i < 256; i++) body();
        Stopwatch sw = Stopwatch.StartNew();
        for(int i = 0; i < iterations; i++) body();
        sw.Stop();
        return sw.Elapsed.TotalNanoseconds / iterations;
    }
    private static string LegacyPct(float ratio, int decimals, bool trimZeros) {
        float clean = float.IsNaN(ratio) || float.IsInfinity(ratio) ? 0f : ratio;
        int d = Math.Clamp(decimals, 0, 6);
        string[] fmts = trimZeros ? LegacyTrimmedFormats : LegacyPctFormats;
        return (clean * 100f).ToString(fmts[d], CultureInfo.InvariantCulture) + "%";
    }
    private static string LegacyPctRange(float start, float end, int decimals, bool trimZeros) =>
        LegacyPct(start, decimals, trimZeros) + " - " + LegacyPct(end, decimals, trimZeros);
    private static string LegacyInterpolate(string template, Func<string, string> resolve) {
        if(string.IsNullOrEmpty(template) || template.IndexOf('{') < 0) return template;
        StringBuilder sb = new(template.Length + 16);
        int i = 0, n = template.Length;
        while(i < n) {
            char c = template[i];
            if(c == '{') {
                if(i + 1 < n && template[i + 1] == '{') { sb.Append('{'); i += 2; continue; }
                int close = template.IndexOf('}', i + 1);
                if(close < 0) { sb.Append(template, i, n - i); break; }
                string name = template.Substring(i + 1, close - i - 1).Trim();
                string v = name.Length > 0 ? resolve(name) : null;
                if(v != null) sb.Append(v);
                else sb.Append(template, i, close - i + 1);
                i = close + 1;
                continue;
            }
            if(c == '}' && i + 1 < n && template[i + 1] == '}') { sb.Append('}'); i += 2; continue; }
            sb.Append(c);
            i++;
        }
        return sb.ToString();
    }
    public static void ReportBenchmarks() {
        Console.WriteLine("HUD Overlay Benchmarks:");
        PanelTextMemo pctMemo = new();
        bool flip = false;
        long beforePctSub = Alloc.BytesPerOp(() => {
            flip = !flip;
            Alloc.Consume(LegacyPct(flip ? 0.9912341f : 0.9912349f, 2, false));
        });
        double beforePctSubNs = NsPerOp(() => {
            flip = !flip;
            Alloc.Consume(LegacyPct(flip ? 0.9912341f : 0.9912349f, 2, false));
        });
        long afterPctSub = Alloc.BytesPerOp(() => {
            flip = !flip;
            Alloc.Consume(pctMemo.Pct(flip ? 0.9912341f : 0.9912349f, 2, false));
        });
        double afterPctSubNs = NsPerOp(() => {
            flip = !flip;
            Alloc.Consume(pctMemo.Pct(flip ? 0.9912341f : 0.9912349f, 2, false));
        });
        Console.WriteLine($"  PanelTextMemo.Pct (sub-precision):  before {beforePctSub} B/op, {beforePctSubNs:F1} ns/op -> after {afterPctSub} B/op, {afterPctSubNs:F1} ns/op");
        long beforePctChg = Alloc.BytesPerOp(() => {
            flip = !flip;
            Alloc.Consume(LegacyPct(flip ? 0.5123f : 0.5234f, 2, false));
        });
        double beforePctChgNs = NsPerOp(() => {
            flip = !flip;
            Alloc.Consume(LegacyPct(flip ? 0.5123f : 0.5234f, 2, false));
        });
        long afterPctChg = Alloc.BytesPerOp(() => {
            flip = !flip;
            Alloc.Consume(pctMemo.Pct(flip ? 0.5123f : 0.5234f, 2, false));
        });
        double afterPctChgNs = NsPerOp(() => {
            flip = !flip;
            Alloc.Consume(pctMemo.Pct(flip ? 0.5123f : 0.5234f, 2, false));
        });
        Console.WriteLine($"  PanelTextMemo.Pct (value change):   before {beforePctChg} B/op, {beforePctChgNs:F1} ns/op -> after {afterPctChg} B/op, {afterPctChgNs:F1} ns/op");
        PanelTextMemo rangeMemo = new();
        long beforeRangeChg = Alloc.BytesPerOp(() => {
            flip = !flip;
            Alloc.Consume(LegacyPctRange(0.25f, flip ? 0.5123f : 0.5234f, 2, false));
        });
        double beforeRangeChgNs = NsPerOp(() => {
            flip = !flip;
            Alloc.Consume(LegacyPctRange(0.25f, flip ? 0.5123f : 0.5234f, 2, false));
        });
        long afterRangeChg = Alloc.BytesPerOp(() => {
            flip = !flip;
            Alloc.Consume(rangeMemo.PctRange(0.25f, flip ? 0.5123f : 0.5234f, 2, false));
        });
        double afterRangeChgNs = NsPerOp(() => {
            flip = !flip;
            Alloc.Consume(rangeMemo.PctRange(0.25f, flip ? 0.5123f : 0.5234f, 2, false));
        });
        Console.WriteLine($"  PanelTextMemo.PctRange (change):    before {beforeRangeChg} B/op, {beforeRangeChgNs:F1} ns/op -> after {afterRangeChg} B/op, {afterRangeChgNs:F1} ns/op");
        string template = "Acc {xaccuracy} | {cbpm} BPM | {{raw}} {unknown}";
        Func<string, string> resolve = static name => name switch {
            "xaccuracy" => "99.42%",
            "cbpm" => "240",
            _ => null,
        };
        PanelTemplate compiled = new();
        StringBuilder dst = new(64);
        long beforeTpl = Alloc.BytesPerOp(() => Alloc.Consume(LegacyInterpolate(template, resolve)));
        double beforeTplNs = NsPerOp(() => Alloc.Consume(LegacyInterpolate(template, resolve)));
        long afterTpl = Alloc.BytesPerOp(() => {
            dst.Clear();
            compiled.Append(dst, template, resolve);
            Alloc.Consume(dst.Length);
        });
        double afterTplNs = NsPerOp(() => {
            dst.Clear();
            compiled.Append(dst, template, resolve);
            Alloc.Consume(dst.Length);
        });
        Console.WriteLine($"  PanelTemplate.Append (warm):        before {beforeTpl} B/op, {beforeTplNs:F1} ns/op -> after {afterTpl} B/op, {afterTplNs:F1} ns/op");
        string[] slotHex = ["C759FF", "FF3838", "FF704F", "A1FF4F", "61FF4F", "A1FF4F", "FF704F", "FF3838", "C759FF"];
        string[] slotPrefix = Array.ConvertAll(slotHex, h => "<color=#" + h + ">");
        int[] counts = [0, 1, 2, 14, 1234, 11, 3, 0, 0];
        StringBuilder rowSb = new(512);
        StringBuilder borderSb = new(320);
        char[] rowBuf = new char[512];
        char[] borderBuf = new char[320];
        long beforeJudge = Alloc.BytesPerOp(() => {
            LegacyCompactRow(rowSb, borderSb, slotHex, "61FF4F", "4DCCFF", "7.4", counts, true, 42, 37, 4);
            Alloc.Consume(rowSb.ToString());
            Alloc.Consume(borderSb.ToString());
        });
        double beforeJudgeNs = NsPerOp(() => {
            LegacyCompactRow(rowSb, borderSb, slotHex, "61FF4F", "4DCCFF", "7.4", counts, true, 42, 37, 4);
            Alloc.Consume(rowSb.ToString());
            Alloc.Consume(borderSb.ToString());
        });
        long afterJudge = Alloc.BytesPerOp(() => {
            JudgementRowFormatter.BuildCompactRow(
                ref rowBuf, out int rLen, ref borderBuf, out int bLen, true,
                slotPrefix, "<color=#61FF4F>", "<color=#4DCCFF>", "<space=7.4px>", counts, true, 42, 37, 4
            );
            Alloc.Consume(rLen + bLen);
        });
        double afterJudgeNs = NsPerOp(() => {
            JudgementRowFormatter.BuildCompactRow(
                ref rowBuf, out int rLen, ref borderBuf, out int bLen, true,
                slotPrefix, "<color=#61FF4F>", "<color=#4DCCFF>", "<space=7.4px>", counts, true, 42, 37, 4
            );
            Alloc.Consume(rLen + bLen);
        });
        Console.WriteLine($"  JudgementRowFormatter (row+border): before {beforeJudge} B/op, {beforeJudgeNs:F1} ns/op -> after {afterJudge} B/op, {afterJudgeNs:F1} ns/op");
    }
    private static void LegacyCompactRow(
        StringBuilder sb, StringBuilder bb, string[] slotHex, string plusMinusHex, string xHex,
        string gap, int[] counts, bool xpMode, int xpPlus, int xpMinus, int perfectSlot
    ) {
        sb.Clear();
        bb?.Clear();
        for(int i = 0; i < counts.Length; i++) {
            if(i > 0) {
                sb.Append("<space=").Append(gap).Append("px>");
                bb?.Append("<space=").Append(gap).Append("px>");
            }
            if(i == perfectSlot && xpMode) {
                sb.Append("<color=#").Append(plusMinusHex).Append('>').Append(xpPlus).Append("</color>");
                bb?.Append("<alpha=#00>").Append(xpPlus);
                sb.Append("<space=").Append(gap).Append("px>");
                bb?.Append("<space=").Append(gap).Append("px>");
                sb.Append("<color=#").Append(xHex).Append('>').Append(counts[i]).Append("</color>");
                bb?.Append("<alpha=#FF>").Append(counts[i]);
                sb.Append("<space=").Append(gap).Append("px>");
                bb?.Append("<space=").Append(gap).Append("px>");
                sb.Append("<color=#").Append(plusMinusHex).Append('>').Append(xpMinus).Append("</color>");
                bb?.Append("<alpha=#00>").Append(xpMinus);
            } else {
                sb.Append("<color=#").Append(slotHex[i]).Append('>').Append(counts[i]).Append("</color>");
                bb?.Append("<alpha=#00>").Append(counts[i]);
            }
        }
    }
    public static void TestJudgementRowFormatterMatchesLegacyAndAllocatesZero() {
        string[] slotHex = ["C759FF", "FF3838", "FF704F", "A1FF4F", "61FF4F", "A1FF4F", "FF704F", "FF3838", "C759FF"];
        string[] slotPrefix = Array.ConvertAll(slotHex, h => "<color=#" + h + ">");
        int[] counts = [0, 1, 2, 14, 1234, 11, 3, 0, 99999];
        StringBuilder sb1 = new(512), bb1 = new(320);
        char[] rowBuf = new char[512], borderBuf = new char[320];
        foreach(bool xp in new[] { false, true }) {
            LegacyCompactRow(sb1, bb1, slotHex, "61FF4F", "4DCCFF", "7.4", counts, xp, 42, 37, 4);
            JudgementRowFormatter.BuildCompactRow(
                ref rowBuf, out int rLen, ref borderBuf, out int bLen, true,
                slotPrefix, "<color=#61FF4F>", "<color=#4DCCFF>", "<space=7.4px>", counts, xp, 42, 37, 4
            );
            AssertEq(sb1.ToString(), new string(rowBuf, 0, rLen), "compact row mismatch xp=" + xp);
            AssertEq(bb1.ToString(), new string(borderBuf, 0, bLen), "border row mismatch xp=" + xp);
        }
        long bytes = Alloc.BytesPerOp(() => {
            JudgementRowFormatter.BuildCompactRow(
                ref rowBuf, out int rLen, ref borderBuf, out int bLen, true,
                slotPrefix, "<color=#61FF4F>", "<color=#4DCCFF>", "<space=7.4px>", counts, true, 42, 37, 4
            );
            Alloc.Consume(rLen + bLen);
        });
        Assert(bytes == 0, "JudgementRowFormatter must allocate 0 B/op when warmed, measured " + bytes);
    }
    public static void TestPanelTextMemoMatchesLegacyAndSkipsSubPrecisionAllocs() {
        PanelTextMemo memo = new();
        float[] ratios = [0f, 0.123456f, 0.5f, 0.9912341f, 0.9912349f, 1f, float.NaN, float.PositiveInfinity];
        foreach(bool trim in new[] { false, true }) {
            for(int d = 0; d <= 6; d++) {
                foreach(float r in ratios) {
                    AssertEq(LegacyPct(r, d, trim), memo.Pct(r, d, trim), $"Pct mismatch r={r} d={d} trim={trim}");
                    AssertEq(LegacyPctRange(0.125f, r, d, trim), memo.PctRange(0.125f, r, d, trim), $"PctRange mismatch r={r} d={d} trim={trim}");
                }
            }
        }
        AssertEq("123.45", memo.Num(123.45f, false), "Num without percent");
        AssertEq("100%", memo.Num(100f, true), "Num with percent");
        AssertEq("42", memo.Int(42), "Int");
        PanelTextMemo sub = new();
        bool flip = false;
        long bytes = Alloc.BytesPerOp(() => {
            flip = !flip;
            Alloc.Consume(sub.Pct(flip ? 0.9912341f : 0.9912349f, 2, false));
        });
        Assert(bytes == 0, "PanelTextMemo.Pct must allocate 0 B/op on sub-precision float drift, measured " + bytes);
        PanelTextMemo numSub = new();
        long numBytes = Alloc.BytesPerOp(() => {
            flip = !flip;
            Alloc.Consume(numSub.Num(flip ? 240.001f : 240.002f, false));
        });
        Assert(numBytes == 0, "PanelTextMemo.Num must allocate 0 B/op on sub-precision float drift, measured " + numBytes);
    }
    public static void TestPanelTemplateMatchesLegacyAndAllocatesZero() {
        Func<string, string> resolve = static name => name switch {
            "xaccuracy" => "99.42%",
            "cbpm" => "240",
            "empty" => "",
            _ => null,
        };
        string[] samples = [
            "plain text",
            "Acc {xaccuracy} | { cbpm } BPM",
            "{{escaped}} }} {unknown} {} {empty} {unclosed",
            "{xaccuracy}",
            "",
        ];
        PanelTemplate tpl = new();
        StringBuilder dst = new(64);
        foreach(string s in samples) {
            dst.Clear();
            tpl.Append(dst, s, resolve);
            AssertEq(LegacyInterpolate(s, resolve), dst.ToString(), "template mismatch for " + s);
        }
        string hot = "Acc {xaccuracy} | {cbpm} BPM | {{raw}} {unknown}";
        long bytes = Alloc.BytesPerOp(() => {
            dst.Clear();
            tpl.Append(dst, hot, resolve);
            Alloc.Consume(dst.Length);
        });
        Assert(bytes == 0, "PanelTemplate.Append must allocate 0 B/op on warm template, measured " + bytes);
    }
}
