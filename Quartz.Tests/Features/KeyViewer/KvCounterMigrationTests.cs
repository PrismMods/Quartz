#nullable disable
using Newtonsoft.Json.Linq;
using Quartz.Features.KeyViewer.Layout;
using static Asserts;
static class KvCounterMigrationTests {
    private static JObject Doc(string elements) => JObject.Parse("{\"keys\":{\"t\":[]},\"keyPositions\":{\"t\":[" + elements + "]}}");
    private static JObject El(JObject root, int i = 0) => (JObject)root["keyPositions"]["t"][i];
    public static void TestGapBecomesEdgeSpacing() {
        JObject root = Doc("{\"counter\":{\"gap\":9,\"align\":\"left\"}}");
        Assert(KvCounterMigration.Run(root), "old layout migrates");
        Assert(El(root)["counter"]["edgeSpacing"].ToObject<int>() == 9 && El(root)["counter"]["gap"] == null, "gap moves to edgeSpacing");
        Assert(El(root)["counter"]["align"].ToString() == "left", "explicit left stays left");
        Assert(!KvCounterMigration.Run(root), "migration runs once");
    }
    public static void TestLabelOffTopBecomesCenter() {
        JObject root = Doc("{\"quartzLabelEnabled\":false},{\"quartzLabelEnabled\":false,\"counter\":{\"align\":\"right\"}},{\"quartzLabelEnabled\":false,\"counter\":{\"placement\":\"outside\"}}");
        KvCounterMigration.Run(root);
        Assert(El(root, 0)["counter"]["align"].ToString() == "center", "label-off default counter keeps its centered look");
        Assert(El(root, 1)["counter"]["align"].ToString() == "right", "label-off right counter stays right");
        Assert(El(root, 2)["counter"]["align"] == null, "outside counter untouched");
    }
    public static void TestDmNoteExportRestoresGap() {
        JObject root = Doc("{\"counter\":{\"edgeSpacing\":4,\"align\":\"center\"}}");
        KvCounterMigration.Stamp(root);
        KvCounterMigration.ToDmNote(root);
        Assert(El(root)["counter"]["gap"].ToObject<int>() == 4 && El(root)["counter"]["align"].ToString() == "top"
            && root[KvCounterMigration.VersionKey] == null, "DM Note export writes gap back");
    }
}
