using Newtonsoft.Json.Linq;
using Quartz.Localization;
using static Asserts;
static class LangJsonParserTests {
    private const string KtlKey = "0KTL";
    private const string KtlVal = "DO_NOT_TRANSLATE_THIS_KEY!";
    public static void TestMatchesJObjectAcrossAllShippedFiles() {
        string repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../"));
        List<string> files = [
            .. Directory.GetFiles(Path.Combine(repo, "Quartz", "Resource", "Export", "Lang"), "*.json"),
            .. Directory.GetFiles(Path.Combine(repo, "Quartz", "Features"), "*.json", SearchOption.AllDirectories)
                .Where(p => p.Contains(Path.DirectorySeparatorChar + "Lang" + Path.DirectorySeparatorChar)),
        ];
        Assert(files.Count >= 80, "expected export + feature lang files, found " + files.Count);
        foreach(string file in files) {
            string json = File.ReadAllText(file);
            JObject root = JObject.Parse(json);
            using StringReader sr = new(json);
            List<ParsedLangBlock> blocks = LangJsonParser.Parse(sr, KtlKey, KtlVal);
            Dictionary<string, ParsedLangBlock> byLang = blocks.ToDictionary(b => b.Language, StringComparer.Ordinal);
            foreach(JProperty prop in root.Properties()) {
                if(prop.Value is not JObject block) continue;
                if(!block.TryGetValue(KtlKey, out JToken kt) || kt.ToString() != KtlVal) continue;
                Assert(byLang.TryGetValue(prop.Name, out ParsedLangBlock parsed), "missing block " + prop.Name + " in " + file);
                foreach(KeyValuePair<string, JToken> kv in block) {
                    if(kv.Key == KtlKey) continue;
                    if(kv.Value is JArray arr) {
                        Assert(parsed.Arrays != null && parsed.Arrays.TryGetValue(kv.Key, out string[] got) && got.Length == arr.Count,
                            "missing/mismatched array " + kv.Key);
                        string[] gotArr = parsed.Arrays[kv.Key];
                        for(int i = 0; i < arr.Count; i++) Assert(gotArr[i] == arr[i].ToString(), "array item mismatch for " + kv.Key);
                    } else {
                        string expected = kv.Value?.ToString() ?? "";
                        Assert(parsed.Strings.TryGetValue(kv.Key, out string got) && got == expected,
                            "value mismatch for " + kv.Key + " in " + file);
                    }
                }
            }
        }
    }
    public static void TestHandlesInvalidKtlNonObjectsAndScalars() {
        string json = """
        {
          "bad": 123,
          "no-ktl": { "A": "1" },
          "wrong-ktl": { "0KTL": "WRONG", "A": "1" },
          "ok": {
            "NUM": 42,
            "BOOL": true,
            "NULL": null,
            "ARR": ["x", 7],
            "0KTL": "DO_NOT_TRANSLATE_THIS_KEY!"
          }
        }
        """;
        List<string> nonObjects = [];
        List<string> badKtls = [];
        using StringReader sr = new(json);
        List<ParsedLangBlock> blocks = LangJsonParser.Parse(sr, KtlKey, KtlVal, nonObjects.Add, badKtls.Add);
        Assert(nonObjects.Count == 1 && nonObjects[0] == "bad", "non-object block callback fires");
        Assert(badKtls.Count == 2 && badKtls.Contains("no-ktl") && badKtls.Contains("wrong-ktl"), "invalid ktl callbacks fire");
        Assert(blocks.Count == 1 && blocks[0].Language == "ok", "only valid block kept");
        Assert(blocks[0].Strings["NUM"] == "42", "int scalar");
        Assert(blocks[0].Strings["BOOL"] == "True", "bool scalar");
        Assert(blocks[0].Strings["NULL"] == "", "null scalar");
        Assert(blocks[0].Arrays["ARR"].SequenceEqual(["x", "7"]), "mixed array");
    }
}
