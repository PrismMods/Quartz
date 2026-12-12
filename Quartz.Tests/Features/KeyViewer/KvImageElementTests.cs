using Newtonsoft.Json.Linq;
using Quartz.Features.KeyViewer.Layout;
using static Asserts;
static class KvImageElementTests {
    // Minimal 1x1 transparent PNG so KvImageSafety.TryIdentify accepts it without external fixtures.
    private static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII="
    );

    public static void TestStandaloneImageRoundTripAndTabs() {
        KvDocument empty = KvDocument.Empty();
        JObject emptyJson = JObject.Parse(empty.ToJson());
        Assert(emptyJson["quartzImagePositions"] == null, "empty document omits quartzImagePositions");

        KvDocument doc = KvDocument.Empty();
        string tab = doc.SelectedTab;
        KvElement key = KvElement.Wrap([], KvElementKind.Key, "Z");
        key.Z = 0;
        doc.Add(tab, key);

        KvElement img = KvElement.Wrap(new JObject {
            ["dx"] = 15f,
            ["dy"] = 25f,
            ["width"] = 180f,
            ["height"] = 90f,
            ["inactiveImage"] = "https://example.com/banner.png",
            ["imageFit"] = "contain",
            ["imageOpacity"] = 75,
            ["borderRadius"] = 12f,
            ["borderWidth"] = 2f,
        }, KvElementKind.Image);
        img.Z = 1;
        doc.Add(tab, img);

        KvDocument parsed = KvDocument.Parse(doc.ToJson());
        List<KvElement> images = parsed.Elements(tab, KvElementKind.Image);
        Assert(images.Count == 1, "standalone image survives ToJson/Parse round-trip");
        Assert(images[0].X == 15f && images[0].Y == 25f, "image position preserved");
        Assert(images[0].W == 180f && images[0].H == 90f, "image size preserved");
        Assert(images[0].Raw["inactiveImage"]?.ToString() == "https://example.com/banner.png", "image source preserved");
        Assert(images[0].Raw["imageFit"]?.ToString() == "contain", "image fit preserved");
        Assert(images[0].Raw["imageOpacity"]?.Value<int>() == 75, "image opacity preserved");
        Assert(parsed.AllElements(tab).Count == 2 && parsed.AllElements(tab)[1].Kind == KvElementKind.Image,
            "standalone image participates in AllElements z-order");

        string dup = parsed.DuplicateTab(tab);
        Assert(dup != null && parsed.Elements(dup, KvElementKind.Image).Count == 1,
            "DuplicateTab copies standalone images");
    }

    public static void TestStandaloneImageDmNoteShapingAndGaps() {
        KvDocument doc = KvDocument.Empty();
        string tab = doc.SelectedTab;
        doc.Add(tab, KvElement.Wrap([], KvElementKind.Key, "Z"));
        KvElement img = KvElement.Wrap(new JObject {
            ["inactiveImage"] = "https://example.com/sticker.png",
        }, KvElementKind.Image);
        doc.Add(tab, img);

        JObject root = JObject.Parse(doc.ToJson());
        List<string> gaps = KvExportShaping.DetectDmNoteGaps(root);
        Assert(gaps.Count == 1 && gaps[0] == KvExportShaping.GapImages,
            "DM Note gap scan reports standalone images, got: " + string.Join(", ", gaps));

        KvExportShaping.KeepOnlyTab(root, tab);
        Assert(root["quartzImagePositions"]?[tab] is JArray kept && kept.Count == 1,
            "KeepOnlyTab keeps active tab standalone images for .qkv");

        KvExportShaping.Shape(root, KvExportFormat.DmNote);
        Assert(root["quartzImagePositions"] == null,
            "DM Note export strips quartzImagePositions cleanly");
    }

    public static void TestStandaloneImageLocalEmbeddingAndMerge() {
        string tempPath = Path.Combine(Path.GetTempPath(), "quartz-kv-img-" + Guid.NewGuid().ToString("N") + ".png");
        try {
            File.WriteAllBytes(tempPath, TinyPng);
            KvDocument doc = KvDocument.Empty();
            string tab = doc.SelectedTab;
            KvElement img = KvElement.Wrap(new JObject {
                ["inactiveImage"] = tempPath,
            }, KvElementKind.Image);
            doc.Add(tab, img);

            JObject root = JObject.Parse(doc.ToJson());
            KvExportEmbedding.EmbedLocalImages(root);
            string embeddedRef = root["quartzImagePositions"]?[tab]?[0]?["inactiveImage"]?.ToString() ?? "";
            Assert(embeddedRef.StartsWith(KvDocument.DmLocalImagePrefix, StringComparison.OrdinalIgnoreCase),
                "standalone image local path is embedded into embeddedLocalImages");
            Assert(root["embeddedLocalImages"] is JArray arr && arr.Count == 1,
                "embeddedLocalImages stores the standalone image payload");

            KvDocument exported = KvDocument.Parse(root.ToString());
            KvDocument dest = KvDocument.Empty();
            string addedTab = dest.MergeFrom(exported, out IReadOnlyList<KvEmbeddedImageWarning> warnings);
            Assert(addedTab != null && warnings.Count == 0, "MergeFrom imports standalone embedded image without warnings");
            string mergedRef = dest.Elements(addedTab, KvElementKind.Image)[0].Raw["inactiveImage"]?.ToString() ?? "";
            Assert(dest.TryEmbeddedImage(mergedRef, out string b64, out _) && !string.IsNullOrEmpty(b64),
                "merged standalone image resolves its embedded payload in the destination document");
        } finally {
            if(File.Exists(tempPath)) File.Delete(tempPath);
        }
    }
}
