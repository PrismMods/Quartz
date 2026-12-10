using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace Quartz.Features.KeyViewer.Layout;
internal static partial class KvStore {
    internal const string QkvExtension = ".qkv";
    private const string DefaultQkvExportName = "quartz-keyviewer-preset.qkv";
    private const string QkvFilterName = "Quartz KeyViewer Preset";
    internal const string SettingsKey = "quartzSettings";
    private const string FormatKey = "quartzFormat";
    private const int FormatVersion = 1;
    private static readonly string[] TransferableSettings = [
        nameof(KeyViewerSettings.Enabled),
        nameof(KeyViewerSettings.ShowOutsideGame),
        nameof(KeyViewerSettings.SyncToKeyLimiter),
        nameof(KeyViewerSettings.CountFormatting),
        nameof(KeyViewerSettings.IndependentInput),
        nameof(KeyViewerSettings.TabubEnabled),
        nameof(KeyViewerSettings.TabubPercent),
        nameof(KeyViewerSettings.TabubImagePath),
        nameof(KeyViewerSettings.TabubOffsetX),
        nameof(KeyViewerSettings.TabubOffsetY),
        nameof(KeyViewerSettings.TabubScale),
        nameof(KeyViewerSettings.DmOffsetX),
        nameof(KeyViewerSettings.DmOffsetY),
        nameof(KeyViewerSettings.DmScale),
        nameof(KeyViewerSettings.DmFootOffsetX),
        nameof(KeyViewerSettings.DmFootOffsetY),
        nameof(KeyViewerSettings.DmFootScale),
        nameof(KeyViewerSettings.DmFootRelative),
        nameof(KeyViewerSettings.DmNoteEffect),
        nameof(KeyViewerSettings.DmNoteSpeed),
        nameof(KeyViewerSettings.DmTrackHeight),
        nameof(KeyViewerSettings.DmNoteReverse),
        nameof(KeyViewerSettings.DmShowCounter),
        nameof(KeyViewerSettings.DmFadePx),
        nameof(KeyViewerSettings.DmDelayedNoteEnabled),
        nameof(KeyViewerSettings.DmShortNoteThresholdMs),
        nameof(KeyViewerSettings.DmKeyDisplayDelayMs),
        nameof(KeyViewerSettings.DmMinLitMs),
        nameof(KeyViewerSettings.DmCssEnabled),
        nameof(KeyViewerSettings.DmCssText),
        nameof(KeyViewerSettings.DmCssPath),
    ];
    internal static string BuildExportJson(KvExportFormat format) => BuildExportJson(format, out _);
    internal static string BuildExportJson(KvExportFormat format, out List<string> dmNoteGaps) {
        JObject root = ExportRoot();
        dmNoteGaps = format == KvExportFormat.DmNote ? SafeDetectDmNoteGaps(root) : null;
        KvExportShaping.Shape(root, format);
        foreach(string note in KvExportEmbedding.EmbedLocalImages(root)) Msg(note);
        if(format == KvExportFormat.Quartz) AttachSettings(root);
        return root.ToString(Formatting.Indented);
    }
    private static JObject ExportRoot() {
        JObject root;
        string selectedTab;
        string selectedFootTab;
        lock(sync) {
            KvDocument doc = Current;
            root = doc.CloneRoot();
            selectedTab = doc.SelectedTab;
            selectedFootTab = doc.SelectedFootTab;
        }
        KvExportShaping.KeepOnlyTab(root, selectedTab, selectedFootTab);
        return root;
    }
    internal static List<string> DmNoteGaps() => SafeDetectDmNoteGaps(ExportRoot());
    private static List<string> SafeDetectDmNoteGaps(JObject root) {
        try {
            return KvExportShaping.DetectDmNoteGaps(root);
        } catch(Exception e) {
            Msg("DM Note compatibility scan failed: " + e.Message);
            return [];
        }
    }
    private static void AttachSettings(JObject root) {
        KeyViewerSettings conf = KeyViewerOverlay.Conf;
        if(conf == null) return;
        try {
            if(conf.Serialize() is not JObject settings) return;
            root[SettingsKey] = settings;
            root[FormatKey] = FormatVersion;
        } catch(Exception e) {
            Msg("Could not attach settings to the export: " + e.Message);
        }
    }
    internal static int ApplyTransferSettings(JObject importedRoot) {
        if(importedRoot?[SettingsKey] is not JObject imported) return 0;
        KeyViewerSettings conf = KeyViewerOverlay.Conf;
        if(conf == null) return 0;
        try {
            if(conf.Serialize() is not JObject live) return 0;
            int applied = 0;
            foreach(string key in TransferableSettings) {
                JToken value = imported[key];
                if(value == null || value.Type == JTokenType.Null) continue;
                live[key] = value.DeepClone();
                applied++;
            }
            if(applied == 0) return 0;
            if(imported[nameof(KeyViewerSettings.DmFootRelative)] == null)
                live[nameof(KeyViewerSettings.DmFootRelative)] = false;
            conf.Deserialize(live);
            KeyViewerOverlay.Save();
            return applied;
        } catch(Exception e) {
            Err("Could not apply the imported settings: " + e);
            return 0;
        }
    }
}
