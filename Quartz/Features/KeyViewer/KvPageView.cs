using Newtonsoft.Json.Linq;
namespace Quartz.Features.KeyViewer;
internal static class KvPageView {
    internal const string Key = "PageView";
    internal const string Quick = "quick";
    internal const string Advanced = "advanced";
    internal static string Normalize(string view) =>
        string.Equals(view?.Trim(), Advanced, StringComparison.OrdinalIgnoreCase) ? Advanced : Quick;
    internal static string Read(JToken settings) =>
        Normalize(settings is JObject o && o[Key] is JValue { Type: JTokenType.String } v ? v.ToString() : null);
    internal static void Write(JObject settings, string view) {
        if(settings != null) settings[Key] = Normalize(view);
    }
}
