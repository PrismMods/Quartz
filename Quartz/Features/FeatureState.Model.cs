using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace Quartz.Features;
public sealed partial class FeatureState {
    public readonly Dictionary<string, bool> Features = new(StringComparer.Ordinal);
    public readonly Dictionary<string, bool> Active = new(StringComparer.Ordinal);
    public readonly Dictionary<string, bool> Categories = new(StringComparer.Ordinal);
    // Opt-in features switched off on a brand-new install. Pinned in the first Features.json rather than
    // FeatureDefaults: existing installs omit untouched ids, so changing defaults would flip them off too.
    public static readonly string[] FreshOff = [
        "restriction",
        "deathlimit",
        "keylimiter",
        "chatterblocker",
        "countdown",
        "effectremover",
        "hidejudgements",
        "planetcolors",
        "ottoicon",
        "visualtweaks",
        "calibration",
        "mainmenu",
    ];
    public static FeatureState CreateFresh() {
        FeatureState state = new();
        foreach(string id in FreshOff) state.Features[id] = false;
        return state;
    }
    // Loaded / visible in the sidebar (controlled from the Features tab).
    // A feature added after this file was written gets its fresh-install default.
    public bool IsEnabled(string id) =>
        Features.TryGetValue(id, out bool enabled) ? enabled : FeatureDefaults.FreshDefault(id);
    // Active / running inside its own tab (controlled by the feature page's top switch).
    // Absent defaults to true so loaded features run unless explicitly switched off in their tab.
    public bool IsActive(string id) =>
        IsEnabled(id) && (!Active.TryGetValue(id, out bool active) || active);
    public void SetEnabled(string id, bool enabled) {
        Features[id] = enabled;
        Active.Remove(id);
    }
    public bool SetActive(string id, bool active) {
        if(!IsEnabled(id)) return false;
        if(active) Active.Remove(id);
        else Active[id] = false;
        return true;
    }
    public static FeatureState Parse(string json) {
        FeatureState state = new();
        JObject root = JObject.Parse(json);
        Read(root["features"] as JObject, state.Features);
        Read(root["active"] as JObject, state.Active);
        Read(root["categories"] as JObject, state.Categories);
        return state;
    }
    private static void Read(JObject source, Dictionary<string, bool> into) {
        if(source == null) return;
        foreach(JProperty prop in source.Properties())
            if(prop.Value is { Type: JTokenType.Boolean } flag) into[prop.Name] = (bool)flag;
    }
    public string ToJson() => new JObject {
        ["features"] = Write(Features),
        ["active"] = Write(Active),
        ["categories"] = Write(Categories),
    }.ToString(Formatting.Indented);
    private static JObject Write(Dictionary<string, bool> source) {
        JObject into = new();
        foreach(var kvp in source) into[kvp.Key] = kvp.Value;
        return into;
    }
}
