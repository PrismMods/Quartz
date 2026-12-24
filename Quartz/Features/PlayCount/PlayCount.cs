using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using Quartz.Async;
using Quartz.Compat.Interface;
using Quartz.Core;
using Quartz.Features.Replay;
using Quartz.IO;
using MonsterLove.StateMachine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using System.Reflection;
using Quartz.Compat.Game;
using Quartz.Game.Stats;
namespace Quartz.Features.PlayCount;
public sealed partial class PlayCount : IRuntimeService, IRuntimeTick {
    private static readonly Dictionary<string, PlayData> playDatas = new();
    private static string currentMapKey = "";
    private static PlayData currentMapData;
    private static int sessionAttempts;
    private static float bestObservedThisRun;
    private static bool runHadFail;
    private static bool runUsedAuto;
    private static bool runCounted;
    private static bool dirty;
    private static bool wasInGame;
    private static bool gameStateKnown;
    private static readonly object saveLock = new();
    private static int saveRevision;
    private static Task pendingSave;
    public void Initialize() => Load();
    public void Dispose() {
        try { pendingSave?.Wait(TimeSpan.FromSeconds(2)); } catch(Exception e) { Diag.Ignore(e); }
        FlushIfDirty();
    }
    public void Tick() {
        if(!MainCore.IsModEnabled) return;
        bool inGame = GameStats.InGame;
        if(gameStateKnown && wasInGame && !inGame) FlushIfDirtyAsync();
        wasInGame = inGame;
        gameStateKnown = true;
        if(!inGame) return;
        if(!replayRun && !runUsedAuto && AutoOn) TaintAuto();
        ObserveProgress(GameStats.Progress);
    }
    private static bool AutoOn {
        get {
            try {
                return RDC.auto;
            } catch(Exception e) {
                Diag.Ignore(e);
                return false;
            }
        }
    }
    public static PlayData For(string key) {
        if(!playDatas.TryGetValue(key, out PlayData d)) {
            d = new PlayData();
            playDatas[key] = d;
            if(key == currentMapKey) currentMapData = d;
        }
        return d;
    }
    public static int SessionAttempts => replayRecord?.Session ?? sessionAttempts;
    public static int TotalAttemptsForCurrentMap() {
        if(replayRecord != null) return replayRecord.Total;
        if(string.IsNullOrEmpty(currentMapKey)) return 0;
        return currentMapData != null ? currentMapData.TotalAttempts : 0;
    }
    public static float BestForCurrentMap() {
        if(replayRecord != null) return replayRecord.Best;
        if(string.IsNullOrEmpty(currentMapKey)) return 0f;
        PlayData d = currentMapData;
        float storedStart = d?.BestStartProgress ?? 0f;
        float storedEnd = d?.BestProgress ?? 0f;
        return LiveRunWins(storedStart, storedEnd) ? bestObservedThisRun : storedEnd;
    }
    public static float BestStartForCurrentMap() {
        if(replayRecord != null) return replayRecord.BestStart;
        if(string.IsNullOrEmpty(currentMapKey)) return 0f;
        PlayData d = currentMapData;
        float storedStart = d?.BestStartProgress ?? 0f;
        float storedEnd = d?.BestProgress ?? 0f;
        return LiveRunWins(storedStart, storedEnd) ? CurrentRunStart() : storedStart;
    }
    private static float SpanOf(float start, float end) => Mathf.Max(0f, end - start);
    private static bool LiveRunWins(float storedStart, float storedEnd) =>
        !replayRun && !runUsedAuto && SpanOf(CurrentRunStart(), bestObservedThisRun) > SpanOf(storedStart, storedEnd);
    private static float CurrentRunStart() {
        try {
            return ProgressTracker.RunStartedFromFirstTile
                ? 0f
                : Mathf.Clamp01(ProgressTracker.RunStartProgress);
        } catch(Exception e) {
            Diag.Ignore(e);
            return 0f;
        }
    }
    public static void ObserveProgress(float progress) {
        if(replayRun) {
            if(!replayFailed) replayRecord?.Observe(CurrentRunStart(), progress);
            return;
        }
        if(runHadFail) return;
        if(float.IsNaN(progress) || float.IsInfinity(progress)) return;
        progress = Mathf.Clamp01(progress);
        if(progress > bestObservedThisRun) bestObservedThisRun = progress;
    }
    private static void OnRunStart() {
        replayRun = ReplaySession.Active;
        if(replayRun) return;
        string key = ComputeMapKey();
        if(key != currentMapKey) {
            currentMapKey = key;
            playDatas.TryGetValue(key, out currentMapData);
            sessionAttempts = 0;
        }
        bestObservedThisRun = 0f;
        runHadFail = false;
        runUsedAuto = false;
        runCounted = false;
        if(AutoOn) {
            runUsedAuto = true;
            return;
        }
        sessionAttempts++;
        PlayData d = For(key);
        d.TotalAttempts++;
        runCounted = true;
        dirty = true;
    }
    private static void TaintAuto() {
        if(runUsedAuto) return;
        runUsedAuto = true;
        if(!runCounted) return;
        runCounted = false;
        if(sessionAttempts > 0) sessionAttempts--;
        if(string.IsNullOrEmpty(currentMapKey)) return;
        PlayData d = For(currentMapKey);
        if(d.TotalAttempts > 0) d.TotalAttempts--;
        dirty = true;
        RecordChanged?.Invoke();
    }
    private static void OnRunDeath() {
        if(string.IsNullOrEmpty(currentMapKey)) return;
        if(AutoOn) TaintAuto();
        if(runUsedAuto) return;
        if(!runHadFail) {
            float progress = CurrentProgress();
            if(progress > bestObservedThisRun) bestObservedThisRun = progress;
        }
        PlayData d = For(currentMapKey);
        float runStart = CurrentRunStart();
        if(SpanOf(runStart, bestObservedThisRun) > SpanOf(d.BestStartProgress, d.BestProgress)) {
            d.BestProgress = bestObservedThisRun;
            d.BestStartProgress = runStart;
            dirty = true;
        }
    }
    private static void OnRunClear() {
        if(string.IsNullOrEmpty(currentMapKey)) return;
        if(AutoOn) TaintAuto();
        if(runUsedAuto) return;
        PlayData d = For(currentMapKey);
        float runStart = CurrentRunStart();
        if(!runHadFail) {
            if(SpanOf(runStart, 1f) > SpanOf(d.BestStartProgress, d.BestProgress)) {
                d.BestProgress = 1f;
                d.BestStartProgress = runStart;
                dirty = true;
            }
            bestObservedThisRun = 1f;
        } else {
            if(SpanOf(runStart, bestObservedThisRun) > SpanOf(d.BestStartProgress, d.BestProgress)) {
                d.BestProgress = bestObservedThisRun;
                d.BestStartProgress = runStart;
                dirty = true;
            }
        }
    }
    private static float CurrentProgress() {
        try {
            scrController c = scrController.instance;
            return c != null ? Mathf.Clamp01(c.percentComplete) : 0f;
        } catch(Exception e) {
            Diag.Ignore(e);
            return 0f;
        }
    }
    public static string ComputeMapKey() {
        bool isOfficial;
        try {
            isOfficial = ADOBase.isOfficialLevel;
        } catch(Exception e) {
            Diag.Ignore(e);
            isOfficial = false;
        }
        if(isOfficial) {
            try {
                string official = ADOBase.currentLevel;
                if(!string.IsNullOrEmpty(official)) return "official:" + official;
            } catch(Exception e) { Diag.Ignore(e); }
        }
        string fileMapKey = TryGetLevelFileMapKey();
        if(!string.IsNullOrEmpty(fileMapKey)) return fileMapKey;
        try {
            scrLevelMaker lm = scrLevelMaker.instance;
            if(lm != null) {
                if(lm.isOldLevel && !string.IsNullOrEmpty(lm.leveldata)) return "old:" + Sha256(lm.leveldata);
                if(lm.floorAngles != null) {
                    IList<float> list = lm.floorAngles as IList<float>;
                    int len = list?.Count ?? lm.floorAngles.Count();
                    StringBuilder sb = new(12 + (len * 5));
                    sb.Append("angles:").Append(len);
                    Span<char> fmt = stackalloc char[32];
                    if(list != null) {
                        for(int i = 0; i < len; i++) {
                            if(list[i].TryFormat(fmt, out int written, "0.###", CultureInfo.InvariantCulture))
                                sb.Append(':').Append(fmt.Slice(0, written));
                            else sb.Append(':').Append(list[i].ToString("0.###", CultureInfo.InvariantCulture));
                        }
                    } else {
                        foreach(float angle in lm.floorAngles) {
                            if(angle.TryFormat(fmt, out int written, "0.###", CultureInfo.InvariantCulture))
                                sb.Append(':').Append(fmt.Slice(0, written));
                            else sb.Append(':').Append(angle.ToString("0.###", CultureInfo.InvariantCulture));
                        }
                    }
                    return "new:" + Sha256(sb.ToString());
                }
            }
        } catch(Exception e) { Diag.Ignore(e); }
        return "unknown";
    }
    private readonly struct FileStamp : IEquatable<FileStamp> {
        public readonly string Path;
        public readonly long Ticks;
        public readonly long Length;
        public FileStamp(string path, long ticks, long length) {
            Path = path;
            Ticks = ticks;
            Length = length;
        }
        public bool Equals(FileStamp other) =>
            Ticks == other.Ticks && Length == other.Length && string.Equals(Path, other.Path, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is FileStamp other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(StringComparer.Ordinal.GetHashCode(Path), Ticks, Length);
    }
    private static readonly object hashGate = new();
    private static readonly Dictionary<FileStamp, string> fileHashCache = new();
    private static readonly HashSet<FileStamp> hashesInFlight = new();
    private static string TryGetLevelFileMapKey() {
        try {
            string path = ADOBase.levelPath;
            if(string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            FileInfo info = new(path);
            FileStamp stamp = new(path, info.LastWriteTimeUtc.Ticks, info.Length);
            lock(hashGate) {
                if(fileHashCache.TryGetValue(stamp, out string cachedKey)) return cachedKey;
            }
            string cacheKey = path + "|"
                + stamp.Ticks.ToString(CultureInfo.InvariantCulture) + "|"
                + stamp.Length.ToString(CultureInfo.InvariantCulture);
            string pendingKey = "pending:" + Sha256(cacheKey);
            bool start;
            lock(hashGate) {
                start = hashesInFlight.Add(stamp);
            }
            if(start) _ = Task.Run(() => HashLevelFile(path, stamp, pendingKey));
            return pendingKey;
        } catch(Exception e) {
            Diag.Ignore(e);
            return null;
        }
    }
    private static void HashLevelFile(string path, FileStamp stamp, string pendingKey) {
        string hash = null;
        string legacyHash = null;
        Exception error = null;
        try {
            byte[] bytes = ReadAllBytesShared(path);
            legacyHash = Sha256(bytes);
            string signature = LevelAngleSignature.Extract(DecodeText(bytes));
            hash = signature != null ? "a:" + Sha256(signature) : legacyHash;
        } catch(Exception e) {
            error = e;
        }
        string finalKey = hash != null ? "custom:" + hash : null;
        MainThread.Enqueue(() => {
            lock(hashGate) {
                hashesInFlight.Remove(stamp);
                if(finalKey != null) fileHashCache[stamp] = finalKey;
            }
            if(finalKey == null) {
                MainCore.Log.Wrn("PlayCount map hash failed: " + error?.Message);
                return;
            }
            MigratePendingMapKey("custom:" + legacyHash, finalKey);
            MigratePendingMapKey(pendingKey, finalKey);
        });
    }
    private static byte[] ReadAllBytesShared(string path) {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if(stream.CanSeek && stream.Length is >= 0 and <= int.MaxValue) {
            int length = (int)stream.Length;
            byte[] exact = new byte[length];
            int offset = 0;
            while(offset < length) {
                int read = stream.Read(exact, offset, length - offset);
                if(read == 0) break;
                offset += read;
            }
            if(offset == length) return exact;
            byte[] trimmed = new byte[offset];
            Buffer.BlockCopy(exact, 0, trimmed, 0, offset);
            return trimmed;
        }
        using MemoryStream buffer = new();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
    private static string DecodeText(byte[] bytes) {
        if(bytes.Length == 0) return "";
        if(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        if((bytes.Length >= 2 && ((bytes[0] == 0xFF && bytes[1] == 0xFE) || (bytes[0] == 0xFE && bytes[1] == 0xFF)))
            || (bytes.Length >= 4 && bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0xFE && bytes[3] == 0xFF)) {
            using MemoryStream ms = new(bytes, false);
            using StreamReader reader = new(ms, Encoding.UTF8, true);
            return reader.ReadToEnd();
        }
        return Encoding.UTF8.GetString(bytes, 0, bytes.Length);
    }
    private static void MigratePendingMapKey(string pendingKey, string finalKey) {
        if(pendingKey == finalKey) return;
        if(playDatas.TryGetValue(pendingKey, out PlayData pending)) {
            PlayData final = For(finalKey);
            final.TotalAttempts += pending.TotalAttempts;
            if(pending.BestProgress > final.BestProgress) {
                final.BestProgress = pending.BestProgress;
                final.BestStartProgress = pending.BestStartProgress;
            }
            playDatas.Remove(pendingKey);
            dirty = true;
        }
        if(currentMapKey == pendingKey) {
            currentMapKey = finalKey;
            playDatas.TryGetValue(finalKey, out currentMapData);
            RecordChanged?.Invoke();
        }
    }
    private static string Sha256(string s) => Sha256(Encoding.UTF8.GetBytes(s));
    private static string Sha256(byte[] bytes) {
        using SHA256 sha = SHA256.Create();
        return Hex(sha.ComputeHash(bytes));
    }
    private static string Hex(byte[] hash) => string.Create(hash.Length * 2, hash, static (dst, src) => {
        const string digits = "0123456789abcdef";
        for(int i = 0; i < src.Length; i++) {
            byte b = src[i];
            dst[i * 2] = digits[b >> 4];
            dst[(i * 2) + 1] = digits[b & 0xF];
        }
    });
    private static string FilePath => Path.Combine(MainCore.Paths.RootPath, "PlayCount.json");
    private static void Load() {
        playDatas.Clear();
        currentMapKey = "";
        currentMapData = null;
        sessionAttempts = 0;
        bestObservedThisRun = 0f;
        runHadFail = false;
        runUsedAuto = false;
        runCounted = false;
        replayRun = false;
        replayRecord = null;
        dirty = false;
        try {
            string path = FilePath;
            if(!File.Exists(path)) return;
            string raw = File.ReadAllText(path);
            JObject root = JObject.Parse(raw);
            JObject maps = root["maps"] as JObject;
            if(maps == null) return;
            foreach(KeyValuePair<string, JToken> kv in maps) playDatas[kv.Key] = PlayData.Deserialize(kv.Value);
        } catch(Exception e) {
            MainCore.Log.Wrn("PlayCount load failed: " + e.Message);
        }
    }
    private static void FlushIfDirty() {
        if(dirty) Save();
    }
    private static void FlushIfDirtyAsync() {
        if(!dirty) return;
        dirty = false;
        int rev = System.Threading.Interlocked.Increment(ref saveRevision);
        string path = FilePath;
        List<(string Key, float Best, float Start, int Attempts)> snapshot = new(playDatas.Count);
        foreach(KeyValuePair<string, PlayData> kv in playDatas)
            snapshot.Add((kv.Key, kv.Value.BestProgress, kv.Value.BestStartProgress, kv.Value.TotalAttempts));
        pendingSave = Task.Run(() => {
            if(!WriteSnapshot(path, snapshot, rev)) MainThread.Enqueue(() => dirty = true);
        });
    }
    private static bool WriteSnapshot(string path, List<(string Key, float Best, float Start, int Attempts)> snapshot, int rev) {
        try {
            StringWriter sw = new(CultureInfo.InvariantCulture);
            using(JsonTextWriter writer = new(sw) { Formatting = Formatting.Indented }) {
                writer.WriteStartObject();
                writer.WritePropertyName("maps");
                writer.WriteStartObject();
                for(int i = 0; i < snapshot.Count; i++) {
                    (string key, float best, float start, int attempts) = snapshot[i];
                    writer.WritePropertyName(key);
                    writer.WriteStartObject();
                    writer.WritePropertyName(nameof(PlayData.BestProgress));
                    writer.WriteValue(best);
                    writer.WritePropertyName(nameof(PlayData.BestStartProgress));
                    writer.WriteValue(start);
                    writer.WritePropertyName(nameof(PlayData.TotalAttempts));
                    writer.WriteValue(attempts);
                    writer.WriteEndObject();
                }
                writer.WriteEndObject();
                writer.WriteEndObject();
            }
            string json = sw.ToString();
            lock(saveLock) {
                if(rev < System.Threading.Volatile.Read(ref saveRevision)) return true;
                AtomicFile.WriteAllText(path, json);
            }
            return true;
        } catch(Exception e) {
            MainCore.Log.Err("PlayCount save failed: " + e.Message);
            return false;
        }
    }
    public static void Save() {
        try {
            int rev = System.Threading.Interlocked.Increment(ref saveRevision);
            List<(string Key, float Best, float Start, int Attempts)> snapshot = new(playDatas.Count);
            foreach(KeyValuePair<string, PlayData> kv in playDatas)
                snapshot.Add((kv.Key, kv.Value.BestProgress, kv.Value.BestStartProgress, kv.Value.TotalAttempts));
            if(WriteSnapshot(FilePath, snapshot, rev)) dirty = false;
        } catch(Exception e) {
            MainCore.Log.Err("PlayCount save failed: " + e.Message);
        }
    }
    [HarmonyPatch(typeof(scnGame), "Play")]
    private static class ScnGamePlayPatch {
        private static void Postfix() {
            if(!MainCore.IsModEnabled) return;
            OnRunStart();
        }
    }
    [HarmonyPatch(typeof(StateBehaviour), "ChangeState", new[] { typeof(Enum) })]
    private static class StateChangePatch {
        private static void Postfix(Enum newState) {
            if(!MainCore.IsModEnabled) return;
            if(newState is not States state) return;
            if(replayRun) {
                if(state == States.Won) ObserveProgress(1f);
                return;
            }
            if(state == States.Fail2) OnRunDeath();
            else if(state == States.Won) OnRunClear();
        }
    }
    [HarmonyPatch]
    private static class AddHitPatch {
        private static MethodBase TargetMethod() => GameApi.AddHitTarget;
        private static void Postfix(HitMargin hit) {
            if(!MainCore.IsModEnabled) return;
            if(replayRun ? replayFailed : runHadFail) return;
            if(HitKinds.Of(hit) is HitKind.FailMiss or HitKind.FailOverload) {
                // A reconstructed miss happened earlier than the seek position.
                if(!ReplayHitReset.Rebuilding) ObserveProgress(CurrentProgress());
                if(replayRun) replayFailed = true;
                else {
                    runHadFail = true;
                    RecordChanged?.Invoke();
                }
            }
        }
    }
}
