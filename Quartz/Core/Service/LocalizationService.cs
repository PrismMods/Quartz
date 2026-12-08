using Quartz.Async;
using Quartz.Compat;
using Quartz.Compat.Interface;
using Quartz.IO;
using Quartz.Localization;
using UnityEngine;
namespace Quartz.Core.Service;
public sealed class LocalizationService(
    string langPath,
    SettingsFile<CoreSettings> configFile,
    QuartzLogger logger
) : IRuntimeService {
    public Translator Translator { get; } = new();
    private SystemLanguage detected = SystemLanguage.Unknown;
    private int aprilOverridesStarted;
    public void Initialize() {
        Translator.SetLog(logger.Msg);
        Translator.SetDispatcher(MainThread.Enqueue);
        Translator.Language = configFile.Data.Language;
        AprilFools.OnDevForcedEnabled += OnAprilFoolsDevForced;
        // Application.systemLanguage is main-thread only; the load below is not.
        if(!configFile.Data.LanguageAutoDetected) detected = GameLanguage.Detect();
        _ = LoadThenUpdate();
    }
    private async Task LoadThenUpdate() {
        try {
            if(AprilFools.Active) await EnsureAprilOverridesLoadedAsync().ConfigureAwait(false);
            await Translator.Load(langPath).ConfigureAwait(false);
            MainThread.Enqueue(() => {
                TryAutoLanguage();
                FinishAutoLanguage();
            });
        } catch(System.Exception e) {
            Diag.Ignore(e);
            logger.Wrn($"[Localization] startup load failed: {e.Message}");
        }
    }
    private void OnAprilFoolsDevForced() {
        _ = LoadAprilOverridesAndRefreshAsync();
    }
    private async Task LoadAprilOverridesAndRefreshAsync() {
        if(await EnsureAprilOverridesLoadedAsync().ConfigureAwait(false))
            MainThread.Enqueue(TextLocalization.RefreshAll);
    }
    private async Task<bool> EnsureAprilOverridesLoadedAsync() {
        if(Interlocked.CompareExchange(ref aprilOverridesStarted, 1, 0) != 0) return false;
        await Task.Run(LoadAprilOverrides).ConfigureAwait(false);
        return true;
    }
    private void TryAutoLanguage() {
        if(configFile.Data.LanguageAutoDetected) return;
        string match = GameLanguage.Match(detected, Translator.GetLanguages());
        if(match == null) return;
        logger.Msg($"[Localization] first launch: game language is {detected}, using '{match}'");
        configFile.Data.Language = match;
        configFile.Data.LanguageAutoDetected = true;
        configFile.RequestSave();
        MainThread.Enqueue(() => {
            Translator.Language = match;
            TextLocalization.RefreshAll();
        });
    }
    // Give up only after a load produced languages, so a failed fetch retries next launch.
    private void FinishAutoLanguage() {
        if(configFile.Data.LanguageAutoDetected) return;
        if(!Translator.GetLanguages().Any(l => l != Translator.FALLBACK_LANGUAGE)) return;
        logger.Msg($"[Localization] first launch: no translation for game language {detected}, keeping '{configFile.Data.Language}'");
        configFile.Data.LanguageAutoDetected = true;
        configFile.RequestSave();
    }
    private void LoadAprilOverrides() {
        try {
            string dir = Path.Combine(langPath, "AprilFools");
            if(!Directory.Exists(dir)) return;
            Dictionary<string, Dictionary<string, string>> result = new(StringComparer.Ordinal);
            foreach(string file in Directory.GetFiles(dir, "*.json")) {
                Newtonsoft.Json.Linq.JObject root = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(file));
                foreach(Newtonsoft.Json.Linq.JProperty language in root.Properties()) {
                    if(language.Value is not Newtonsoft.Json.Linq.JObject block) continue;
                    if(!result.TryGetValue(language.Name, out Dictionary<string, string> merged))
                        result[language.Name] = merged = new(StringComparer.Ordinal);
                    foreach(KeyValuePair<string, Newtonsoft.Json.Linq.JToken> kv in block) {
                        if(kv.Key.StartsWith("0", StringComparison.Ordinal)) continue;
                        if(kv.Value is Newtonsoft.Json.Linq.JArray) continue;
                        merged[kv.Key] = kv.Value?.ToString() ?? "";
                    }
                }
            }
            Translator.SetAprilOverrides(result);
            if(result.Count > 0) logger.Msg($"[Localization] April Fools overlay ready for {result.Count} language(s)");
        } catch(System.Exception e) {
            Diag.Ignore(e);
            logger.Wrn($"[Localization] April Fools overlay failed to load: {e.Message}");
        }
    }
    public void Dispose() {
        AprilFools.OnDevForcedEnabled -= OnAprilFoolsDevForced;
    }
}
