using System.Text;
using Newtonsoft.Json.Linq;
using Quartz.Core;
using Quartz.Localization;
using Quartz.Features;
using Quartz.Resource;
using Quartz.UI.FacetUi;
namespace Quartz.IO;
public static partial class ProfileManager {
    public const string DEFAULT_NAME = "Default";
    public const string EXPORT_EXTENSION = "qprofile";
    public const string LEGACY_EXTENSION = "krprofile";
    public static readonly string[] ImportExtensions = [EXPORT_EXTENSION, LEGACY_EXTENSION];
    private const string BUNDLE_TYPE = "QuartzProfile";
    private static readonly HashSet<string> bundleTypes = new(StringComparer.Ordinal) {
        BUNDLE_TYPE,
        "KorenProfile",
    };
    private static bool IsProfileBundle(JToken bundle) =>
        bundle?["Type"]?.Value<string>() is string type && bundleTypes.Contains(type);
    private static readonly HashSet<string> excluded = new(StringComparer.OrdinalIgnoreCase) {
        "PlayCount.json",
        "Profiles.json",
        "CalibrationTimings.json",
        "FAQ.json",
        // Which features are on is install-wide, not per profile.
        "Features.json",
        // Install-wide, and an exported profile must never carry proxy credentials.
        Quartz.Net.ProxyConfig.FileName,
    };
    private static readonly string[] presetImposed = [
        nameof(CoreSettings.Language),
        nameof(CoreSettings.ToggleModifier),
        nameof(CoreSettings.ToggleKey),
        nameof(CoreSettings.ExperimentalNewMenu),
    ];
    public static string Active { get; private set; } = DEFAULT_NAME;
    public static string ProfilesPath => Path.Combine(MainCore.Paths.RootPath, "Profiles");
    private static string PointerPath => Path.Combine(MainCore.Paths.RootPath, "Profiles.json");
    private static string SwitchMarkerPath => Path.Combine(ProfilesPath, ".switch.json");
    private static string SwitchRollbackPath => Path.Combine(ProfilesPath, ".switch-rollback");
    private static bool TryDirOf(string name, out string path) =>
        ProfileNames.TryResolveDirectory(ProfilesPath, name, out path);
    private static string DirOf(string name) => TryDirOf(name, out string path)
        ? path
        : throw new ArgumentException("Profile name is invalid.", nameof(name));
    public static void Initialize() {
        try {
            Directory.CreateDirectory(ProfilesPath);
            RecoverProfileDirectories();
            RecoverInterruptedSwitch();
            if(File.Exists(PointerPath)) {
                JToken token = JToken.Parse(File.ReadAllText(PointerPath));
                string name = token["Active"]?.Value<string>();
                if(TryDirOf(name, out string activeDir) && Directory.Exists(activeDir)) Active = name;
            }
            if(!Directory.Exists(DirOf(Active))) {
                Active = DEFAULT_NAME;
                CaptureTo(Active);
                SavePointer();
            }
        } catch(Exception e) {
            MainCore.Log.Err($"[{nameof(ProfileManager)}] Initialize failed: {e}");
        }
    }
    public static string[] List() {
        try {
            return [..
                Directory.GetDirectories(ProfilesPath)
                    .Where(path => !Path.GetFileName(path).StartsWith(".", StringComparison.Ordinal))
                    .Select(Path.GetFileName)
                    .Where(name => TryDirOf(name, out _))
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            ];
        } catch(Exception e) {
            Diag.Ignore(e);
            return [Active];
        }
    }
    public static bool Exists(string name)
        => TryDirOf(name, out string path) && Directory.Exists(path);
    public static string Sanitize(string name) => ProfileNames.Sanitize(name);
    public static bool Create(string name) {
        name = Sanitize(name);
        if(name == null || Exists(name)) return false;
        try {
            if(!SettingsRegistry.SaveAll()) return false;
            WriteProfileDirectory(DirOf(name), DefaultProfileFiles());
            if(Apply(name)) return true;
            Delete(name);
            return false;
        } catch(Exception e) {
            MainCore.Log.Err($"[{nameof(ProfileManager)}] Create '{name}' failed: {e}");
            return false;
        }
    }
    private static Dictionary<string, byte[]> DefaultProfileFiles() {
        Dictionary<string, byte[]> files = new(StringComparer.OrdinalIgnoreCase);
        JObject carried = ProfileBundle.KeepOnly(ReadLiveConfig(), presetImposed);
        if(carried.HasValues) files[ConfigFileName] = Encoding.UTF8.GetBytes(carried.ToString());
        return files;
    }
    private static JObject ReadLiveConfig() {
        try {
            string path = Path.Combine(MainCore.Paths.RootPath, ConfigFileName);
            if(File.Exists(path)) return JToken.Parse(File.ReadAllText(path)) as JObject ?? [];
        } catch(Exception e) { Diag.Ignore(e); }
        return [];
    }
    public static string CreateUnique(string name) {
        name = ProfileNames.Unique(name, Exists);
        return Create(name) ? name : null;
    }
    public static bool Delete(string name) {
        if(name == Active || !TryDirOf(name, out string path) || !Directory.Exists(path)) return false;
        try {
            Directory.Delete(path, true);
            return true;
        } catch(Exception e) {
            MainCore.Log.Err($"[{nameof(ProfileManager)}] Delete '{name}' failed: {e}");
            return false;
        }
    }
    public static bool CaptureActive() {
        try {
            if(!TryDirOf(Active, out _)) throw new IOException("active profile name is invalid");
            if(!SettingsRegistry.SaveAll()) return false;
            CaptureTo(Active);
            return true;
        } catch(Exception e) {
            MainCore.Log.Err($"[{nameof(ProfileManager)}] Capture '{Active}' failed: {e}");
            return false;
        }
    }
    public static bool Apply(string name) {
        if(name == Active || !TryDirOf(name, out string targetDir) || !Directory.Exists(targetDir)) return false;
        string previous = Active;
        Dictionary<string, string> previousFiles = null;
        bool runtimeStopped = false;
        bool switchStarted = false;
        bool newMenuWasOn = MainCore.Conf.ExperimentalNewMenu;
        try {
            if(!CaptureActive()) throw new IOException("could not capture the active profile before switching");
            Dictionary<string, string> targetFiles = ReadSettingsDirectory(targetDir, validateJson: true);
            previousFiles = ReadSettingsDirectory(MainCore.Paths.RootPath, validateJson: false);
            BeginSwitch(previous, previousFiles);
            switchStarted = true;
            SettingsRegistry.CancelPendingSaves();
            MainCore.Runtime.SetModEnabled(false, true);
            runtimeStopped = true;
            ReplaceLiveSettings(targetFiles);
            SettingsRegistry.ReloadAll();
            ApplyRuntimeSettings();
            Active = name;
            SavePointer();
            MainCore.Runtime.SetModEnabled(MainCore.Conf.Active, true);
            CompleteSwitch();
            // The profile load rebuilds the UI; only the new menu's build-ahead is skipped, so a switch turning it on does it here.
            if(!newMenuWasOn && MainCore.Conf.ExperimentalNewMenu && FacetBridge.MenuAvailable()) FacetBridge.PrebuildNewMenu();
            return true;
        } catch(Exception e) {
            MainCore.Log.Err($"[{nameof(ProfileManager)}] Apply '{name}' failed: {e}");
            if(previousFiles != null) {
                try {
                    ReplaceLiveSettings(previousFiles);
                    SettingsRegistry.ReloadAll();
                    ApplyRuntimeSettings();
                    Active = previous;
                    SavePointer();
                    if(runtimeStopped) MainCore.Runtime.SetModEnabled(MainCore.Conf.Active, true);
                    if(switchStarted) CompleteSwitch();
                } catch(Exception rollbackError) {
                    MainCore.Log.Err($"[{nameof(ProfileManager)}] Rollback '{previous}' failed: {rollbackError}");
                }
            }
            return false;
        }
    }
    public static bool Export(string name, string destPath) {
        if(!TryDirOf(name, out string profileDir) || !Directory.Exists(profileDir) || string.IsNullOrEmpty(destPath)) return false;
        try {
            if(name == Active && !CaptureActive()) return false;
            JObject files = [];
            foreach(string file in Directory.GetFiles(profileDir, "*.json")) {
                try {
                    files[Path.GetFileName(file)] = JToken.Parse(File.ReadAllText(file));
                } catch(Exception e) { Diag.Ignore(e); }
            }
            JObject bundle = new() {
                ["Type"] = BUNDLE_TYPE,
                ["Version"] = Info.Version,
                ["Name"] = name,
                ["Files"] = files,
            };
            AtomicFile.WriteAllText(destPath, bundle.ToString());
            return true;
        } catch(Exception e) {
            MainCore.Log.Err($"[{nameof(ProfileManager)}] Export '{name}' failed: {e}");
            return false;
        }
    }
    private static string ConfigFileName => Path.GetFileName(MainCore.Paths.ConfigPath);
    // Turn on the features an imported bundle carries settings for.
    private static void EnableFeaturesFor(JObject files) {
        try {
            FeatureDefaults.Plan plan = FeatureDefaults.Decide(fileName => files[fileName] as JObject);
            FeatureImport.Ensure(plan.Enable);
        } catch(Exception e) {
            MainCore.Log.Wrn($"[{nameof(ProfileManager)}] could not enable the imported profile's features: {e.Message}");
        }
    }
    public static string Import(string srcPath, bool asPreset = false) {
        try {
            JToken bundle = JToken.Parse(File.ReadAllText(srcPath));
            if(!IsProfileBundle(bundle) || bundle["Files"] is not JObject files) {
                return null;
            }
            string name = Sanitize(bundle["Name"]?.Value<string>())
                ?? Sanitize(Path.GetFileNameWithoutExtension(srcPath))
                ?? "Imported";
            name = ProfileNames.Unique(name, Exists);
            WriteProfileDirectory(
                DirOf(name),
                ProfileBundle.ReadFiles(files, excluded, asPreset, ConfigFileName, presetImposed)
            );
            EnableFeaturesFor(files);
            return name;
        } catch(Exception e) {
            MainCore.Log.Err($"[{nameof(ProfileManager)}] Import '{srcPath}' failed: {e}");
            return null;
        }
    }
}
