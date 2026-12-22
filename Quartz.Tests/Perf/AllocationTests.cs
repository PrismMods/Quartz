using Newtonsoft.Json.Linq;
using Quartz.Compat.Game;
using Quartz.Core;
using Quartz.IO;
using Quartz.Localization;
using Quartz.Utility;
using static Asserts;
static class AllocationTests {
    sealed class Owner {
        public float Ratio = 0.97f;
        public int Count = 12;
        public bool Flag = true;
        public string Name = "owner";
        public float RatioProp => Ratio;
        public int Hits(HitKind kind) => (int)kind + Count;
        public int Extra(int a, int b = 1, string c = "x") => a + b + c.Length;
        public float Painted;
        public void Paint(Rgba c) => Painted = c.R + c.A;
    }
    struct Rgba { public float R, A; }
    enum HitKind { Perfect, Early, Late }
    private static void Report(string label, Action body, int iterations = 4096) {
        long b = Alloc.BytesPerOp(body, iterations);
        double ns = Alloc.NsPerOp(body, iterations);
        Console.WriteLine($"  {label,-38} {b,8} B/op  {ns,10:F1} ns/op");
    }
    private static Dictionary<string, Dictionary<string, string>> ParseLangLegacy(string json) {
        Dictionary<string, Dictionary<string, string>> result = [];
        JObject root = JObject.Parse(json);
        foreach(JProperty property in root.Properties()) {
            if(property.Value is not JObject block) continue;
            if(!block.TryGetValue("0KTL", out JToken kt) || kt.ToString() != "DO_NOT_TRANSLATE_THIS_KEY!") continue;
            Dictionary<string, string> dict = [];
            foreach(KeyValuePair<string, JToken> kv in block) {
                if(kv.Key == "0KTL" || kv.Value is JArray) continue;
                dict[kv.Key] = kv.Value?.ToString() ?? "";
            }
            result[property.Name] = dict;
        }
        return result;
    }
    public static void ReportBaseline() {
        Owner owner = new();
        Refl.Member ratioField = new(typeof(Owner), nameof(Owner.Ratio));
        Refl.Member ratioProp = new(typeof(Owner), nameof(Owner.RatioProp));
        Refl.Member countField = new(typeof(Owner), nameof(Owner.Count));
        Refl.Member flagField = new(typeof(Owner), nameof(Owner.Flag));
        Refl.Member nameField = new(typeof(Owner), nameof(Owner.Name));
        System.Reflection.MethodInfo hits = Refl.Method(typeof(Owner), nameof(Owner.Hits), 1);
        Func<Owner, float> boundGetter = ratioProp.BindGetter<Owner, float>();
        Func<Owner, HitKind, int> boundMethod = Refl.BindMethod<Func<Owner, HitKind, int>>(hits);
        Report("Refl.Member.Get<float> (field)", () => Alloc.Consume(ratioField.Get<float>(owner)));
        Report("Refl.Member.Get<float> (property)", () => Alloc.Consume(ratioProp.Get<float>(owner)));
        Report("Refl.Member.Get<int> (field)", () => Alloc.Consume(countField.Get<int>(owner)));
        Report("Refl.Member.Get<bool> (field)", () => Alloc.Consume(flagField.Get<bool>(owner)));
        Report("Refl.Member.Get<string> (field)", () => Alloc.Consume(nameField.Get<string>(owner)));
        Report("Refl.Invoke(m, inst, enumArg)", () => Alloc.Consume(Refl.Invoke(hits, owner, HitKind.Late)));
        Report("Refl.Method cache hit", () => Alloc.Consume(Refl.Method(typeof(Owner), nameof(Owner.Hits), 1)));
        Report("Refl.ResolveMethod (uncached)", () => Alloc.Consume(Refl.ResolveMethod(typeof(Owner), nameof(Owner.Extra), 1)));
        Report("new Refl.Member(type, name)", () => Alloc.Consume(new Refl.Member(typeof(Owner), nameof(Owner.Ratio))));
        Report("bound getter -> float", () => Alloc.Consume(boundGetter(owner)));
        Report("bound method -> int (enum arg)", () => Alloc.Consume(boundMethod(owner, HitKind.Late)));
        System.Reflection.MethodInfo paint = typeof(Owner).GetMethod(nameof(Owner.Paint))!;
        object[] paintArgs = new object[1];
        Rgba rgba = new() { R = 1f, A = 0.5f };
        Action<Owner, Rgba> boundPaint = Refl.BindMethod<Action<Owner, Rgba>>(paint)!;
        Report("Refl.TryRead(ref field)", () => { Refl.TryRead(owner, nameof(Owner.Name), out object v); Alloc.Consume(v); });
        Report("MethodInfo.Invoke(struct arg)", () => { paintArgs[0] = rgba; paint.Invoke(owner, paintArgs); });
        Report("bound Action(struct arg)", () => boundPaint(owner, rgba));
        Report("SemVer.TryParse(prerelease)", () => Alloc.Consume(SemVer.TryParse("v3.0.7-alpha.12", out _)));
        Report("SemVer.TryParse(stable)", () => Alloc.Consume(SemVer.TryParse("3.0.7", out _)));
        string[] searchCorpus = [
            "Default (Cookie Run Bold)", "godoMaum (ADOFAI)", "Maplestory Bold", "Gmarket Sans Medium",
            "SUIT Medium", "Noto Sans SC", "Pretendard Bold", "JetBrains Mono", "Inter Regular",
            "Roboto Medium", "Open Sans", "Source Han Sans", "Nanum Gothic", "Spoqa Han Sans",
            "Key Viewer", "Judgement Restriction", "Effect Remover", "Visual Tweaks", "Planet Colors",
            "Auto Deafen", "Calibration", "Tile Arc", "UI Hiding", "Key Limiter",
        ];
        Report("StringUtils.Search(24 items)", () => Alloc.Consume(StringUtils.Search("sans", searchCorpus)));
        static T ReadLegacy<T>(JToken t, string k, T fb) {
            JToken v = t[k];
            return v == null ? fb : v.Value<T>();
        }
        JObject sampleSettings = JObject.Parse("{\"Active\":true,\"Count\":42,\"Scale\":0.85,\"Opacity\":1,\"Name\":\"Quartz\",\"Empty\":null}");
        Report("IOUtils.Read legacy (5 scalars)", () => {
            Alloc.Consume(ReadLegacy(sampleSettings, "Active", false));
            Alloc.Consume(ReadLegacy(sampleSettings, "Count", 0));
            Alloc.Consume(ReadLegacy(sampleSettings, "Scale", 1f));
            Alloc.Consume(ReadLegacy(sampleSettings, "Opacity", 1f));
            Alloc.Consume(ReadLegacy(sampleSettings, "Name", ""));
        });
        Report("IOUtils.Read typed (5 scalars)", () => {
            Alloc.Consume(IOUtils.Read(sampleSettings, "Active", false));
            Alloc.Consume(IOUtils.Read(sampleSettings, "Count", 0));
            Alloc.Consume(IOUtils.Read(sampleSettings, "Scale", 1f));
            Alloc.Consume(IOUtils.Read(sampleSettings, "Opacity", 1f));
            Alloc.Consume(IOUtils.Read(sampleSettings, "Name", ""));
        });
        string repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../"));
        string enPath = Path.Combine(repo, "Quartz", "Resource", "Export", "Lang", "en-US.json");
        if(File.Exists(enPath)) {
            string enJson = File.ReadAllText(enPath);
            Report("Lang JObject.Parse(en-US.json)", () => Alloc.Consume(ParseLangLegacy(enJson)), 128);
            Report("Lang LangJsonParser(en-US.json)", () => {
                using StringReader sr = new(enJson);
                Alloc.Consume(LangJsonParser.Parse(sr, "0KTL", "DO_NOT_TRANSLATE_THIS_KEY!"));
            }, 128);
            string[] featLangs = Directory.GetFiles(Path.Combine(repo, "Quartz", "Features"), "*.json", SearchOption.AllDirectories)
                .Where(p => p.Contains(Path.DirectorySeparatorChar + "Lang" + Path.DirectorySeparatorChar)).ToArray();
            string[] featJsons = featLangs.Select(File.ReadAllText).ToArray();
            Report($"Lang JObject.Parse({featJsons.Length} feat files)", () => {
                for(int i = 0; i < featJsons.Length; i++) Alloc.Consume(ParseLangLegacy(featJsons[i]));
            }, 32);
            Report($"Lang LangJsonParser({featJsons.Length} feat files)", () => {
                for(int i = 0; i < featJsons.Length; i++) {
                    using StringReader sr = new(featJsons[i]);
                    Alloc.Consume(LangJsonParser.Parse(sr, "0KTL", "DO_NOT_TRANSLATE_THIS_KEY!"));
                }
            }, 32);
        }
    }
    public static void TestABoundPropertyGetterDoesNotBox() {
        Owner owner = new();
        Refl.Member ratioProp = new(typeof(Owner), nameof(Owner.RatioProp));
        Func<Owner, float> bound = ratioProp.BindGetter<Owner, float>();
        Assert(bound != null, "a readable instance property must bind to a typed getter");
        Assert(Math.Abs(bound(owner) - owner.Ratio) < 0.0001f, "the bound getter must read the same value as the reflective path");
        long bytes = Alloc.BytesPerOp(() => Alloc.Consume(bound(owner)));
        Assert(bytes == 0, "a bound value-typed getter must not box, measured " + bytes + " B/op");
    }
    public static void TestABoundMethodDoesNotBoxItsArgumentsOrReturn() {
        Owner owner = new();
        System.Reflection.MethodInfo hits = Refl.Method(typeof(Owner), nameof(Owner.Hits), 1);
        Func<Owner, HitKind, int> bound = Refl.BindMethod<Func<Owner, HitKind, int>>(hits);
        Assert(bound != null, "a matching signature must bind to a typed delegate");
        Assert(bound(owner, HitKind.Late) == owner.Hits(HitKind.Late), "the bound delegate must return the same value as the reflective path");
        long bytes = Alloc.BytesPerOp(() => Alloc.Consume(bound(owner, HitKind.Late)));
        Assert(bytes == 0, "a bound method must not box its value arguments or its return, measured " + bytes + " B/op");
    }
    public static void TestBindingIsInertOnMismatchesRatherThanThrowing() {
        Refl.Member ratioProp = new(typeof(Owner), nameof(Owner.RatioProp));
        Assert(ratioProp.BindGetter<Owner, int>() == null, "a wrong value type must bind to null, not throw");
        Refl.Member field = new(typeof(Owner), nameof(Owner.Ratio));
        Assert(field.BindGetter<Owner, float>() == null, "a field has no getter method and must bind to null");
        Refl.Member missing = new(typeof(Owner), "nothingNamedThis");
        Assert(missing.BindGetter<Owner, float>() == null, "an absent member must bind to null");
        Assert(Refl.BindMethod<Func<Owner, int>>(null) == null, "a null MethodInfo must bind to null");
    }
    public static void TestReferenceTypedReadsAreAllocationFree() {
        Owner owner = new();
        Refl.Member nameField = new(typeof(Owner), nameof(Owner.Name));
        long bytes = Alloc.BytesPerOp(() => Alloc.Consume(nameField.Get<string>(owner)));
        Assert(bytes == 0, "a reference-typed late-bound read must not allocate, measured " + bytes + " B/op");
    }
    public static void TestMethodLookupOnAWarmCacheIsAllocationFree() {
        long bytes = Alloc.BytesPerOp(() => Alloc.Consume(Refl.Method(typeof(Owner), nameof(Owner.Hits), 1)));
        Assert(bytes == 0, "a warm Refl.Method cache hit must not allocate, measured " + bytes + " B/op");
    }
}
