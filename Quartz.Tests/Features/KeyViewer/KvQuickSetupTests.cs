using Newtonsoft.Json.Linq;
using Quartz.Features.KeyViewer;
using Quartz.Features.KeyViewer.Layout;
using static Asserts;
static class KvQuickSetupTests {
    const string Legacy = """
        {"selectedKeyType":"t",
         "customTabs":[{"id":"t","name":"Main"}],
         "keys":{"t":["Z","X","C","V"]},
         "keyPositions":{"t":[
           {"dx":0,"dy":0,"width":60,"height":60,"count":11,"noteColor":"#FFF","noteOpacity":80,"borderWidth":3},
           {"dx":65,"dy":0,"width":60,"height":60,"count":22,"noteColor":"#FFF","noteOpacity":80,"borderWidth":3},
           {"dx":0,"dy":65,"width":60,"height":60,"count":33,"noteColor":"#FFF","noteOpacity":80,"borderWidth":3},
           {"dx":65,"dy":65,"width":60,"height":60,"count":44,"noteColor":"#FFF","noteOpacity":80,"borderWidth":3}]}}
        """;
    const string Two = """
        {"selectedKeyType":"t",
         "customTabs":[{"id":"t","name":"Main"}],
         "keys":{"t":["A","B"]},
         "keyPositions":{"t":[
           {"dx":0,"dy":0,"width":60,"height":60,"count":0,"noteColor":"#FFF","noteOpacity":80},
           {"dx":65,"dy":0,"width":60,"height":60,"count":0,"noteColor":"#FFF","noteOpacity":80}]}}
        """;
    static List<KvElement> Keys(KvDocument doc) => KvArrange.ReadingOrder([.. doc.Elements("t", KvElementKind.Key)]);
    public static void TestOldLayoutsLoadUnchanged() {
        KvDocument doc = KvDocument.Parse(Legacy);
        string before = doc.ToJson();
        Assert(KvQuickSetup.IsCustomized(doc, "t"), "a layout Quick Setup never made counts as customized, so regenerating warns");
        Assert(KvQuickSetup.StyleOf(doc, "t") == KvQuickSetup.NoStyle, "an old layout has no Quick Setup style");
        Assert(KvQuickSetup.Theme(doc) == null && KvQuickSetup.Gap(doc) == null, "reading the record does not invent one");
        Assert(KvQuickSetup.OutlineOn(doc, "t") && KvQuickSetup.GapOf(doc, "t") == 5f, "outline and gap are read from the layout itself");
        Assert(doc.ToJson() == before, "only reading leaves the saved layout byte-for-byte the same");
        Assert(KvDocument.Parse(before).ToJson() == before, "the old file round-trips unchanged");
    }
    public static void TestStampDetectsEditorChanges() {
        KvDocument doc = KvDocument.Parse(Legacy);
        KvQuickSetup.Stamp(doc, "t", 4);
        Assert(!KvQuickSetup.IsCustomized(doc, "t") && KvQuickSetup.StyleOf(doc, "t") == 4, "a stamped layout is Quick Setup's own");
        Keys(doc)[0].Count = 999;
        Assert(!KvQuickSetup.IsCustomized(doc, "t"), "pressing keys does not make a layout custom");
        Keys(doc)[0].X = 3f;
        Assert(KvQuickSetup.IsCustomized(doc, "t") && KvQuickSetup.StyleOf(doc, "t") == KvQuickSetup.NoStyle, "moving a key in the editor marks it custom");
        KvQuickSetup.RestampAfter(doc, "t", false);
        Assert(KvQuickSetup.IsCustomized(doc, "t"), "a custom layout stays custom after a quick style edit");
        KvDocument again = KvDocument.Parse(doc.ToJson());
        Assert(KvQuickSetup.IsCustomized(again, "t"), "the stamp survives save and load");
    }
    public static void TestCarryByOrderKeepsCounts() {
        KvDocument doc = KvDocument.Parse(Legacy);
        List<KvElement> before = [.. doc.Elements("t", KvElementKind.Key)];
        KvDocument fresh = KvDocument.Parse(Two);
        List<KvElement> after = [.. fresh.Elements("t", KvElementKind.Key)];
        KvQuickSetup.CarryOver(doc, before, after, true);
        List<KvElement> moved = KvArrange.ReadingOrder(after);
        Assert(moved[0].GlobalKey == "Z" && moved[1].GlobalKey == "X", "bindings follow reading order");
        Assert(moved[0].Count == 11 && moved[1].Count == 22, "counts follow their keys");
        Assert(KvQuickSetup.Stashed(doc, "C") == 33 && KvQuickSetup.Stashed(doc, "V") == 44, "keys that no longer fit keep their counts aside");
    }
    public static void TestStashRestoresCountsOnRebind() {
        KvDocument doc = KvDocument.Parse(Legacy);
        KvQuickSetup.CarryOver(doc, [.. doc.Elements("t", KvElementKind.Key)], [], true);
        Assert(KvQuickSetup.Stashed(doc, "Z") == 11, "removing every key stashes every count");
        KvDocument fresh = KvDocument.Parse(Two);
        List<KvElement> after = Keys(fresh);
        after[0].GlobalKey = "Z";
        after[1].GlobalKey = "Q";
        KvQuickSetup.CarryOver(doc, [], after, false);
        Assert(after[0].Count == 11 && after[1].Count == 0, "a key bound again gets its old count back");
        Assert(KvQuickSetup.Stashed(doc, "Z") == 0 && KvQuickSetup.Stashed(doc, "V") == 44, "only the restored count leaves the stash");
        KvDocument reloaded = KvDocument.Parse(doc.ToJson());
        Assert(KvQuickSetup.Stashed(reloaded, "V") == 44, "the stash is saved with the layout");
    }
    public static void TestCarryByKeyMatchesBindings() {
        KvDocument doc = KvDocument.Parse(Legacy);
        KvDocument fresh = KvDocument.Parse(Two);
        List<KvElement> after = Keys(fresh);
        after[0].GlobalKey = "V";
        after[1].GlobalKey = "Z";
        KvQuickSetup.CarryOver(doc, [.. doc.Elements("t", KvElementKind.Key)], after, false);
        Assert(after[0].Count == 44 && after[1].Count == 11, "counts match by key, not by place");
        Assert(KvQuickSetup.Stashed(doc, "X") == 22 && KvQuickSetup.Stashed(doc, "Z") == 0, "only unmatched keys are stashed");
    }
    public static void TestThemeRoundTripsThroughJson() {
        KvDocument doc = KvDocument.Parse(Legacy);
        KvQuickTheme purple = KvQuickTheme.Find("purple");
        Assert(purple.Id == "purple", "the purple look exists");
        Assert(KvQuickTheme.Find("nope") == null && KvQuickTheme.Find(KvQuickTheme.QuartzId) != null, "unknown themes are not found, the stock one is");
        KvQuickSetup.ApplyTheme(doc, "t", purple, false);
        KvQuickSetup.RememberTheme(doc, purple.Id);
        KvDocument back = KvDocument.Parse(doc.ToJson());
        List<KvElement> keys = Keys(back);
        foreach(KvElement el in keys) {
            Assert(el.Raw["backgroundColor"]!.ToString() == purple.Bg, "every key gets the background");
            Assert(el.Raw["borderColor"]!.ToString() == purple.Border, "every key gets the outline color");
            Assert(el.Raw["noteOpacity"]!.ToObject<int>() == 100, "rain is fully opaque");
        }
        Assert(keys[0].Raw["noteColor"]!.ToString() == purple.Note && keys[2].Raw["noteColor"]!.ToString() == purple.Note2, "the top row rains in the first color");
        Assert(keys[1].Count == 22, "a theme never touches counts");
        Assert(KvQuickSetup.Theme(back) == "purple", "the chosen theme is remembered");
        Assert(KvQuickSetup.Theme(KvDocument.Parse(back.ToJson())) == "purple", "and survives a second round trip");
    }
    public static void TestOutlineStatsAndGap() {
        KvDocument doc = KvDocument.Parse(Legacy);
        KvQuickSetup.SetOutline(doc, "t", false);
        Assert(!KvQuickSetup.OutlineOn(KvDocument.Parse(doc.ToJson()), "t"), "outline off is saved");
        KvQuickSetup.SetOutline(doc, "t", true);
        Assert(KvQuickSetup.OutlineOn(doc, "t"), "outline comes back");
        KvQuickSetup.SetGap(doc, "t", 15f);
        List<KvElement> keys = Keys(doc);
        Assert(keys[1].X == 75f && keys[2].Y == 75f && keys[3].X == 75f && keys[3].Y == 75f, "a wider gap pushes later keys out");
        Assert(keys[0].W == 60f && keys[3].W == 60f, "keys keep their size");
        Assert(KvQuickSetup.GapOf(doc, "t") == 15f, "the new gap reads back");
        Assert(!KvQuickSetup.HasStat(doc, "t", "kps"), "a layout without a KPS box says so");
    }
    public static void TestPageViewPersists() {
        Assert(KvPageView.Read(new JObject()) == KvPageView.Quick, "old settings open on Quick Setup");
        Assert(KvPageView.Read(null!) == KvPageView.Quick, "no settings opens on Quick Setup");
        Assert(KvPageView.Normalize(" ADVANCED ") == KvPageView.Advanced, "the saved value is read loosely");
        Assert(KvPageView.Normalize("garbage") == KvPageView.Quick, "an unknown view falls back to Quick Setup");
        JObject saved = [];
        KvPageView.Write(saved, KvPageView.Advanced);
        Assert(KvPageView.Read(JObject.Parse(saved.ToString())) == KvPageView.Advanced, "the advanced view is remembered");
    }
    public static void TestRowsGroupReadingOrder() {
        KvDocument doc = KvDocument.Parse(Legacy);
        List<List<KvElement>> rows = KvArrange.Rows([.. doc.Elements("t", KvElementKind.Key)]);
        Assert(rows.Count == 2 && rows[0].Count == 2 && rows[1].Count == 2, "two rows of two");
        List<KvElement> order = KvQuickSetup.BindOrder(doc, "t", null!);
        Assert(order.Count == 4 && order[0].GlobalKey == "Z" && order[3].GlobalKey == "V", "binding goes left to right, top to bottom");
    }
    const string Ghosts = """
        {"selectedKeyType":"t",
         "customTabs":[{"id":"t","name":"Main"}],
         "keys":{"t":["Z","","X","C"]},
         "keyPositions":{"t":[
           {"dx":0,"dy":0,"width":60,"height":60,"count":0},
           {"dx":65,"dy":0,"width":60,"height":60,"count":0},
           {"dx":130,"dy":0,"width":60,"height":60,"count":0,"hidden":true},
           {"dx":195,"dy":0,"width":60,"height":60,"count":0}]},
         "statPositions":{"t":[{"statType":"kps","dx":0,"dy":100,"width":100,"height":30,"count":0}]}}
        """;
    public static void TestBoundKeyCountSkipsGhosts() {
        KvDocument doc = KvDocument.Parse(Ghosts);
        Assert(KvQuickSetup.BoundKeyCount(doc, "t") == 2, "unbound, hidden and stat elements are not counted");
        Assert(KvQuickSetup.BoundKeyCount(doc, "t", el => el.GlobalKey != "C") == 1, "the caller decides what counts as bound");
        Assert(KvQuickSetup.BoundKeyCount(doc, "missing") == 0 && KvQuickSetup.BoundKeyCount(null!, "t") == 0, "a missing tab has no keys");
    }
    public static void TestFromBaseBuildsReadableTheme() {
        UnityEngine.Color teal = new(0.2f, 0.6f, 0.8f, 1f);
        KvQuickTheme theme = KvQuickTheme.FromBase(teal);
        Assert(theme.Id == KvQuickTheme.CustomId, "a base color makes a custom theme");
        Assert(theme.Border == "rgba(51, 153, 204, 1)" && theme.Note == "#3399CC", "the outline and first rain row are the base color");
        Assert(theme.Bg == "rgba(51, 153, 204, 0.196)", "the box is the base color, faint");
        Assert(theme.BgPressed == "rgba(255, 255, 255, 1)" && theme.FontPressed == "rgba(0, 0, 0, 1)", "pressed text is dark on the light pressed box");
        KvQuickTheme edited = theme.With("font", "#FF00FF");
        Assert(edited.Font == "#FF00FF" && edited.Border == theme.Border, "one field changes, the rest stay");
        KvDocument doc = KvDocument.Parse(Legacy);
        KvQuickSetup.RememberCustom(doc, edited, "#3399CC");
        KvDocument back = KvDocument.Parse(doc.ToJson());
        Assert(KvQuickSetup.Theme(back) == KvQuickTheme.CustomId && KvQuickSetup.BaseColor(back) == "#3399CC", "the custom theme and base are saved");
        Assert(KvQuickSetup.ActiveTheme(back)!.Font == "#FF00FF", "the saved custom colors come back");
        Assert(back.Root[KvQuickSetup.RecordKey]!["custom"] != null && back.Root["custom"] == null, "custom colors live inside the Quick Setup record");
    }
    public static void TestStockPickNeverOverwritesCustomLayout() {
        KvDocument doc = KvDocument.Parse(Legacy);
        List<string> generated = [];
        string tab = KvQuickSetup.PickLayout(doc, "10 Keys", t => {
            generated.Add(t);
            doc.Add(t, KvElement.Wrap(new JObject { ["dx"] = 0, ["dy"] = 0 }, KvElementKind.Key, "A"));
        });
        Assert(tab != "t" && generated.Count == 1 && generated[0] == tab, "a customized layout gets a new tab instead");
        Assert(doc.SelectedTab == tab && doc.TabName(tab) == "10 Keys", "the new layout is selected and named");
        Assert(Keys(doc).Count == 4 && Keys(doc)[0].GlobalKey == "Z" && Keys(doc)[3].Count == 44, "the old layout is left intact");
        KvQuickSetup.Stamp(doc, tab, 0);
        string again = KvQuickSetup.PickLayout(doc, "10 Keys", _ => { });
        Assert(again == tab && doc.CustomTabCount == 2, "an untouched Quick Setup layout is regenerated in place");
    }
}
