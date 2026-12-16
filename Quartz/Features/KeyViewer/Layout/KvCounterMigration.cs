using Newtonsoft.Json.Linq;
namespace Quartz.Features.KeyViewer.Layout;
internal static class KvCounterMigration {
    internal const string VersionKey = "quartzLayoutVersion";
    internal const int Version = 2;
    internal const string EdgeSpacing = "edgeSpacing";
    private const string LegacyGap = "gap";
    private static readonly string[] Tables = ["keyPositions", "statPositions"];
    internal static void Stamp(JObject root) {
        if(root != null) root[VersionKey] = Version;
    }
    internal static bool Run(JObject root) {
        if(root == null || root[VersionKey] is JValue { Type: JTokenType.Integer } v && v.ToObject<int>() >= Version) return false;
        foreach(string table in Tables) {
            if(root[table] is not JObject byTab) continue;
            foreach(JProperty tab in byTab.Properties()) {
                if(tab.Value is not JArray arr) continue;
                foreach(JToken entry in arr)
                    if(entry is JObject outer) Element(outer["position"] as JObject ?? outer);
            }
        }
        Stamp(root);
        return true;
    }
    private static void Element(JObject el) {
        JObject counter = el["counter"] as JObject;
        if(counter?[LegacyGap] is JValue gap) {
            if(counter[EdgeSpacing] == null) counter[EdgeSpacing] = gap.DeepClone();
            counter.Remove(LegacyGap);
        }
        bool labelOff = el["quartzLabelEnabled"] is JValue { Type: JTokenType.Boolean } label && !label.ToObject<bool>();
        if(!labelOff) return;
        if(counter?["enabled"] is JValue { Type: JTokenType.Boolean } on && !on.ToObject<bool>()) return;
        if(string.Equals(counter?["placement"]?.ToString(), "outside", StringComparison.OrdinalIgnoreCase)) return;
        string align = counter?["align"]?.ToString();
        if(!string.IsNullOrEmpty(align) && align != "top" && align != "bottom") return;
        if(counter == null) el["counter"] = counter = new JObject();
        counter["align"] = "center";
    }
    internal static void ToDmNote(JObject root) {
        if(root == null) return;
        root.Remove(VersionKey);
        foreach(string table in Tables) {
            if(root[table] is not JObject byTab) continue;
            foreach(JProperty tab in byTab.Properties()) {
                if(tab.Value is not JArray arr) continue;
                foreach(JToken entry in arr) {
                    if(entry is not JObject outer || (outer["position"] as JObject ?? outer)["counter"] is not JObject counter) continue;
                    if(counter[EdgeSpacing] is JValue spacing) {
                        counter[LegacyGap] = spacing.DeepClone();
                        counter.Remove(EdgeSpacing);
                    }
                    if(counter["align"]?.ToString() == "center") counter["align"] = "top";
                }
            }
        }
    }
}
