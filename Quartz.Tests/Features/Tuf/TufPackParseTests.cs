using System.Text;
using Quartz.Features.Tuf;
using static Asserts;
static class TufPackParseTests {
    public static void TestPackListParsing() {
        const string json = """
        {
          "packs": [
            {
              "id": "RCAXIAv9",
              "name": "FAINT Full Collection",
              "levelCount": 24,
              "favoritesCount": 7,
              "packOwner": { "nickname": "makk.borealis", "username": "makk" },
              "packItems": [
                { "levelId": 5358, "referencedLevel": { "song": "REBIRTH" } },
                { "levelId": 5644, "referencedLevel": { "song": "humanity" } }
              ]
            },
            { "id": "bad id!", "name": "rejected" },
            { "id": 42, "name": "numeric id tolerated", "totalLevelCount": "3", "favoritesCount": "oops" }
          ],
          "total": 147
        }
        """;
        TufPacksPage page = TufPackApiClient.ParsePacks(Encoding.UTF8.GetBytes(json));
        Assert(page.Total == 147, "total read");
        Assert(page.Results.Count == 2, "invalid pack id skipped");
        TufPack pack = page.Results[0];
        Assert(pack.Id == "RCAXIAv9", "string id preserved");
        Assert(pack.Name == "FAINT Full Collection", "name read");
        Assert(pack.Owner == "makk.borealis", "owner nickname preferred");
        Assert(pack.LevelCount == 24, "levelCount read");
        Assert(pack.Favorites == 7, "favorites read");
        Assert(pack.Preview.Count == 2 && pack.Preview[0] == "REBIRTH", "preview songs read");
        TufPack numeric = page.Results[1];
        Assert(numeric.Id == "42", "numeric id read as string");
        Assert(numeric.LevelCount == 3, "totalLevelCount fallback with string number");
        Assert(numeric.Favorites == 0, "garbage count swallowed to zero");
        Assert(TufPackApiClient.IsValidPackId("RCAXIAv9"), "link code id accepted");
        Assert(!TufPackApiClient.IsValidPackId(""), "empty id rejected");
        Assert(!TufPackApiClient.IsValidPackId("a/../b"), "path chars rejected");
        Assert(!TufPackApiClient.IsValidPackId(new string('x', 65)), "oversized id rejected");
    }
    public static void TestPackTreeParsing() {
        const string json = """
        {
          "id": "RCAXIAv9",
          "items": [
            {
              "type": "folder", "sortOrder": 1, "name": "Chapter 2",
              "children": [
                {
                  "type": "level", "sortOrder": 0, "levelId": 5644,
                  "referencedLevel": {
                    "id": 5644, "song": "humanity", "artist": "Qyubey", "diffId": 4,
                    "clears": 9,
                    "dlLink": "https://api.tuforums.com/cdn/abc",
                    "levelCredits": [
                      { "role": "vfxer", "creator": { "name": "kernby" } },
                      { "role": "charter", "creator": { "name": "hotduck" } }
                    ]
                  }
                }
              ]
            },
            {
              "type": "level", "sortOrder": 0, "levelId": 5358,
              "referencedLevel": {
                "id": 5358, "song": "REBIRTH", "artist": "Dictate & Silentroom", "diffId": 6,
                "clears": 14,
                "dlLink": "https://evil.example.com/zip",
                "levelCredits": [
                  { "role": "vfxer", "creator": { "name": "kernby" } }
                ]
              }
            },
            { "type": "level", "sortOrder": 2, "levelId": 5358,
              "referencedLevel": { "id": 5358, "song": "REBIRTH dup" } }
          ]
        }
        """;
        var difficulties = new TufDifficultyDictionary(new() {
            [4] = ("G1", "#FF0000", 21),
            [6] = ("P6", "#00BBFF", 6)
        });
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        IReadOnlyList<TufLevel> levels = TufPackApiClient.ParsePackLevels(bytes, difficulties);
        Assert(levels.Count == 2, "duplicate level id removed");
        Assert(levels[0].Id == 5358 && levels[1].Id == 5644, "sortOrder respected across folder and level");
        Assert(levels[0].DownloadUri == null, "non-TUF download host stripped");
        Assert(levels[1].DownloadUri != null, "TUF CDN download kept");
        Assert(levels[1].Creator == "hotduck", "charter credit preferred over vfxer");
        Assert(levels[0].Creator == "kernby", "non-charter credit used as fallback");
        Assert(levels[1].Difficulty == "G1" && levels[1].DifficultyColor == "#FF0000", "diffId resolved via dictionary");
        Assert(levels[1].DifficultyRank == 21, "difficulty rank read from dictionary");
        Assert(levels[0].Clears == 14, "clears read");
        Assert(levels[0].Likes == 0, "absent likes default to zero");
        IReadOnlyList<TufPackItem> items = TufPackApiClient.ParsePackItems(bytes, difficulties);
        Assert(items.Count == 2, "tree keeps root order without the duplicate");
        Assert(!items[0].IsFolder && items[0].Level!.Id == 5358, "root level first by sortOrder");
        TufPackItem folder = items[1];
        Assert(folder.IsFolder && folder.Name == "Chapter 2", "folder node preserved with name");
        Assert(folder.Children.Count == 1 && folder.Children[0].Level!.Id == 5644, "folder children preserved");
        Assert(folder.LevelCount == 1, "folder level count is recursive");
    }
    public static void TestPackListToleratesNullAndScalarNodes() {
        const string json = """
        {
          "packs": [
            {
              "id": "qvfYqAyj", "name": "Ownerless", "packOwner": null,
              "packItems": [
                { "levelId": 1, "referencedLevel": null },
                { "levelId": 2, "referencedLevel": "gone" },
                null,
                { "levelId": 3, "referencedLevel": { "id": 3, "song": "kept" } }
              ]
            },
            null,
            42,
            { "id": "RCAXIAv9", "name": "Scalar owner", "packOwner": "makk", "packItems": null }
          ],
          "total": 4
        }
        """;
        TufPacksPage page = TufPackApiClient.ParsePacks(Encoding.UTF8.GetBytes(json));
        Assert(page.Results.Count == 2, "non-object packs skipped, ownerless pack kept");
        TufPack pack = page.Results[0];
        Assert(pack.Id == "qvfYqAyj" && pack.Owner == "Unknown", "null owner falls back to Unknown");
        Assert(pack.Preview.Count == 1 && pack.Preview[0] == "kept", "null and scalar levels skipped in the preview");
        Assert(pack.FirstLevelId == 3, "first level id read past unusable levels");
        Assert(page.Results[1].Owner == "Unknown", "scalar owner falls back to Unknown");
    }
    public static void TestPackTreeToleratesNullAndScalarNodes() {
        const string json = """
        {
          "items": [
            null,
            "x",
            { "type": "note", "sortOrder": 0, "referencedLevel": null },
            { "type": "folder", "sortOrder": 1, "name": "Empty", "children": null },
            {
              "type": "level", "sortOrder": 2, "levelId": 7,
              "referencedLevel": {
                "id": 7, "song": "kept",
                "levelCredits": [null, "x", { "role": "charter", "creator": null },
                  { "role": "charter", "creator": { "name": "hotduck" } }]
              }
            }
          ]
        }
        """;
        IReadOnlyList<TufPackItem> items = TufPackApiClient.ParsePackItems(
            Encoding.UTF8.GetBytes(json), TufDifficultyDictionary.Empty);
        Assert(items.Count == 2, "only the folder and the level survive");
        Assert(items[0].IsFolder && items[0].Children.Count == 0, "null children become an empty folder");
        Assert(items[1].Level!.Id == 7 && items[1].Level!.Creator == "hotduck", "unusable credits skipped");
        foreach(string empty in new[] { """{ "items": null }""", """{ "pack": null }""", """{ "pack": "x" }""" })
            Assert(TufPackApiClient.ParsePackItems(Encoding.UTF8.GetBytes(empty), TufDifficultyDictionary.Empty).Count == 0,
                "no usable items yields an empty tree: " + empty);
        bool malformed = false;
        try { TufPackApiClient.ParsePackItems(Encoding.UTF8.GetBytes("null"), TufDifficultyDictionary.Empty); }
        catch(InvalidDataException) { malformed = true; }
        Assert(malformed, "non-object root is reported as malformed");
        TufDifficultyDictionary difficulties = TufPackApiClient.ParseDifficulties(
            Encoding.UTF8.GetBytes("""[null, "x", { "id": 4, "name": "G1", "color": null, "sortOrder": 21 }]"""));
        Assert(difficulties.Resolve(4).Name == "G1" && difficulties.RankOf(4) == 21, "unusable difficulties skipped");
    }
}
