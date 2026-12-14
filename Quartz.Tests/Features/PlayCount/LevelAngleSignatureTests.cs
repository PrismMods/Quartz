using Quartz.Features.PlayCount;
using static Asserts;
static class LevelAngleSignatureTests {
    private const string Decorated = """
        {"angleData":[0,180,90.0,270],"settings":{"bgColor":"000000","zoom":100},"actions":[{"floor":3,"eventType":"MoveCamera"}],"decorations":[{"floor":1,"eventType":"AddDecoration"}]}
        """;
    private const string Restyled = """
        {"angleData":[0.0, 180, 90, 270.000],"settings":{"bgColor":"ff0000","zoom":250},"actions":[{"floor":3,"eventType":"MoveCamera"},{"floor":5,"eventType":"Pause"}],"decorations":[]}
        """;
    private const string Rechart = """
        {"angleData":[0,180,90,180],"settings":{"bgColor":"000000"},"actions":[]}
        """;
    public static void TestVisualEditsKeepTheSameSignature() {
        string sig = LevelAngleSignature.Extract(Decorated);
        Assert(sig != null, "angleData must produce a signature");
        Assert(sig == LevelAngleSignature.Extract(Restyled), "camera/decoration/settings edits must not change the signature");
    }
    public static void TestAngleEditsChangeTheSignature() =>
        Assert(LevelAngleSignature.Extract(Decorated) != LevelAngleSignature.Extract(Rechart), "a changed angle must change the signature");
    public static void TestOldFormatUsesPathData() {
        string sig = LevelAngleSignature.Extract("""{"pathData":"RRLLDU","settings":{"zoom":100}}""");
        Assert(sig == "path:RRLLDU", "pathData must drive the signature on old-format levels");
        Assert(sig == LevelAngleSignature.Extract("""{"pathData":"RRLLDU","settings":{"zoom":400},"decorations":[1]}"""), "old-format visual edits must not change the signature");
    }
    public static void TestUnparseableInputFallsBackToNull() {
        Assert(LevelAngleSignature.Extract("""{"angleData":[0,nope,90]}""") == null, "garbage angles must not yield a signature");
        Assert(LevelAngleSignature.Extract("{}") == null, "a file with neither field must not yield a signature");
        Assert(LevelAngleSignature.Extract("") == null, "empty input must not yield a signature");
    }
    public static void TestMatchesLegacyFormatting() {
        string[] samples = ["0", "-0", "-0.0", "90", "180.5", " 45.25 ", "\t15\n", "0.3333333", "-90", "999", "999999", "1000000", "-1000000", "1e2", "1E-4", "123456.789", "3.4e38", "-3.4e38", "1e-45", "7.0005", "360.0001"];
        Random rng = new(12345);
        for(int round = 0; round < 400; round++) {
            int n = 1 + rng.Next(40);
            string[] parts = new string[n];
            for(int i = 0; i < n; i++) parts[i] = samples[rng.Next(samples.Length)];
            string text = "{\"angleData\":[" + string.Join(",", parts) + "]}";
            string expected = LegacyNormalize(string.Join(",", parts));
            Assert(LevelAngleSignature.Extract(text) == expected, "signature must match the legacy formatter for: " + text);
        }
        string big = string.Join(",", Enumerable.Repeat("3.4e38", 300));
        Assert(LevelAngleSignature.Extract("{\"angleData\":[" + big + "]}") == LegacyNormalize(big), "huge values must not overflow the buffer");
    }
    private static string LegacyNormalize(string raw) {
        string[] parts = raw.Split(',');
        System.Text.StringBuilder sb = new();
        sb.Append("angles:").Append(parts.Length);
        for(int i = 0; i < parts.Length; i++) {
            if(!float.TryParse(parts[i].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) return null;
            sb.Append(':').Append(v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }
}
