using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Quartz.Async;
using Quartz.Core;
using Quartz.IO;
using Quartz.Compat.Game;
namespace Quartz.Features.KeyViewer.Layout;
internal static partial class KvStore {
    private const string JsonExtension = ".json";
    private const string LayoutFileName = "KeyViewerLayout.json";
    private const string CorruptPrefix = "KeyViewerLayout.corrupt-";
    private const int MaxCorruptBackups = 99;
    private const string DefaultExportName = "quartz-keyviewer-preset.json";
    private const string FilterName = "JSON Preset";
    private const long MaxImportBytes = 64L * 1024 * 1024;
    private static readonly object sync = new();
    private static readonly object requestLock = new();
    private static KvDocument current;
    private static CancellationTokenSource saveCts;
    internal static KvDocument Current {
        get {
            lock(sync) {
                current ??= Read();
                return current;
            }
        }
    }
    internal static string LayoutPath => Path.Combine(MainCore.Paths.RootPath, LayoutFileName);
    private sealed class Handle : ISettingsHandle {
        string ISettingsHandle.Path => LayoutPath;
        bool ISettingsHandle.Load() {
            KvStore.Load();
            return true;
        }
        void ISettingsHandle.LoadOrDefaults() => KvStore.Load();
        bool ISettingsHandle.Save() => KvStore.Save();
        void ISettingsHandle.CancelPendingSave() => KvStore.CancelPendingSave();
    }
    private static Handle handle;
    internal static void RegisterHandle() {
        if(handle != null) return;
        handle = new Handle();
        SettingsRegistry.Register(handle);
    }
    internal static void UnregisterHandle() {
        if(handle == null) return;
        SettingsRegistry.Unregister(handle);
        handle = null;
    }
    internal static event Action Reloaded;
    internal static void Load() {
        lock(sync) current = Read();
        if(KeyViewerOverlay.Conf != null) KvMigration.RunOnce(KeyViewerOverlay.Conf);
        Reloaded?.Invoke();
    }
    internal static void Replace(KvDocument doc) {
        if(doc == null) return;
        lock(sync) current = doc;
        RequestSave();
        Reloaded?.Invoke();
    }
    private static KvDocument Read() {
        string path;
        string json;
        try {
            path = LayoutPath;
            if(!File.Exists(path)) return KvDocument.Empty();
            json = File.ReadAllText(path);
        } catch(Exception e) {
            Err($"Failed to read the layout file: {e}");
            return KvDocument.Empty();
        }
        try {
            KvDocument doc = KvDocument.Parse(json);
            if(doc.Migrated) {
                Msg("Moved counter spacing to Edge Spacing in the saved layout.");
                RequestSave();
            }
            return doc;
        } catch(Exception e) {
            Err($"Layout file is corrupt: {e}");
            Quarantine(path);
            return KvDocument.Empty();
        }
    }
    private static void Quarantine(string path) {
        try {
            if(string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            string dir = Path.GetDirectoryName(path);
            if(string.IsNullOrEmpty(dir)) return;
            for(int n = 1; n <= MaxCorruptBackups; n++) {
                string backup = Path.Combine(dir, CorruptPrefix + n + JsonExtension);
                if(File.Exists(backup)) continue;
                File.Move(path, backup);
                Msg($"Preserved the corrupt layout as {backup}");
                return;
            }
            Err($"Could not preserve the corrupt layout: {MaxCorruptBackups} backups already exist.");
        } catch(Exception e) {
            Err($"Could not preserve the corrupt layout: {e}");
        }
    }
    internal static bool Save() {
        CancelPendingSave();
        return SaveCore();
    }
    private static readonly object writeLock = new();
    private static long saveSeq;
    private static long lastWrittenSeq;
    private static bool SaveCore() {
        if(!TrySerialize(out string json, out long seq)) return false;
        return WriteJson(json, seq);
    }
    private static bool TrySerialize(out string json, out long seq) {
        try {
            lock(sync) json = Current.ToJson(true);
            seq = Interlocked.Increment(ref saveSeq);
            return true;
        } catch(Exception e) {
            Err($"Failed to serialize the layout: {e}");
            json = null;
            seq = 0;
            return false;
        }
    }
    private static bool WriteJson(string json, long seq) {
        lock(writeLock) {
            if(seq < lastWrittenSeq) return true;
            try {
                AtomicFile.WriteAllText(LayoutPath, json);
                lastWrittenSeq = seq;
                return true;
            } catch(Exception e) {
                Err($"Failed to save the layout file: {e}");
                return false;
            }
        }
    }
    internal static void RequestSave(int delay = 500) {
        CancellationTokenSource request = new();
        CancellationTokenSource previous;
        lock(requestLock) {
            previous = saveCts;
            saveCts = request;
        }
        previous?.Cancel();
        _ = SaveAfterDelay(delay, request);
    }
    private static async Task SaveAfterDelay(int delay, CancellationTokenSource request) {
        CancellationToken token = request.Token;
        try {
            await Task.Delay(delay, token);
            if(token.IsCancellationRequested) {
                request.Dispose();
                return;
            }
            MainThread.Enqueue(() => {
                bool isCurrent;
                lock(requestLock) {
                    isCurrent = ReferenceEquals(saveCts, request);
                }
                if(!isCurrent || token.IsCancellationRequested) {
                    request.Dispose();
                    return;
                }
                if(SaveGate.ShouldDefer) {
                    _ = SaveAfterDelay(delay, request);
                    return;
                }
                lock(requestLock) {
                    if(ReferenceEquals(saveCts, request)) saveCts = null;
                }
                if(TrySerialize(out string json, out long seq))
                    _ = Task.Run(() => WriteJson(json, seq));
                request.Dispose();
            });
        } catch(OperationCanceledException e) {
            Diag.Ignore(e);
            ClearRequest(request);
        } catch(Exception e) {
            ClearRequest(request);
            Err($"Failed to request a layout save: {e}");
        }
    }
    private static void ClearRequest(CancellationTokenSource request) {
        lock(requestLock) {
            if(ReferenceEquals(saveCts, request)) saveCts = null;
        }
        request.Dispose();
    }
    internal static void CancelPendingSave() {
        CancellationTokenSource pending;
        lock(requestLock) {
            pending = saveCts;
            saveCts = null;
        }
        pending?.Cancel();
    }
    internal static bool ImportFromPath(string path, out string error, out int settingsApplied) {
        settingsApplied = 0;
        if(!ReadImport(path, out KvDocument doc, out error)) return false;
        settingsApplied = ApplyImport(doc, path);
        return true;
    }
    /// <summary>Reads and parses a preset file without changing anything; error says why it could not.</summary>
    internal static bool ReadImport(string path, out KvDocument doc, out string error) {
        error = null;
        doc = null;
        if(string.IsNullOrWhiteSpace(path)) {
            error = "No file selected.";
            return false;
        }
        string json;
        try {
            long length = new FileInfo(path).Length;
            if(length > MaxImportBytes) {
                error = $"That file is {length / (1024 * 1024)} MB — too large to be a preset.";
                Msg(error);
                return false;
            }
            json = File.ReadAllText(path);
        } catch(Exception e) {
            error = "Import failed: " + e.Message;
            Msg(error);
            return false;
        }
        try {
            doc = KvDocument.Parse(json);
        } catch(FormatException e) {
            error = "Not a DM Note preset: " + e.Message;
            Msg(error);
            return false;
        } catch(Exception e) {
            error = "That file is not readable as a preset: " + e.Message;
            Msg(error);
            return false;
        }
        return true;
    }
    /// <summary>Merges a read preset into the current document; returns how many Quartz settings it applied.</summary>
    internal static int ApplyImport(KvDocument doc, string path) {
        string added = Current.MergeFrom(doc, out IReadOnlyList<KvEmbeddedImageWarning> imageWarnings);
        if(added != null) Current.SelectedTab = added;
        ApplyEmbeddedCss(doc);
        int settingsApplied = ApplyTransferSettings(doc.Root);
        Save();
        foreach(KvEmbeddedImageWarning warning in imageWarnings) Msg(warning.Message);
        Msg("Imported layout from " + path
            + (settingsApplied > 0 ? " with " + settingsApplied + " Quartz setting(s)" : "")
            + (imageWarnings.Count > 0 ? "; skipped " + imageWarnings.Count + " embedded image(s)" : ""));
        return settingsApplied;
    }
    /// <summary>Whether importing doc adds a layout: a tab with elements.</summary>
    internal static bool AddsLayout(KvDocument doc) => doc.Tabs.Any(t => doc.AllElements(t).Count > 0);
    /// <summary>Whether importing doc changes anything besides layouts: Quartz settings, or DM Note CSS where none is set.</summary>
    internal static bool CarriesSettings(KvDocument doc) {
        if(doc.Root[SettingsKey] is JObject settings && TransferableSettings.Any(k => settings[k] is { Type: not JTokenType.Null })) return true;
        KeyViewerSettings conf = KeyViewerOverlay.Conf;
        return conf != null && string.IsNullOrWhiteSpace(conf.DmCssText) && !string.IsNullOrWhiteSpace(doc.EmbeddedCss().Content);
    }
    private static void ApplyEmbeddedCss(KvDocument doc) {
        KeyViewerSettings conf = KeyViewerOverlay.Conf;
        if(conf == null) return;
        if(!string.IsNullOrWhiteSpace(conf.DmCssText)) return;
        (bool enabled, string content) = doc.EmbeddedCss();
        if(string.IsNullOrWhiteSpace(content)) return;
        conf.DmCssText = content;
        conf.DmCssEnabled = enabled;
        conf.DmCssPath = "";
        KeyViewerOverlay.Save();
    }
    internal static bool ExportToPath(string path, KvExportFormat format, out string error) {
        error = null;
        if(string.IsNullOrWhiteSpace(path)) {
            error = "No destination selected.";
            return false;
        }
        try {
            AtomicFile.WriteAllText(path, BuildExportJson(format, out List<string> gaps));
            Msg("Exported tab '" + Current.TabName(Current.SelectedTab) + "' to " + path
                + " as " + (format == KvExportFormat.Quartz ? ".qkv" : "DM Note .json"));
            if(gaps is { Count: > 0 })
                Msg("Not carried into the DM Note export: " + string.Join(", ", gaps));
            return true;
        } catch(Exception e) {
            error = "Export failed: " + e.Message;
            Msg(error);
            return false;
        }
    }
    internal static bool Import(out string error, out int settingsApplied) {
        error = null;
        settingsApplied = 0;
        string picked;
        try {
            picked = FileDialog.PickFile(
                "", FilterName, ["qkv", "json"], "Select a Quartz .qkv, a DM Note preset, or a Quartz layout");
        } catch(Exception e) {
            error = "Picker failed: " + e.Message;
            Msg(error);
            return false;
        }
        return string.IsNullOrEmpty(picked) || ImportFromPath(picked, out error, out settingsApplied);
    }
    internal static bool Export(KvExportFormat format, out string error) {
        error = null;
        bool quartz = format == KvExportFormat.Quartz;
        string extension = quartz ? QkvExtension : JsonExtension;
        string picked;
        try {
            Directory.CreateDirectory(LibraryDir);
            picked = FileDialog.SaveFile(
                LibraryDir,
                quartz ? DefaultQkvExportName : DefaultExportName,
                quartz ? QkvFilterName : FilterName,
                [extension.TrimStart('.')],
                quartz ? "Export KeyViewer layout (Quartz)" : "Export KeyViewer layout (DM Note)");
        } catch(Exception e) {
            error = "Picker failed: " + e.Message;
            Msg(error);
            return false;
        }
        return string.IsNullOrEmpty(picked)
            || ExportToPath(EnsureExtension(picked, extension), format, out error);
    }
    private static string EnsureExtension(string path, string extension) =>
        string.IsNullOrEmpty(Path.GetExtension(path)) ? path + extension : path;
    internal static void RevealLibrary() {
        try {
            Directory.CreateDirectory(LibraryDir);
            FileDialog.Reveal(LibraryDir);
        } catch(Exception e) {
            Msg("[KeyViewer] Reveal failed: " + e.Message);
        }
    }
    internal static string LibraryDir => Path.Combine(MainCore.Paths.RootPath, "Presets");
    private static void Msg(string message) {
        try {
            MainCore.Log.Msg("[KeyViewer] " + message);
        } catch(Exception e) { Diag.Ignore(e); }
    }
    private static void Err(string message) {
        try {
            MainCore.Log.Err("[KeyViewer] " + message);
        } catch(Exception e) { Diag.Ignore(e); }
    }
}
