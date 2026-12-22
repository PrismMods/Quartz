using Newtonsoft.Json.Linq;
using Quartz.Features.KeyViewer.Layout;
using static Asserts;
static class DmGradientSpecTests {
    public static void TestGradientCreateSerializeAndParseRoundTrip() {
        DmGradientSpec created = DmGradientSpec.Create(
            -45f,
            new DmGradientStop("#00FFFF", 1.5f),
            new DmGradientStop("#FF00AA", -0.2f)
        );
        Assert(Math.Abs(created.Angle - 315f) < 0.01f, "negative angle normalizes into [0, 360)");
        Assert(created.Stops.Length == 2, "two stops preserved");
        Assert(created.Stops[0].Color == "#FF00AA" && created.Stops[0].Position == 0f,
            "stops sorted by clamped position");
        Assert(created.Stops[1].Color == "#00FFFF" && created.Stops[1].Position == 1f,
            "second stop clamped to 1");

        JObject json = created.ToJObject();
        Assert(DmGradientSpec.TryParse(json, out DmGradientSpec parsed), "serialized gradient parses cleanly");
        Assert(Math.Abs(parsed.Angle - 315f) < 0.01f, "angle survives JSON round-trip");
        Assert(parsed.Stops.Length == 2 && parsed.Stops[0].Color == "#FF00AA" && parsed.Stops[1].Color == "#00FFFF",
            "stops survive JSON round-trip");

        Assert(!DmGradientSpec.TryParse(new JObject { ["angle"] = 90, ["stops"] = new JArray() }, out _),
            "empty stops rejected");
        Assert(!DmGradientSpec.TryParse(new JObject {
            ["angle"] = 90,
            ["stops"] = new JArray { new JObject { ["color"] = "#FFF", ["pos"] = 0 } },
        }, out _), "single-stop gradient rejected");
    }

    public static void TestGradientImmutableUpdatesPreserveMiddleStops() {
        DmGradientSpec threeStop = DmGradientSpec.Create(
            90f,
            new DmGradientStop("#FF0000", 0f),
            new DmGradientStop("#00FF00", 0.5f),
            new DmGradientStop("#0000FF", 1f)
        );
        DmGradientSpec updated = threeStop
            .WithStopColor(0, "#112233")
            .WithStopColor(threeStop.Stops.Length - 1, "#445566")
            .WithAngle(450f);

        Assert(Math.Abs(updated.Angle - 90f) < 0.01f, "angle wraps modulo 360");
        Assert(updated.Stops.Length == 3, "middle stop count preserved");
        Assert(updated.Stops[0].Color == "#112233", "start stop updated");
        Assert(updated.Stops[1].Color == "#00FF00" && Math.Abs(updated.Stops[1].Position - 0.5f) < 0.001f,
            "middle stop untouched");
        Assert(updated.Stops[2].Color == "#445566", "end stop updated");
        Assert(threeStop.Stops[0].Color == "#FF0000", "original gradient remains immutable");
    }

    public static void TestElementGradientsSurviveRoundTripAndStyleCopy() {
        KvDocument doc = KvDocument.Empty();
        string tab = doc.SelectedTab;
        KvElement source = KvElement.Wrap([], KvElementKind.Key, "Z");
        KvElement target = KvElement.Wrap([], KvElementKind.Key, "X");
        source.Raw["backgroundGradient"] = DmGradientSpec.Create(
            135f,
            new DmGradientStop("rgba(0, 255, 255, 0.8)", 0f),
            new DmGradientStop("rgba(0, 64, 255, 0.9)", 1f)
        ).ToJObject();
        source.Raw["borderGradient"] = DmGradientSpec.Create(
            45f,
            new DmGradientStop("#FFFFFF", 0f),
            new DmGradientStop("#00FFFF", 1f)
        ).ToJObject();
        source.Raw["fontGradient"] = DmGradientSpec.Create(
            180f,
            new DmGradientStop("#FFFFFF", 0f),
            new DmGradientStop("#88EEFF", 1f)
        ).ToJObject();
        doc.Add(tab, source);
        doc.Add(tab, target);

        JObject copiedStyle = source.CopyStyle();
        target.PasteStyle(copiedStyle);

        KvDocument parsed = KvDocument.Parse(doc.ToJson());
        List<KvElement> keys = parsed.Elements(tab, KvElementKind.Key);
        Assert(keys.Count == 2, "both keys round-tripped");
        Assert(DmGradientSpec.TryParse(keys[1].Raw["backgroundGradient"], out DmGradientSpec bg)
            && Math.Abs(bg.Angle - 135f) < 0.01f, "backgroundGradient copied and round-tripped");
        Assert(DmGradientSpec.TryParse(keys[1].Raw["borderGradient"], out DmGradientSpec border)
            && Math.Abs(border.Angle - 45f) < 0.01f, "borderGradient copied and round-tripped");
        Assert(DmGradientSpec.TryParse(keys[1].Raw["fontGradient"], out DmGradientSpec font)
            && Math.Abs(font.Angle - 180f) < 0.01f, "fontGradient copied and round-tripped");
    }
}
