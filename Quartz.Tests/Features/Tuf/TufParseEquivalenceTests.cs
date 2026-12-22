#nullable enable
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Quartz.Features.Tuf;
using static Asserts;
static class TufParseEquivalenceTests {
    private static byte[] Utf8(string json) => Encoding.UTF8.GetBytes(json);
    private const string RichLevel = """
        {"id":5358,"song":"  REBIRTH \t now ","artist":"Silentroom","clears":14,"likes":2,"suffix":"(Hard)","fileId":"abc123",
         "updatedAt":"2025-05-01T12:00:00Z","videoLink":"https://youtu.be/x","difficulty":{"name":"G9","color":"#00bbff","extra":[1,2]},
         "dlLink":"https://cdn.tuforums.com/zips/file.zip","tags":["a",{"b":1}],
         "levelCredits":[{"role":"vfx","creator":{"name":"V1"}},{"role":"Charter","creator":{"name":"C1"}},{"role":"co-charter","creator":{"name":"C2"}},
          {"role":"charter","creator":{"name":"C3"}},{"role":"charter","creator":{"name":"C4"}},{"role":"charter","creator":null},{"creator":{"name":"  "}}]}
        """;
    private static readonly string[] LevelLists = [
        "{\"results\":[" + RichLevel + "],\"hasMore\":true}",
        """{"results":[{"id":1,"song":null,"artist":null,"difficulty":null,"levelCredits":null,"clears":null,"likes":null,"dlLink":null,"videoLink":null,"fileId":null,"updatedAt":null}],"hasMore":false}""",
        """{"results":[{"id":"77","clears":"5","likes":" 3 ","song":12345,"artist":true,"creator":"Flat","charter":"Ignored","difficulty":{"name":7,"color":"#GGGGGG"}}],"hasMore":"true"}""",
        """{"results":[{"id":8,"creator":"","charter":"Charter","levelCredits":[{"role":"charter","creator":{"name":"FromCredits"}}]}],"hasMore":1}""",
        """{"results":[{"id":9,"charter":"OnlyCharter"},{"id":10,"creator":"  ","levelCredits":[{"role":"art","creator":{"name":"Other"}}]}]}""",
        """{"hasMore":true,"results":[1,null,"x",[],{"id":-4},{"id":11,"clears":-3,"likes":2.0,"dlLink":"https://evil.example.com/a.zip"},{}]}""",
        """{"results":[{"id":12,"dlLink":"https://api.tuforums.com/cdn/file","updatedAt":"not a date","difficulty":{"color":"#abcdef"}}],"extra":{"deep":[[[1]]]}}""",
    ];
    private static readonly string[] SingleLevels = [
        "{\"level\":" + RichLevel + "}",
        RichLevel,
        """{"level":null}""",
        """{"id":3,"level":{"id":4,"song":"Wrapped"}}""",
        """{"level":{"id":0}}""",
        """{"song":"no id"}""",
    ];
    private static readonly string[] PackLists = [
        """
        {"total":150,"packs":[
          {"id":"pack_1","name":"  Collection   One ","levelCount":0,"totalLevelCount":12,"favoritesCount":"4","iconUrl":"https://cdn.tuforums.com/i.png",
           "packOwner":{"nickname":null,"username":"user1"},
           "packItems":[{"referencedLevel":null},{"other":1},{"referencedLevel":{"id":"55","song":"  "}},{"referencedLevel":{"id":56,"song":"A"}},
             {"referencedLevel":{"id":57,"song":"B"}},{"referencedLevel":{"id":58,"song":"C"}},{"referencedLevel":{"id":59,"song":"D"}}]},
          {"id":"bad id!","name":"Rejected"},
          {"id":12345,"name":null,"packOwner":"scalar","packItems":null},
          null, 3,
          {"id":"p-2","levelCount":-1,"favoritesCount":null,"packOwner":{"nickname":"Nick","username":"user2"}}
        ]}
        """,
        """{"packs":[],"total":"9"}""",
        """{"packs":[{"id":"x","packItems":[{"referencedLevel":{"song":"NoId"}},{"referencedLevel":{"id":0,"song":"Zero"}},{"referencedLevel":{"id":5}}]}]}""",
    ];
    private static readonly string[] PackTrees = [
        """
        {"id":"pack01","items":[
          {"id":30,"type":"folder","sortOrder":2,"name":"Second","children":[
            {"id":301,"type":"level","sortOrder":1,"levelId":500,"referencedLevel":{"id":500,"song":"Dup","diffId":3,"dl":"https://cdn.tuforums.com/zips/500.zip"}},
            {"type":"level","sortOrder":0,"levelId":"501","referencedLevel":{"id":0,"song":"ByItemId","diffId":"2","creator":"","charter":"Ch","levelCredits":[{"role":"charter","creator":{"name":"Cr"}}]}}
          ]},
          {"id":10,"type":"folder","sortOrder":1,"name":"First","children":null},
          {"id":11,"type":"level","sortOrder":1,"referencedLevel":{"id":500,"song":"Dup first","diffId":1,"dlLink":"https://cdn.tuforums.com/zips/500a.zip","dl":"https://cdn.tuforums.com/zips/ignored.zip"}},
          {"type":"level","referencedLevel":{"id":502,"song":"NoKey","clears":"7","likes":null,"videoLink":"https://youtu.be/y","levelCredits":[{"role":"art","creator":{"name":"Other"}}]}},
          {"type":"level","referencedLevel":null},
          {"type":"level","levelId":503},
          null, "x",
          {"id":"str","type":"folder","name":"  Spaced   Name ","children":[{"type":"folder","children":[{"referencedLevel":{"id":504}}]}]}
        ]}
        """,
        """{"pack":{"items":[{"id":1,"referencedLevel":{"id":600,"song":"Nested"}}]}}""",
        """{"items":null,"pack":{"items":[{"id":1,"referencedLevel":{"id":601}}]}}""",
        """{"pack":{"items":[{"id":2,"referencedLevel":{"id":602}}]},"items":[{"id":3,"referencedLevel":{"id":603}}]}""",
        """{"items":"scalar"}""",
        """{"other":1}""",
    ];
    private static readonly string Difficulties = """
        [{"id":1,"name":"G1","color":"#112233","sortOrder":5},{"id":"2","name":"  G2 ","color":"#aabbcc","sortOrder":"6"},
         {"id":3,"name":null,"color":null},{"id":0,"name":"Zero"},null,7,{"id":4,"name":"G4","sortOrder":1.0}]
        """;
    public static void TestLevelParsersMatchLegacy() {
        foreach(string json in LevelLists) {
            Assert(DescribePage(TufApiClient.Parse(Utf8(json))) == DescribePage(LegacyParse(json)), "level list must parse like the JObject parser: " + json);
        }
        foreach(string json in SingleLevels) {
            Assert(Describe(TufApiClient.ParseLevel(Utf8(json))) == Describe(LegacyParseLevel(json)), "single level must parse like the JObject parser: " + json);
        }
    }
    public static void TestPackParsersMatchLegacy() {
        foreach(string json in PackLists) {
            Assert(DescribePacks(TufPackApiClient.ParsePacks(Utf8(json))) == DescribePacks(LegacyParsePacks(json)), "pack list must parse like the JObject parser: " + json);
        }
        TufDifficultyDictionary diffs = TufPackApiClient.ParseDifficulties(Utf8(Difficulties));
        TufDifficultyDictionary legacyDiffs = LegacyParseDifficulties(Difficulties);
        for(int id = -1; id <= 8; id++) {
            Assert(diffs.Resolve(id) == legacyDiffs.Resolve(id) && diffs.RankOf(id) == legacyDiffs.RankOf(id), "difficulty " + id + " must resolve like the JObject parser");
        }
        foreach(string json in PackTrees) {
            Assert(DescribeItems(TufPackApiClient.ParsePackItems(Utf8(json), diffs)) == DescribeItems(LegacyParsePackItems(json, diffs)), "pack tree must parse like the JObject parser: " + json);
        }
    }
    private static string Describe(TufLevel? l) => l == null ? "null" : string.Join("|", l.Id, l.Song, l.Artist, l.Creator, l.Difficulty,
        l.DifficultyColor, l.Clears, l.Likes, l.DownloadUri?.ToString() ?? "-", l.VideoLink, l.Suffix, l.FileId, l.UpdatedAtUtc, l.DifficultyRank);
    private static string DescribePage(TufPage p) => p.HasMore + ";" + p.ConsumedCount + ";" + string.Join(";", p.Results.Select(Describe));
    private static string DescribePacks(TufPacksPage p) => p.Total + ";" + string.Join(";", p.Results.Select(k =>
        string.Join("|", k.Id, k.Name, k.Owner, k.LevelCount, k.Favorites, string.Join(",", k.Preview), k.IconUrl, k.FirstLevelId)));
    private static string DescribeItems(IReadOnlyList<TufPackItem> items) => "[" + string.Join(";", items.Select(i =>
        i.Key + ":" + i.Name + ":" + Describe(i.Level) + DescribeItems(i.Children))) + "]";
    private static JToken Load(string json) {
        using StringReader sr = new(json);
        using JsonTextReader reader = new(sr) { MaxDepth = 64 };
        return JToken.ReadFrom(reader);
    }
    private static TufPage LegacyParse(string json) {
        JObject root = (JObject)Load(json);
        JArray results = (JArray)root["results"]!;
        List<TufLevel> levels = [];
        foreach(JObject token in results.OfType<JObject>()) {
            TufLevel? level = LegacyBuildLevel(token);
            if(level != null) levels.Add(level);
        }
        return new TufPage(levels, root.Value<bool?>("hasMore") == true, results.Count);
    }
    private static TufLevel? LegacyParseLevel(string json) {
        JObject root = (JObject)Load(json);
        JToken level = root["level"] ?? root;
        return level is JObject ? LegacyBuildLevel(level) : null;
    }
    private static TufLevel? LegacyBuildLevel(JToken token) {
        int id = token.Value<int?>("id") ?? 0;
        if(id <= 0) return null;
        Uri.TryCreate(token.Value<string>("dlLink"), UriKind.Absolute, out Uri? download);
        if(!TufNetworkPolicy.IsAllowedDownloadUri(download!)) download = null;
        JObject? diff = token["difficulty"] as JObject;
        return new TufLevel(id,
            TufInput.CapDisplay(token.Value<string>("song"), "Unknown song"),
            TufInput.CapDisplay(token.Value<string>("artist"), "Unknown artist"),
            TufInput.CapDisplay(LegacyExtract(token), "Unknown creator"),
            TufInput.CapDisplay(diff?.Value<string>("name"), "Unranked", 40),
            TufInput.NormalizeColor(diff?.Value<string>("color")),
            Math.Max(0, token.Value<int?>("clears") ?? 0),
            Math.Max(0, token.Value<int?>("likes") ?? 0),
            download) {
            VideoLink = TufInput.CapDisplay(token.Value<string>("videoLink"), "", 300),
            Suffix = TufInput.CapDisplay(token.Value<string>("suffix"), "", 40),
            FileId = TufInput.CapDisplay(token.Value<string>("fileId"), "", 64),
            UpdatedAtUtc = TufUpdateCheck.ParseStamp(token.Value<string>("updatedAt")),
        };
    }
    private static int SafeInt(JToken? token, string name) {
        try { return token?.Value<int?>(name) ?? 0; } catch(FormatException) { return 0; } catch(InvalidCastException) { return 0; } catch(OverflowException) { return 0; }
    }
    private static TufPacksPage LegacyParsePacks(string json) {
        JObject root = (JObject)Load(json);
        JArray packs = (JArray)root["packs"]!;
        List<TufPack> result = [];
        foreach(JObject token in packs.OfType<JObject>()) {
            string? id = token.Value<string>("id");
            if(!TufPackApiClient.IsValidPackId(id)) continue;
            JObject? owner = token["packOwner"] as JObject;
            string ownerName = TufInput.CapDisplay(owner?.Value<string>("nickname") ?? owner?.Value<string>("username"), "Unknown", 60);
            List<string> preview = [];
            int firstLevelId = 0;
            if(token["packItems"] is JArray items) {
                foreach(JObject item in items.OfType<JObject>()) {
                    JObject? referenced = item["referencedLevel"] as JObject;
                    if(firstLevelId <= 0) firstLevelId = Math.Max(0, SafeInt(referenced, "id"));
                    string song = referenced?.Value<string>("song") ?? "";
                    if(!string.IsNullOrWhiteSpace(song)) preview.Add(TufInput.CapDisplay(song, "", 60));
                    if(preview.Count >= 3) break;
                }
            }
            int levelCount = SafeInt(token, "levelCount");
            if(levelCount <= 0) levelCount = SafeInt(token, "totalLevelCount");
            result.Add(new TufPack(id!, TufInput.CapDisplay(token.Value<string>("name"), "Untitled pack", 80), ownerName,
                Math.Max(0, levelCount), Math.Max(0, SafeInt(token, "favoritesCount")), preview.AsReadOnly()) {
                IconUrl = TufInput.CapDisplay(token.Value<string>("iconUrl"), "", 300),
                FirstLevelId = firstLevelId
            });
        }
        return new TufPacksPage(result, Math.Max(SafeInt(root, "total"), result.Count));
    }
    private static TufDifficultyDictionary LegacyParseDifficulties(string json) {
        Dictionary<int, (string, string, int)> map = new();
        foreach(JObject token in ((JArray)Load(json)).OfType<JObject>()) {
            int id = SafeInt(token, "id");
            if(id <= 0) continue;
            map[id] = (TufInput.CapDisplay(token.Value<string>("name"), "Unranked", 40), TufInput.NormalizeColor(token.Value<string>("color")), SafeInt(token, "sortOrder"));
        }
        return new TufDifficultyDictionary(map);
    }
    private static IReadOnlyList<TufPackItem> LegacyParsePackItems(string json, TufDifficultyDictionary difficulties) {
        JObject root = (JObject)Load(json);
        JToken? items = root["items"] ?? (root["pack"] as JObject)?["items"];
        if(items is not JArray array) return Array.Empty<TufPackItem>();
        HashSet<int> seen = [];
        long syntheticKey = -1;
        return LegacyBuildItems(array, difficulties, seen, ref syntheticKey);
    }
    private static IReadOnlyList<TufPackItem> LegacyBuildItems(JArray items, TufDifficultyDictionary difficulties, HashSet<int> seen, ref long syntheticKey) {
        List<TufPackItem> result = [];
        foreach(JObject item in items.OfType<JObject>().OrderBy(t => SafeInt(t, "sortOrder"))) {
            long key;
            try { key = item.Value<long?>("id") ?? syntheticKey--; } catch(FormatException) { key = syntheticKey--; }
            if((item.Value<string>("type") ?? "") == "folder") {
                IReadOnlyList<TufPackItem> children = item["children"] is JArray childArray
                    ? LegacyBuildItems(childArray, difficulties, seen, ref syntheticKey) : Array.Empty<TufPackItem>();
                result.Add(new TufPackItem(key, TufInput.CapDisplay(item.Value<string>("name"), "Folder", 60), children));
                continue;
            }
            if(item["referencedLevel"] is not JObject level) continue;
            int id = SafeInt(level, "id");
            if(id <= 0) id = SafeInt(item, "levelId");
            if(id <= 0 || !seen.Add(id)) continue;
            Uri.TryCreate(level.Value<string>("dlLink") ?? level.Value<string>("dl"), UriKind.Absolute, out Uri? download);
            if(!TufNetworkPolicy.IsAllowedDownloadUri(download!)) download = null;
            (string diffName, string diffColor) = difficulties.Resolve(SafeInt(level, "diffId"));
            result.Add(new TufPackItem(key, new TufLevel(id,
                TufInput.CapDisplay(level.Value<string>("song"), "Unknown song"),
                TufInput.CapDisplay(level.Value<string>("artist"), "Unknown artist"),
                TufInput.CapDisplay(LegacyExtract(level), "Unknown creator"),
                diffName, diffColor,
                Math.Max(0, SafeInt(level, "clears")),
                Math.Max(0, SafeInt(level, "likes")),
                download) {
                DifficultyRank = difficulties.RankOf(SafeInt(level, "diffId")),
                VideoLink = TufInput.CapDisplay(level.Value<string>("videoLink"), "", 300)
            }));
        }
        return result;
    }
    private static string? LegacyExtract(JToken level) {
        string? flat = level.Value<string>("creator") ?? level.Value<string>("charter");
        if(!string.IsNullOrWhiteSpace(flat)) return flat;
        if(level["levelCredits"] is not JArray credits) return null;
        List<string> charters = [];
        List<string> others = [];
        foreach(JObject credit in credits.OfType<JObject>()) {
            string? name = (credit["creator"] as JObject)?.Value<string>("name");
            if(string.IsNullOrWhiteSpace(name)) continue;
            string role = credit.Value<string>("role") ?? "";
            (role.Contains("charter", StringComparison.OrdinalIgnoreCase) ? charters : others).Add(name!);
        }
        List<string> chosen = charters.Count > 0 ? charters : others;
        if(chosen.Count == 0) return null;
        return chosen.Count <= 3 ? string.Join(" & ", chosen) : string.Join(" & ", chosen.Take(3)) + " …";
    }
}
