using Newtonsoft.Json.Linq;
using Quartz.IO;
namespace Quartz.UI.Tour;
public static class TourProgress {
    public const string Key = "TourDone";
    public static bool ShouldAutoStart(bool firstRun, bool done) => firstRun && !done;
    public static void Write(JObject settings, bool done) {
        if(settings != null) settings[Key] = done;
    }
    public static bool Read(JToken settings) => IOUtils.Read(settings, Key, false);
}
