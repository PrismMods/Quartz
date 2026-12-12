using System.Text;
using Newtonsoft.Json.Linq;
using Quartz.Features.Tuf;
using static Asserts;
static class TufLevelParseTests {
    private static byte[] Utf8(string json) => Encoding.UTF8.GetBytes(json);
    public static void TestLevelListParsing() {
        TufPage page = TufApiClient.Parse(Utf8("""
        {
          "results": [
            {
              "id": 5358, "song": "REBIRTH", "artist": "Silentroom", "clears": 14, "likes": 2,
              "difficulty": { "name": "G9", "color": "#00BBFF" },
              "dlLink": "https://evil.example.com/zip",
              "levelCredits": [{ "role": "charter", "creator": { "name": "hotduck" } }]
            },
            { "id": 0, "song": "rejected" }
          ],
          "hasMore": true
        }
        """));
        Assert(page.HasMore, "hasMore read");
        Assert(page.Results.Count == 1 && page.ConsumedCount == 2, "invalid level skipped but still consumed");
        TufLevel level = page.Results[0];
        Assert(level.Id == 5358 && level.Song == "REBIRTH" && level.Creator == "hotduck", "level fields read");
        Assert(level.Difficulty == "G9" && level.DifficultyColor == "#00BBFF", "difficulty read");
        Assert(level.Clears == 14 && level.Likes == 2, "counts read");
        Assert(level.DownloadUri == null, "non-TUF download host stripped");
    }
    public static void TestLevelListToleratesNullAndScalarNodes() {
        TufPage page = TufApiClient.Parse(Utf8("""
        {
          "results": [
            null,
            42,
            "x",
            { "id": 1, "song": "null difficulty", "difficulty": null, "levelCredits": null },
            { "id": 2, "song": "scalar difficulty", "difficulty": "G9", "levelCredits": [null, { "creator": null }] }
          ]
        }
        """));
        Assert(page.Results.Count == 2, "non-object levels skipped");
        Assert(page.ConsumedCount == 5, "skipped levels still advance paging");
        Assert(page.Results.All(l => l.Difficulty == "Unranked"), "unusable difficulty falls back to Unranked");
        Assert(page.Results.All(l => l.Creator == "Unknown creator"), "unusable credits fall back to Unknown creator");
    }
    public static void TestSingleLevelToleratesNullAndScalarNodes() {
        TufLevel level = TufApiClient.ParseLevel(Utf8("""{ "level": { "id": 7, "song": "kept", "difficulty": null } }"""));
        Assert(level != null && level.Id == 7 && level.Difficulty == "Unranked", "null difficulty tolerated");
        Assert(TufApiClient.ParseLevel(Utf8("""{ "id": 8, "difficulty": 3 }""")).Id == 8, "unwrapped level tolerated");
        Assert(TufApiClient.ParseLevel(Utf8("""{ "level": null }""")) == null, "null level yields nothing");
        Assert(TufApiClient.ParseLevel(Utf8("""{ "level": "x" }""")) == null, "scalar level yields nothing");
    }
    public static void TestCreditsSkipUnusableEntries() {
        static string Extract(string credits) =>
            TufCredits.Extract(JObject.Parse("{ \"levelCredits\": " + credits + " }"));
        Assert(Extract("null") == null, "null credits");
        Assert(Extract("[null, 1, \"x\"]") == null, "scalar credits");
        Assert(Extract("[{ \"role\": \"charter\", \"creator\": null }, { \"role\": \"charter\", \"creator\": \"x\" }]") == null,
            "credits without a creator object");
        Assert(Extract("[{ \"role\": \"charter\", \"creator\": null }, { \"role\": \"vfxer\", \"creator\": { \"name\": \"kernby\" } }]") == "kernby",
            "a usable credit survives an unusable one");
    }
}
