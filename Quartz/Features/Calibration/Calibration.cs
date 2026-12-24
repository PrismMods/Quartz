using Quartz.Core;
using Quartz.Features.Replay;
using Quartz.IO;
using UnityEngine;
namespace Quartz.Features.Calibration;
public static class Calibration {
    public static SettingsFile<CalibrationSettings> ConfMgr { get; private set; }
    public static CalibrationSettings Conf => ConfMgr?.Data;
    public static void EnsureConf() => ConfMgr ??= SettingsFile<CalibrationSettings>.Loaded("Calibration.json");
    public static void Save() {
        InvalidateOffsetCache();
        ConfMgr?.RequestSave();
    }
    public static bool Enabled {
        get {
            EnsureConf();
            return MainCore.IsModEnabled;
        }
    }
    public static bool InCalibrationScreen { get; internal set; }
    public static bool ShouldShowPopupOnDeath => Enabled && Conf.ShowPopupOnDeath;
    public static bool ShouldShowDetail => Enabled && Conf.DetailedDisplay;
    // During a replay the preset holds the run's offset; resolving it would overwrite the player's saved decimal one.
    public static bool FloatOffsetEnabled => Enabled && Conf.FloatOffsetEnabled && !ReplaySession.Active;
    private static bool offsetCacheValid;
    private static int lastPresetInputOffset;
    private static string lastDeviceRef;
    private static float cachedOffsetMs;
    private static float cachedOffsetSec;
    internal static void InvalidateOffsetCache() => offsetCacheValid = false;
    internal static float? CaptureOffset() =>
        Conf?.FloatOffsetEnabled == true && FeatureService.IsActive("calibration") ? GetOffsetMs() : null;
    private static float ResolveFloatOffsetMs(int preset, string device) {
        if(!Conf.FloatOffsetByDevice.TryGetValue(device, out float f)) return preset;
        if(Mathf.RoundToInt(f) == preset) return f;
        Conf.FloatOffsetByDevice[device] = preset;
        ConfMgr?.RequestSave();
        return preset;
    }
    internal static float GetOffsetSeconds() {
        EnsureConf();
        var current = scrConductor.currentPreset;
        int preset = current.inputOffset;
        if(ReplaySession.Active) return ReplaySession.CalibrationSeconds(preset / 1000f);
        string device = current.outputName;
        if(offsetCacheValid && preset == lastPresetInputOffset && ReferenceEquals(device, lastDeviceRef))
            return cachedOffsetSec;
        float ms = ResolveFloatOffsetMs(preset, device);
        lastPresetInputOffset = preset;
        lastDeviceRef = device;
        cachedOffsetMs = ms;
        cachedOffsetSec = ms / 1000f;
        offsetCacheValid = true;
        return cachedOffsetSec;
    }
    public static float GetOffsetMs() {
        EnsureConf();
        var current = scrConductor.currentPreset;
        int preset = current.inputOffset;
        if(ReplaySession.Active) return ReplaySession.CalibrationSeconds(preset / 1000f) * 1000f;
        if(!Conf.FloatOffsetEnabled) return preset;
        string device = current.outputName;
        if(offsetCacheValid && preset == lastPresetInputOffset && ReferenceEquals(device, lastDeviceRef))
            return cachedOffsetMs;
        float ms = ResolveFloatOffsetMs(preset, device);
        lastPresetInputOffset = preset;
        lastDeviceRef = device;
        cachedOffsetMs = ms;
        cachedOffsetSec = ms / 1000f;
        offsetCacheValid = true;
        return ms;
    }
    public static void SetOffsetMs(float value) {
        if(ReplaySession.Active) return;
        EnsureConf();
        InvalidateOffsetCache();
        int rounded = Mathf.RoundToInt(value);
        if(scrConductor.currentPreset.inputOffset != rounded) {
            scrConductor.currentPreset.inputOffset = rounded;
            scrConductor.SaveCurrentPreset();
            Persistence.WriteSaveToDisk();
        }
        if(!Conf.FloatOffsetEnabled) return;
        string device = scrConductor.currentPreset.outputName;
        if(Conf.FloatOffsetByDevice.TryGetValue(device, out float existing) && existing == value) return;
        Conf.FloatOffsetByDevice[device] = value;
        Save();
    }
    public static string FormatMs(float ms) =>
        Conf.FloatOffsetEnabled ? ms.ToString("0.##") : Mathf.RoundToInt(ms).ToString();
}
