using Newtonsoft.Json.Linq;
using Quartz.IO;
namespace Quartz.UI.Tour;
public static class TourProgress {
    public const string Key = "TourDone";
    public const string SeenKey = "TourSeen";
    public const string TipsKey = "PageTips";
    public static bool ShouldAutoStart(bool firstRun, bool done) => firstRun && !done;
    public static bool ShouldAutoStartPage(bool registered, bool seen, bool tipsOn, bool tourRunning, bool basicsPending) =>
        registered && !seen && tipsOn && !tourRunning && !basicsPending;
    public static void Write(JObject settings, bool done) {
        if(settings != null) settings[Key] = done;
    }
    public static bool Read(JToken settings) => IOUtils.Read(settings, Key, false);
    public static JArray WriteSeen(IEnumerable<string> seen) {
        JArray list = [];
        foreach(string id in seen ?? [])
            if(!string.IsNullOrEmpty(id)) list.Add(id);
        return list;
    }
    public static HashSet<string> ReadSeen(JToken settings) {
        HashSet<string> seen = new(StringComparer.Ordinal);
        if((settings as JObject)?[SeenKey] is not JArray list) return seen;
        foreach(JToken item in list)
            if(item.Type == JTokenType.String && !string.IsNullOrEmpty((string)item)) seen.Add((string)item);
        return seen;
    }
    public static bool ReadTips(JToken settings) => IOUtils.Read(settings, TipsKey, true);
}
