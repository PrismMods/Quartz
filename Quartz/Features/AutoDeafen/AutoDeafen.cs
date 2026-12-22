using HarmonyLib;
using Quartz.Async;
using Quartz.Core;
using Quartz.Game;
using Quartz.Game.Stats;
using Quartz.IO;
using MonsterLove.StateMachine;
using UnityEngine;
namespace Quartz.Features.AutoDeafen;
public static class AutoDeafen {
    public static SettingsFile<AutoDeafenSettings> ConfMgr { get; private set; }
    public static AutoDeafenSettings Conf => ConfMgr?.Data;
    private static DiscordRpc rpc;
    private static string configClientId;
    private static string configToken;
    private static bool desiredDeaf;
    private static string status = "off";
    private static bool suppressUntilRestart;
    private static bool runStartCaptured;
    private static bool startedFromFirstTile;
    private static bool stopped;
    private static string cachedRawToken;
    private static string cachedTrimmedToken = "";
    private const string TutorialUrl = "https://www.youtube.com/watch?v=1q4gB0ArypQ";
    private const int MaxTokenLength = 4096;
    private static string TokenPath => Path.Combine(MainCore.Paths.RootPath, "DiscordAccessToken.secret");
    public static void EnsureConf() {
        if(ConfMgr != null) return;
        ConfMgr = SettingsFile<AutoDeafenSettings>.Loaded("AutoDeafen.json");
        LoadAccessToken();
        EnsureTicker();
    }
    public static void Save() {
        SyncTicker();
        ConfMgr?.RequestSave();
    }
    public static bool ShortcutSupported =>
        Application.platform == RuntimePlatform.WindowsPlayer
        || Application.platform == RuntimePlatform.WindowsEditor;
    public static string EffectiveMode =>
        Conf != null && Conf.IsDiscord && VoiceDeafen.Registered ? AutoDeafenSettings.ModeDiscord
        : ShortcutSupported && Conf != null && Conf.IsShortcut ? AutoDeafenSettings.ModeShortcut
        : AutoDeafenSettings.ModeBot;
    public static string Status {
        get {
            if(EffectiveMode == AutoDeafenSettings.ModeShortcut) {
                string shortcut = Word("shortcut") + " " + ChordText();
                return desiredDeaf ? shortcut + " / " + Word("deaf") : shortcut;
            }
            if(EffectiveMode == AutoDeafenSettings.ModeDiscord) return Word("discord") + ": " + Word(VoiceDeafen.Status);
            string rpcStatus = rpc != null ? rpc.Status : status;
            string oauthStatus = DiscordOAuthServer.Status;
            if(TrimmedToken().Length > 0 && !DiscordOAuthServer.Running) oauthStatus = "authorized";
            string combined = Word(oauthStatus) + " / " + Word(rpcStatus);
            return desiredDeaf ? combined + " / " + Word("deaf") : combined;
        }
    }
    // A status in the menu's language, its key made from its English (AD_STATUS_OAUTH_OFF). What follows ": " (an error's own
    // text) or "listening" (the port) stays as it is, and so does a status with no key.
    private static string Word(string status) {
        const string listening = "oauth listening";
        int cut = status.StartsWith(listening, StringComparison.Ordinal) ? listening.Length : status.IndexOf(": ", StringComparison.Ordinal);
        string head = cut < 0 ? status : status[..cut];
        return MainCore.Tr.Get("AD_STATUS_" + head.Replace(' ', '_').ToUpperInvariant(), head) + status[head.Length..];
    }
    public static string ChordText() {
        if(Conf == null) return "";
        System.Text.StringBuilder sb = new();
        if(Conf.ShortcutCtrl) sb.Append("Ctrl+");
        if(Conf.ShortcutShift) sb.Append("Shift+");
        if(Conf.ShortcutAlt) sb.Append("Alt+");
        if(Conf.ShortcutMeta) sb.Append(Keybind.IsMac ? "Cmd+" : "Win+");
        sb.Append(Keybind.KeyName((KeyCode)Conf.ShortcutKey));
        return sb.ToString();
    }
    private static void Tick(float progress01) {
        EnsureConf();
        if(!MainCore.IsModEnabled || !Conf.Enabled) {
            Stop();
            status = "off";
            if(ticker != null && ticker.enabled) ticker.enabled = false;
            return;
        }
        stopped = false;
        Conf.DeafenAtPercent = Mathf.Clamp(Conf.DeafenAtPercent, 0f, 100f);
        if(EffectiveMode != AutoDeafenSettings.ModeBot) {
            if(rpc != null) StopRpc();
            if(DiscordOAuthServer.Running) DiscordOAuthServer.Stop();
        } else {
            string token = TrimmedToken();
            if(token.Length == 0) {
                StopRpc();
                status = "waiting for authorization";
                return;
            }
            string clientId = DiscordOAuthServer.ClientId;
            if(rpc == null
               || !string.Equals(configClientId, clientId, StringComparison.Ordinal)
               || !string.Equals(configToken, token, StringComparison.Ordinal)) {
                Restart(clientId, token);
            }
        }
        if(progress01 >= 0f && !runStartCaptured) {
            startedFromFirstTile = ProgressTracker.IsFirstTileRunStart();
            runStartCaptured = true;
        }
        bool eligibleStart = !Conf.OnlyFromStart || (runStartCaptured && startedFromFirstTile);
        bool shouldDeaf = !suppressUntilRestart
            && progress01 >= 0f
            && InRealPlay()
            && eligibleStart
            && !(Conf.SkipWhenAuto && Autoplaying)
            && Mathf.Clamp01(progress01) * 100f >= Conf.DeafenAtPercent;
        if(shouldDeaf != desiredDeaf) {
            desiredDeaf = shouldDeaf;
            ApplyDeaf(shouldDeaf);
            MainCore.Log.Msg("[AutoDeafen] desired deaf = " + shouldDeaf);
        }
    }
    private static void ApplyDeaf(bool deaf) {
        if(EffectiveMode == AutoDeafenSettings.ModeShortcut) {
            NativeKeySender.SendChord(
                Conf.ShortcutCtrl, Conf.ShortcutShift, Conf.ShortcutAlt, Conf.ShortcutMeta,
                (KeyCode)Conf.ShortcutKey
            );
        } else if(EffectiveMode == AutoDeafenSettings.ModeDiscord) {
            VoiceDeafen.SetDeaf(deaf);
        } else {
            rpc?.SetDeaf(deaf);
        }
    }
    private const int InjectBypassWindowMs = 150;
    private const int InjectGuardWindowMs = 400;
    private static volatile int injectBypassUntil;
    private static volatile int injectGuardUntil;
    private static readonly HashSet<KeyCode> injectedKeys = [];
    public static bool InjectBypassActive =>
        injectBypassUntil != 0 && Environment.TickCount - injectBypassUntil <= 0;
    public static bool InjectGuardActive =>
        injectGuardUntil != 0 && Environment.TickCount - injectGuardUntil <= 0;
    public static bool IsInjectedKey(KeyCode key) =>
        InjectGuardActive && injectedKeys.Contains(key);
    internal static void MarkInject(IEnumerable<KeyCode> normalizedKeys) {
        injectedKeys.Clear();
        foreach(KeyCode k in normalizedKeys) injectedKeys.Add(k);
        int now = Environment.TickCount;
        injectBypassUntil = now + InjectBypassWindowMs;
        injectGuardUntil = now + InjectGuardWindowMs;
    }
    private static void OnRunReset() {
        suppressUntilRestart = false;
        runStartCaptured = false;
        Undeafen();
    }
    private static void OnRunEnded() {
        suppressUntilRestart = true;
        Undeafen();
    }
    private static void OnRunHide() => OnRunEnded();
    private static void Undeafen() {
        if(!desiredDeaf) return;
        desiredDeaf = false;
        try { ApplyDeaf(false); } catch(Exception e) { Diag.Ignore(e); }
    }
    public static void Stop() {
        if(ticker != null && ticker.enabled) ticker.enabled = false;
        if(stopped) return;
        stopped = true;
        Undeafen();
        if(rpc != null) StopRpc();
        DiscordOAuthServer.Stop();
        desiredDeaf = false;
        configClientId = null;
        configToken = null;
        suppressUntilRestart = false;
        runStartCaptured = false;
        startedFromFirstTile = false;
    }
    public static void OpenAuthorizeUrl() {
        EnsureConf();
        stopped = false;
        DiscordOAuthServer.OpenAuthorizeUrl();
    }
    public static void OpenTutorial() => DiscordOAuthServer.OpenUrl(TutorialUrl);
    public static string AuthorizeUrl() {
        EnsureConf();
        stopped = false;
        return DiscordOAuthServer.AuthorizeUrl();
    }
    public static void CopyAuthorizeUrl() {
        EnsureConf();
        stopped = false;
        DiscordOAuthServer.CopyAuthorizeUrl();
    }
    public static void Unlink() {
        Stop();
        EnsureConf();
        Conf.DiscordAccessToken = "";
        try {
            if(File.Exists(TokenPath)) File.Delete(TokenPath);
            status = "unlinked";
        } catch(Exception e) {
            status = "unlink failed";
            MainCore.Log.Err("[AutoDeafen] couldn't remove stored Discord token: " + e.Message);
        }
    }
    private static bool InRealPlay() {
        try { return scnGame.instance != null; }
        catch(Exception e) { Diag.Ignore(e); return false; }
    }
    private static bool Autoplaying {
        get { try { return RDC.auto; } catch(Exception e) { Diag.Ignore(e); return false; } }
    }
    private static void Restart(string clientId, string token) {
        StopRpc();
        configClientId = clientId;
        configToken = token;
        status = "starting";
        rpc = new DiscordRpc(clientId, token);
        rpc.Start();
    }
    private static void StopRpc() {
        if(rpc == null) return;
        try { rpc.SetDeaf(false); } catch(Exception e) { Diag.Ignore(e); }
        try { rpc.Stop(); } catch(Exception e) { Diag.Ignore(e); }
        rpc = null;
        desiredDeaf = false;
        configClientId = null;
        configToken = null;
    }
    internal static void SaveAccessToken(string token) {
        token = Trim(token);
        if(token.Length == 0 || token.Length > MaxTokenLength || Conf == null) return;
        MainThread.Enqueue(() => {
            if(Conf == null || string.Equals(Conf.DiscordAccessToken, token, StringComparison.Ordinal)) return;
            try {
                AtomicFile.WriteAllText(TokenPath, token);
                Conf.DiscordAccessToken = token;
                SyncTicker();
            } catch(Exception e) {
                MainCore.Log.Err("[AutoDeafen] couldn't store Discord token: " + e.Message);
            }
        });
    }
    private static void LoadAccessToken() {
        AutoDeafenSettings conf = Conf;
        if(conf == null) return;
        string legacy = Trim(conf.LegacyDiscordAccessToken);
        bool migrated = false;
        try {
            string persisted = "";
            if(File.Exists(TokenPath)) {
                FileInfo info = new(TokenPath);
                if(info.Length > MaxTokenLength) throw new IOException("stored token exceeds size limit");
                persisted = Trim(File.ReadAllText(TokenPath));
            }
            if(persisted.Length > MaxTokenLength) throw new IOException("stored token exceeds size limit");
            if(persisted.Length > 0) {
                conf.DiscordAccessToken = persisted;
            } else if(legacy.Length > 0 && legacy.Length <= MaxTokenLength) {
                AtomicFile.WriteAllText(TokenPath, legacy);
                conf.DiscordAccessToken = legacy;
                migrated = true;
            }
            if(legacy.Length > 0 && (persisted.Length > 0 || migrated)) ConfMgr?.Save();
        } catch(Exception e) {
            MainCore.Log.Err("[AutoDeafen] couldn't load stored Discord token: " + e.Message);
        } finally {
            conf.LegacyDiscordAccessToken = "";
        }
    }
    private static string Trim(string value) => (value ?? "").Trim();
    private static string TrimmedToken() {
        string raw = Conf?.DiscordAccessToken;
        if(ReferenceEquals(raw, cachedRawToken)) return cachedTrimmedToken;
        cachedRawToken = raw;
        return cachedTrimmedToken = Trim(raw);
    }
    private static Ticker ticker;
    private static void EnsureTicker() {
        if(ticker == null && MainCore.Root != null)
            ticker = MainCore.Root.AddComponent<Ticker>();
        if(ticker != null) {
            bool want = MainCore.IsModEnabled && Conf != null && Conf.Enabled;
            if(ticker.enabled != want) ticker.enabled = want;
        }
    }
    internal static void SyncTicker() {
        EnsureTicker();
        if(ticker == null) return;
        bool want = MainCore.IsModEnabled && Conf != null && Conf.Enabled;
        if(ticker.enabled != want) ticker.enabled = want;
        if(want) {
            stopped = false;
        } else {
            Stop();
            status = "off";
        }
    }
    private sealed class Ticker : MonoBehaviour {
        private void Update() {
            float progress = GameStats.InGame ? Mathf.Clamp01(GameStats.Progress) : -1f;
            Tick(progress);
        }
    }
    [HarmonyPatch(typeof(scnGame), "Play")]
    private static class RunStartPatch {
        private static void Postfix() {
            if(MainCore.IsModEnabled) OnRunReset();
        }
    }
    [HarmonyPatch(typeof(StateBehaviour), "ChangeState", new[] { typeof(Enum) })]
    private static class RunEndPatch {
        private static void Postfix(Enum newState) {
            if(!MainCore.IsModEnabled || newState is not States state) return;
            if(state == States.Fail || state == States.Fail2 || state == States.Won) OnRunEnded();
        }
    }
    [HarmonyPatch(typeof(scrPlayer), nameof(scrPlayer.Die))]
    private static class PlayerDeathPatch {
        private static void Postfix() {
            if(MainCore.IsModEnabled) OnRunEnded();
        }
    }
    [HarmonyPatch(typeof(scrController), "StartLoadingScene")]
    private static class RunHidePatch {
        private static void Postfix() {
            if(MainCore.IsModEnabled) OnRunHide();
        }
    }
}
