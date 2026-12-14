using System.Diagnostics;
using Newtonsoft.Json.Linq;
using Quartz.Async;
using Quartz.Core;
using Quartz.IO.Interface;
namespace Quartz.IO;
public interface ISettingsHandle {
    string Path { get; }
    bool Load();
    void LoadOrDefaults();
    bool Save();
    void CancelPendingSave();
}
public static class SaveGate {
    public static Func<bool> DeferWrites;
    public static bool ShouldDefer {
        get {
            try {
                return DeferWrites?.Invoke() ?? false;
            } catch(Exception e) {
                Diag.Ignore(e);
                return false;
            }
        }
    }
}
public static class SettingsRegistry {
    private static readonly List<ISettingsHandle> handles = [];
    private static readonly object sync = new();
    public static void Register(ISettingsHandle handle) {
        lock(sync) {
            handles.RemoveAll(h => h.Path == handle.Path);
            handles.Add(handle);
        }
    }
    public static void Unregister(ISettingsHandle handle) {
        lock(sync) handles.Remove(handle);
    }
    public static ISettingsHandle[] Snapshot() {
        lock(sync) return [.. handles];
    }
    public static bool SaveAll() {
        bool success = true;
        foreach(ISettingsHandle handle in Snapshot()) success &= handle.Save();
        return success;
    }
    public static void CancelPendingSaves() {
        foreach(ISettingsHandle handle in Snapshot()) handle.CancelPendingSave();
    }
    public static void ReloadAll() {
        foreach(ISettingsHandle handle in Snapshot()) {
            handle.CancelPendingSave();
            handle.LoadOrDefaults();
        }
    }
}
public sealed class SettingsFile<T> : ISettingsHandle where T : class, ISettingsFile, new() {
    public T Data { get; } = new();
    public readonly string Path;
    string ISettingsHandle.Path => Path;
    private readonly object saveLock = new();
    private readonly object requestLock = new();
    private long saveDeadlineTicks;
    private int saveDelayMs = 500;
    private bool savePending;
    private bool saveLoopRunning;
    public SettingsFile(string path) {
        Path = path;
        SettingsRegistry.Register(this);
    }
    public static SettingsFile<T> Loaded(string fileName) {
        SettingsFile<T> file = new(System.IO.Path.Combine(MainCore.Paths.RootPath, fileName));
        file.Load();
        return file;
    }
    public bool Load() {
        try {
            if(!File.Exists(Path)) {
                lock(saveLock) lastPersistedJson = null;
                return false;
            }
            string json = File.ReadAllText(Path);
            JToken token = JToken.Parse(json);
            Data.Deserialize(token);
            lock(saveLock) lastPersistedJson = json;
            return true;
        } catch(Exception e) {
            lock(saveLock) lastPersistedJson = null;
            MainCore.Log.Err($"[{nameof(SettingsFile<>)}] Failed to load settings '{Path}': {e}");
            // keep the user's file before the next Save overwrites it with defaults
            try {
                if(File.Exists(Path)) {
                    File.Copy(Path, Path + ".corrupt", true);
                    MainCore.Log.Wrn($"[{nameof(SettingsFile<>)}] Saved the unreadable settings as '{Path}.corrupt'");
                }
            } catch(Exception copy) {
                Diag.Ignore(copy);
            }
            return false;
        }
    }
    public void LoadOrDefaults() {
        if(Load()) return;
        try {
            Data.Deserialize(new T().Serialize());
        } catch(Exception e) {
            MainCore.Log.Err($"[{nameof(SettingsFile<>)}] Failed to reset settings '{Path}': {e}");
        }
    }
    public bool Save() {
        CancelPendingSave();
        return SaveCore();
    }
    private long saveSeq;
    private long lastWrittenSeq;
    private string lastPersistedJson;
    private bool SaveCore() {
        if(!TrySerialize(out string json, out long seq)) return false;
        return WriteJson(json, seq);
    }
    private bool TrySerialize(out string json, out long seq) {
        try {
            json = Data.Serialize().ToString();
            seq = Interlocked.Increment(ref saveSeq);
            return true;
        } catch(Exception e) {
            MainCore.Log.Err($"[{nameof(SettingsFile<>)}] Failed to serialize settings '{Path}': {e}");
            json = null;
            seq = 0;
            return false;
        }
    }
    private bool WriteJson(string json, long seq) {
        lock(saveLock) {
            if(seq < lastWrittenSeq) return true;
            if(json == lastPersistedJson && File.Exists(Path)) {
                lastWrittenSeq = seq;
                return true;
            }
            try {
                string dir = System.IO.Path.GetDirectoryName(Path);
                if(!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                AtomicFile.WriteAllText(Path, json);
                lastPersistedJson = json;
                lastWrittenSeq = seq;
                return true;
            } catch(Exception e) {
                MainCore.Log.Err($"[{nameof(SettingsFile<>)}] Failed to save settings '{Path}': {e}");
                return false;
            }
        }
    }
    public void RequestSave(int delay = 500) {
        int clamped = delay < 1 ? 1 : delay;
        long due = Stopwatch.GetTimestamp() + clamped * Stopwatch.Frequency / 1000L;
        bool startLoop = false;
        lock(requestLock) {
            saveDelayMs = clamped;
            saveDeadlineTicks = due;
            savePending = true;
            if(!saveLoopRunning) {
                saveLoopRunning = true;
                startLoop = true;
            }
        }
        if(startLoop) _ = RunSaveLoop();
    }
    private async Task RunSaveLoop() {
        try {
            while(true) {
                int waitMs;
                lock(requestLock) {
                    if(!savePending) {
                        saveLoopRunning = false;
                        return;
                    }
                    long remainingTicks = saveDeadlineTicks - Stopwatch.GetTimestamp();
                    if(remainingTicks > 0) {
                        waitMs = (int)((remainingTicks * 1000L + Stopwatch.Frequency - 1) / Stopwatch.Frequency);
                        if(waitMs < 1) waitMs = 1;
                    } else {
                        waitMs = 0;
                    }
                }
                if(waitMs > 0) {
                    await Task.Delay(waitMs).ConfigureAwait(false);
                    continue;
                }
                TaskCompletionSource<bool> done = new(TaskCreationOptions.RunContinuationsAsynchronously);
                MainThread.Enqueue(() => FlushOnMainThread(done));
                if(await done.Task.ConfigureAwait(false)) continue;
                return;
            }
        } catch(Exception e) {
            lock(requestLock) {
                savePending = false;
                saveLoopRunning = false;
            }
            MainCore.Log.Err($"[{nameof(SettingsFile<>)}] Failed to request save '{Path}': {e}");
        }
    }
    private void FlushOnMainThread(TaskCompletionSource<bool> done) {
        try {
            lock(requestLock) {
                if(!savePending) {
                    saveLoopRunning = false;
                    done.TrySetResult(false);
                    return;
                }
                if(Stopwatch.GetTimestamp() < saveDeadlineTicks) {
                    done.TrySetResult(true);
                    return;
                }
            }
            if(SaveGate.ShouldDefer) {
                lock(requestLock) {
                    if(!savePending) {
                        saveLoopRunning = false;
                        done.TrySetResult(false);
                        return;
                    }
                    int backoff = saveDelayMs < 1000 ? 1000 : saveDelayMs;
                    saveDeadlineTicks = Stopwatch.GetTimestamp() + backoff * Stopwatch.Frequency / 1000L;
                }
                done.TrySetResult(true);
                return;
            }
            lock(requestLock) {
                if(!savePending) {
                    saveLoopRunning = false;
                    done.TrySetResult(false);
                    return;
                }
                if(Stopwatch.GetTimestamp() < saveDeadlineTicks) {
                    done.TrySetResult(true);
                    return;
                }
                savePending = false;
                saveLoopRunning = false;
            }
            if(TrySerialize(out string json, out long seq))
                _ = Task.Run(() => WriteJson(json, seq));
            done.TrySetResult(false);
        } catch(Exception e) {
            lock(requestLock) {
                savePending = false;
                saveLoopRunning = false;
            }
            done.TrySetResult(false);
            MainCore.Log.Err($"[{nameof(SettingsFile<>)}] Failed to request save '{Path}': {e}");
        }
    }
    public void CancelPendingSave() {
        lock(requestLock) savePending = false;
    }
    public void Dispose() {
        if(Data is IDisposable disposable) disposable.Dispose();
    }
}
