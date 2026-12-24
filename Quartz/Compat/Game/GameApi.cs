using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Quartz.Core;
using UnityEngine;
namespace Quartz.Compat.Game;
public static partial class GameApi {
    private static class MistakesApi {
        internal static readonly Type MistakesManagerType = Refl.Type("scrMistakesManager");
        internal static readonly Refl.Member CtrlMistakes = new(typeof(scrController), "mistakesManager");
        internal static readonly Func<scrController, scrMistakesManager> CtrlMistakesFast = CtrlMistakes.BindAnyGetter<scrController, scrMistakesManager>();
        internal static readonly Refl.Member AccPercent = new(MistakesManagerType, "percentAcc");
        internal static readonly Refl.Member XAccPercent = new(MistakesManagerType, "percentXAcc");
        internal static readonly Func<scrMistakesManager, float> AccPercentFast = AccPercent.BindGetter<scrMistakesManager, float>();
        internal static readonly Func<scrMistakesManager, float> XAccPercentFast = XAccPercent.BindGetter<scrMistakesManager, float>();
    }
    private static class TrackerApi {
        internal static readonly Type MarginTrackerType = Refl.Type("scrMarginTracker");
        internal static readonly Type PlayerManagerType = Refl.Type("scrPlayerManager");
        internal static readonly Type PlayerType = Refl.Type("scrPlayer");
        internal static readonly Type TrackerType = MarginTrackerType ?? MistakesApi.MistakesManagerType;
        internal static readonly Refl.Member PlayerCountMember = new(PlayerManagerType, "playerCount");
        internal static readonly Refl.Member PlayersMember = new(PlayerManagerType, "players");
        internal static readonly Refl.Member MarginTrackerMember = new(PlayerType, "marginTracker");
        internal static readonly Refl.Member PlayerManagerMember = new(typeof(ADOBase), "playerManager");
        internal static readonly Func<int> PlayerCountFast = BindStaticGet<int>(PlayerManagerType, "playerCount");
        internal static readonly Func<object> PlayerManagerFast = BindStaticGet<object>(typeof(ADOBase), "playerManager");
        internal static readonly Func<object, Array> PlayersFast = BindGet<Array>(PlayerManagerType, "players");
        internal static readonly Func<object, object> MarginTrackerFast = BindGet<object>(PlayerType, "marginTracker");
        internal static readonly MethodInfo TrackerGetDeaths = Refl.Method(TrackerType, "GetDeaths", 0);
        internal static readonly MethodInfo TrackerGetHits = Refl.Method(TrackerType, "GetHits", 1);
        internal static readonly Func<object, int> TrackerGetDeathsFast = BindMethod0<int>(TrackerGetDeaths);
        internal static readonly Func<object, HitMargin, int> TrackerGetHitsFast = BindMethod1<HitMargin, int>(TrackerGetHits);
        internal static readonly Refl.Member TrackerCounts = new(TrackerType, "hitMarginsCount");
        internal static readonly Refl.Member TrackerMargins = new(TrackerType, "hitMargins");
        internal static readonly Refl.Member TrackerDeadTiles = new(TrackerType, "deadTiles");
        internal static readonly Refl.Member TrackerMaxXAcc = new(TrackerType, "maxPossibleXAcc");
        internal static readonly Func<object, int[]> TrackerCountsFast = BindGet<int[]>(TrackerType, "hitMarginsCount");
        internal static readonly Func<object, ICollection> TrackerMarginsFast = BindGet<ICollection>(TrackerType, "hitMargins");
        internal static readonly Func<object, int> TrackerDeadTilesFast = BindGet<int>(TrackerType, "deadTiles");
        internal static readonly Func<object, float> TrackerMaxXAccFast = BindGet<float>(TrackerType, "maxPossibleXAcc");
        internal static readonly Refl.Member TrackerXScore = new(TrackerType, "xScore");
        internal static readonly Refl.Member TrackerMaxXScore = new(TrackerType, "maxXScore");
        internal static readonly Refl.Member ShowXScorePref = new(typeof(Persistence), "showXScore");
        internal static readonly Func<object, int> TrackerXScoreFast = BindGet<int>(TrackerType, "xScore");
        internal static readonly Func<object, int> TrackerMaxXScoreFast = BindGet<int>(TrackerType, "maxXScore");
        internal static readonly Func<bool> ShowXScoreFast = BindStaticGet<bool>(typeof(Persistence), "showXScore");
    }
    private static class PlayerKeyApi {
        internal static readonly Refl.Member CtrlPlayerOne = new(typeof(scrController), "playerOne");
        internal static readonly Func<scrController, object> CtrlPlayerOneFast = CtrlPlayerOne.BindAnyGetter<scrController, object>();
        internal static readonly Type PlayerStateType = TrackerApi.PlayerType ?? typeof(scrController);
        internal static readonly Refl.Member KeyFrequencyMember = new(PlayerStateType, "keyFrequency");
        internal static readonly Refl.Member KeyTotalMember = new(PlayerStateType, "keyTotal");
        internal static readonly Refl.Member KeyLimiterOverMember = new(PlayerStateType, "keyLimiterOverCounter");
        internal static readonly Func<object, IDictionary<object, int>> KeyFrequencyFast = BindGet<IDictionary<object, int>>(PlayerStateType, "keyFrequency");
        internal static readonly Func<object, int> KeyTotalGetFast = BindGet<int>(PlayerStateType, "keyTotal");
        internal static readonly Action<object, int> KeyTotalSetFast = BindSet<int>(PlayerStateType, "keyTotal");
        internal static readonly Action<object, int> KeyLimiterOverSetFast = BindSet<int>(PlayerStateType, "keyLimiterOverCounter");
        internal static readonly MethodInfo FailByHitboxMethod = Refl.Method(PlayerStateType, "DieByHitbox", 1) ?? Refl.Method(PlayerStateType, "FailByHitbox", 1);
    }
    private static class PlanetApi {
        internal static readonly Refl.Member CtrlPlanetary = new(typeof(scrController), "planetarySystem");
        internal static readonly Func<scrController, PlanetarySystem> CtrlPlanetaryFast = CtrlPlanetary.BindAnyGetter<scrController, PlanetarySystem>();
        internal static readonly Refl.Member PlanetarySpeedMember = new(typeof(PlanetarySystem), "speed");
        internal static readonly Refl.Member CtrlSpeedMember = new(typeof(scrController), "speed");
        internal static readonly Func<PlanetarySystem, double> PlanetarySpeedFast = PlanetarySpeedMember.BindAnyGetter<PlanetarySystem, double>();
        internal static readonly Refl.Member PlanetRingMember = new(typeof(PlanetRenderer), "ring");
        internal static readonly Func<PlanetRenderer, Renderer> PlanetRingFast = PlanetRingMember.BindAnyGetter<PlanetRenderer, Renderer>();
        internal static Refl.Member PlayerPlanetarySystemMember;
        internal static Func<object, PlanetarySystem> PlayerPlanetarySystemFast;
        internal static Type PlayerPlanetarySystemOwner;
    }
    private static class EventApi {
        internal static readonly MethodInfo LevelEventGetMethod = Refl.Method(typeof(ADOFAI.LevelEvent), "Get", 1);
        internal static readonly MethodInfo LevelEventContainsMethod = Refl.Method(typeof(ADOFAI.LevelEvent), "ContainsKey", 1);
        internal static readonly Refl.Member LevelEventDataMember = new(typeof(ADOFAI.LevelEvent), "data");
        internal static readonly Func<ADOFAI.LevelEvent, string, bool> LevelEventContainsFast = Refl.BindMethod<Func<ADOFAI.LevelEvent, string, bool>>(LevelEventContainsMethod);
        internal static readonly Func<object, IDictionary> LevelEventDataFast = BindGet<IDictionary>(typeof(ADOFAI.LevelEvent), "data");
        internal static class EventGetter<T> {
            internal static readonly MethodInfo Bound = Bind();
            internal static readonly Func<ADOFAI.LevelEvent, string, T, T> Fast = Refl.BindMethod<Func<ADOFAI.LevelEvent, string, T, T>>(Bound);
            private static MethodInfo Bind() {
                try { return LevelEventGetMethod is { IsGenericMethodDefinition: true } ? LevelEventGetMethod.MakeGenericMethod(typeof(T)) : null; }
                catch(Exception e) { Diag.Ignore(e); return null; }
            }
        }
    }
    private static class HitTextApi {
        internal static readonly Type HitTextManagerType = Refl.Type("scrHitTextManager");
        internal static readonly Refl.Member ResultsReadoutMember = new(typeof(scrUIController), "txtResults");
        internal static readonly Func<object, Component> ResultsReadoutFast = BindGet<Component>(typeof(scrUIController), "txtResults");
        internal static readonly Refl.Member HitTextLabelMember = new(typeof(scrHitTextMesh), "text");
        internal static readonly Func<object, TMPro.TMP_Text> HitTextLabelFast = BindGet<TMPro.TMP_Text>(typeof(scrHitTextMesh), "text");
        internal static Refl.Member HitTextStringMember;
        internal static Action<object, string> HitTextStringSetterFast;
    }
    public static MethodBase AddHitTarget =>
        Refl.Method(TrackerApi.TrackerType, "AddHit", 1);
    internal static MethodBase TrackerResetTarget =>
        Refl.Method(TrackerApi.TrackerType, "Reset", 0);
    public static scrMistakesManager MistakesManager {
        get {
            scrController ctrl = scrController.instance;
            if(ctrl == null) return null;
            return MistakesApi.CtrlMistakesFast != null ? MistakesApi.CtrlMistakesFast(ctrl) : MistakesApi.CtrlMistakes.Get(ctrl) as scrMistakesManager;
        }
    }
    public static float PercentAcc(scrMistakesManager m) =>
        m == null ? 1f : MistakesApi.AccPercentFast != null ? MistakesApi.AccPercentFast(m) : MistakesApi.AccPercent.Get(m, 1f);
    public static float PercentXAcc(scrMistakesManager m) =>
        m == null ? 1f : MistakesApi.XAccPercentFast != null ? MistakesApi.XAccPercentFast(m) : MistakesApi.XAccPercent.Get(m, 1f);
    public static int PlayerCount() {
        if(!TrackerApi.PlayerCountMember.Exists) return 1;
        int n = TrackerApi.PlayerCountFast != null ? TrackerApi.PlayerCountFast() : TrackerApi.PlayerCountMember.Get(null, 1);
        return n < 1 ? 1 : n;
    }
    public static object Tracker(int playerID) {
        if(TrackerApi.MarginTrackerType == null)
            return playerID == 0 ? MistakesManager : null;
        object pm = TrackerApi.PlayerManagerFast != null ? TrackerApi.PlayerManagerFast() : TrackerApi.PlayerManagerMember.Get(null);
        if(pm == null) return null;
        Array players = TrackerApi.PlayersFast != null ? TrackerApi.PlayersFast(pm) : TrackerApi.PlayersMember.Get(pm) as Array;
        if(players == null || playerID < 0 || playerID >= players.Length) return null;
        object player = players.GetValue(playerID);
        if(player == null) return null;
        return TrackerApi.MarginTrackerFast != null ? TrackerApi.MarginTrackerFast(player) : TrackerApi.MarginTrackerMember.Get(player);
    }
    public static float? NativeMaxXAcc(object tracker) => tracker != null && TrackerApi.TrackerMaxXAcc.Exists
        ? (TrackerApi.TrackerMaxXAccFast != null ? TrackerApi.TrackerMaxXAccFast(tracker) : TrackerApi.TrackerMaxXAcc.Get(tracker, 1f)) : null;
    public static bool ShowXScore => TrackerApi.ShowXScorePref.Exists
        && (TrackerApi.ShowXScoreFast != null ? TrackerApi.ShowXScoreFast() : TrackerApi.ShowXScorePref.Get(null, false));
    public static int XScore(object tracker) => tracker == null ? 0 : TrackerApi.TrackerXScoreFast != null ? TrackerApi.TrackerXScoreFast(tracker) : TrackerApi.TrackerXScore.Get(tracker, 0);
    public static int MaxXScore(object tracker) => tracker == null ? 0 : TrackerApi.TrackerMaxXScoreFast != null ? TrackerApi.TrackerMaxXScoreFast(tracker) : TrackerApi.TrackerMaxXScore.Get(tracker, 0);
    public static int GetDeaths(object tracker) => tracker == null ? 0
        : TrackerApi.TrackerGetDeathsFast != null ? TrackerApi.TrackerGetDeathsFast(tracker)
        : Refl.Invoke(TrackerApi.TrackerGetDeaths, tracker) as int? ?? 0;
    public static int GetHits(object tracker, HitMargin hit) => tracker == null ? 0
        : TrackerApi.TrackerGetHitsFast != null ? TrackerApi.TrackerGetHitsFast(tracker, hit)
        : Refl.Invoke(TrackerApi.TrackerGetHits, tracker, hit) as int? ?? 0;
    public static int[] HitMarginCounts(object tracker) => tracker == null ? null : TrackerApi.TrackerCountsFast != null ? TrackerApi.TrackerCountsFast(tracker) : TrackerApi.TrackerCounts.Get(tracker) as int[];
    public static int HitMarginTotal(object tracker) {
        if(tracker == null) return -1;
        ICollection c = TrackerApi.TrackerMarginsFast != null ? TrackerApi.TrackerMarginsFast(tracker) : TrackerApi.TrackerMargins.Get(tracker) as ICollection;
        return c != null ? c.Count : -1;
    }
    public static int DeadTiles(object tracker) => tracker == null ? 0 : TrackerApi.TrackerDeadTilesFast != null ? TrackerApi.TrackerDeadTilesFast(tracker) : TrackerApi.TrackerDeadTiles.Get(tracker, 0);
    public static PlanetarySystem Planetary(scrController ctrl) {
        if(ctrl == null) return null;
        return PlanetApi.CtrlPlanetaryFast != null ? PlanetApi.CtrlPlanetaryFast(ctrl) : PlanetApi.CtrlPlanetary.Get(ctrl) as PlanetarySystem;
    }
    public static object PlayerOne() {
        scrController ctrl = scrController.instance;
        if(ctrl == null) return null;
        return PlayerKeyApi.CtrlPlayerOneFast != null ? PlayerKeyApi.CtrlPlayerOneFast(ctrl) : PlayerKeyApi.CtrlPlayerOne.Get(ctrl);
    }
    private static object PlayerState(scrController ctrl) {
        if(ctrl == null) return null;
        if(!PlayerKeyApi.CtrlPlayerOne.Exists) return ctrl;
        return PlayerKeyApi.CtrlPlayerOneFast != null ? PlayerKeyApi.CtrlPlayerOneFast(ctrl) : PlayerKeyApi.CtrlPlayerOne.Get(ctrl);
    }
    public static void RecordKeyPress(scrController ctrl, object key) {
        object state = PlayerState(ctrl);
        if(state == null) return;
        IDictionary<object, int> freq = PlayerKeyApi.KeyFrequencyFast != null ? PlayerKeyApi.KeyFrequencyFast(state) : PlayerKeyApi.KeyFrequencyMember.Get(state) as IDictionary<object, int>;
        if(freq == null) return;
        freq[key] = freq.TryGetValue(key, out int pressCount) ? pressCount + 1 : 1;
        if(PlayerKeyApi.KeyTotalGetFast != null && PlayerKeyApi.KeyTotalSetFast != null) PlayerKeyApi.KeyTotalSetFast(state, PlayerKeyApi.KeyTotalGetFast(state) + 1);
        else PlayerKeyApi.KeyTotalMember.Set(state, PlayerKeyApi.KeyTotalMember.Get(state, 0) + 1);
    }
    public static void ResetKeyLimiterOverCounter(scrController ctrl) {
        object state = PlayerState(ctrl);
        if(state == null) return;
        if(PlayerKeyApi.KeyLimiterOverSetFast != null) PlayerKeyApi.KeyLimiterOverSetFast(state, 0);
        else PlayerKeyApi.KeyLimiterOverMember.Set(state, 0);
    }
    public static bool FailByHitbox(scrController ctrl, string reason) {
        object state = PlayerState(ctrl);
        if(state == null || PlayerKeyApi.FailByHitboxMethod == null) return false;
        Refl.Invoke(PlayerKeyApi.FailByHitboxMethod, state, reason ?? "");
        return true;
    }
    public static double PlanetSpeed(scrController ctrl) {
        if(ctrl == null) return 1.0;
        if(PlanetApi.PlanetarySpeedMember.Exists && Planetary(ctrl) is PlanetarySystem ps)
            return PlanetApi.PlanetarySpeedFast != null ? PlanetApi.PlanetarySpeedFast(ps) : PlanetApi.PlanetarySpeedMember.Get(ps, 1.0);
        return PlanetApi.CtrlSpeedMember.Get(ctrl, 1.0);
    }
    public static void SetPlanetSpeed(double speed) {
        scrController ctrl = scrController.instance;
        if(ctrl == null) return;
        if(!PlanetApi.PlanetarySpeedMember.Exists) {
            PlanetApi.CtrlSpeedMember.Set(ctrl, speed);
            return;
        }
        foreach(PlanetarySystem sys in AllPlanetarySystems()) PlanetApi.PlanetarySpeedMember.Set(sys, speed);
    }
    public static IEnumerable<PlanetarySystem> AllPlanetarySystems() {
        object pm = TrackerApi.PlayerManagerFast != null ? TrackerApi.PlayerManagerFast() : TrackerApi.PlayerManagerMember.Get(null);
        IEnumerable players = pm == null ? null
            : (TrackerApi.PlayersFast != null ? TrackerApi.PlayersFast(pm) : TrackerApi.PlayersMember.Get(pm) as IEnumerable);
        if(players != null) {
            foreach(object p in players) {
                if(p == null) continue;
                Type owner = p.GetType();
                if(PlanetApi.PlayerPlanetarySystemOwner != owner) {
                    PlanetApi.PlayerPlanetarySystemMember = new Refl.Member(owner, "planetarySystem");
                    PlanetApi.PlayerPlanetarySystemFast = BindGet<PlanetarySystem>(owner, "planetarySystem");
                    PlanetApi.PlayerPlanetarySystemOwner = owner;
                }
                PlanetarySystem sys = PlanetApi.PlayerPlanetarySystemFast != null
                    ? PlanetApi.PlayerPlanetarySystemFast(p)
                    : PlanetApi.PlayerPlanetarySystemMember.Get(p) as PlanetarySystem;
                if(sys != null) yield return sys;
            }
            yield break;
        }
        if(Planetary(scrController.instance) is PlanetarySystem only) yield return only;
    }
    public static void ClearEditorPlayModePause(scnEditor editor) {
        if(editor == null) return;
        if(MiscApi.EditorPausedInPlayModeFast != null) MiscApi.EditorPausedInPlayModeFast(editor, false);
        else MiscApi.EditorPausedInPlayMode.Set(editor, false);
    }
    public static char RotateDirection(char direction, bool clockwise) {
        object op = clockwise ? RotateApi.RotateCw90Op : RotateApi.RotateCcw90Op;
        if(RotateApi.TransformCharMethod != null && op != null)
            return Refl.Invoke(RotateApi.TransformCharMethod, null, direction, op) as char? ?? direction;
        return Refl.Invoke(RotateApi.LegacyRotCharMethod, scrLevelMaker.instance, direction, clockwise) as char? ?? direction;
    }
    public static float RotateDirection(float direction, bool clockwise) {
        object op = clockwise ? RotateApi.RotateCw90Op : RotateApi.RotateCcw90Op;
        if(RotateApi.TransformFloatMethod != null && op != null)
            return Refl.Invoke(RotateApi.TransformFloatMethod, null, direction, op) as float? ?? direction;
        return Refl.Invoke(RotateApi.LegacyRotFloatMethod, scrLevelMaker.instance, direction, clockwise) as float? ?? direction;
    }
    public static MethodBase RotateCharTarget => RotateApi.TransformCharMethod ?? RotateApi.LegacyRotCharMethod;
    public static MethodBase RotateFloatTarget => RotateApi.TransformFloatMethod ?? RotateApi.LegacyRotFloatMethod;
    public static bool? ShowSteamTextInput() => MiscApi.ShowSteamTextInputMethod == null ? null : Refl.Invoke(MiscApi.ShowSteamTextInputMethod, null) as bool?;
    public static bool IsBundleLevel() => WorldApi.BundleLevelFast != null ? WorldApi.BundleLevelFast() : WorldApi.BundleLevelMember.Get(null, false);
    public static IDictionary WorldTable() => (WorldApi.WorldDataDictMember.Exists ? WorldApi.WorldDataDictMember.Get(null) : WorldApi.WorldDataMember.Get(null)) as IDictionary;
    public static int WorldLevelCount(string world) {
        IDictionary table = WorldTable();
        if(string.IsNullOrEmpty(world) || table == null || !table.Contains(world)) return -1;
        object entry = table[world];
        if(entry == null) return -1;
        WorldApi.EnsureWorldEntry(entry.GetType());
        return WorldApi.LevelCountFast != null ? WorldApi.LevelCountFast(entry) : WorldApi.LevelCountMember.Get(entry, -1);
    }
    public static bool IsInternalLevelCode(string code) {
        if(WorldApi.IsInternalLevelFast != null) return WorldApi.IsInternalLevelFast(code);
        if(WorldApi.IsInternalLevelMethod != null) return Refl.Invoke(WorldApi.IsInternalLevelMethod, null, code) is bool b && b;
        if(string.IsNullOrEmpty(code)) return false;
        int dash = code.IndexOf('-');
        string world = dash > 0 ? code[..dash] : code;
        IDictionary table = WorldTable();
        if(table == null || !table.Contains(world)) return false;
        object entry = table[world];
        if(entry == null) return false;
        WorldApi.EnsureWorldEntry(entry.GetType());
        return WorldApi.InternalLevelFast != null ? WorldApi.InternalLevelFast(entry) : WorldApi.InternalLevelMember.Get(entry, false);
    }
    public static bool LoadSceneWithTransition(WipeDirection direction) {
        object loader = WorldApi.LoaderMember.Get(null);
        MethodInfo m = loader == null ? null : Refl.Method(loader.GetType(), "LoadSceneWithTransition", 1);
        if(m != null) {
            Refl.Invoke(m, loader, direction);
            return true;
        }
        scrController ctrl = scrController.instance;
        MethodInfo start = ctrl == null ? null : Refl.Method(typeof(scrController), "StartLoadingScene", 1);
        if(start == null) return false;
        Refl.Invoke(start, ctrl, direction);
        return true;
    }
    public static KeyCode HookKeyToUnityKey(SkyHook.KeyLabel label) {
        Func<SkyHook.KeyLabel, KeyCode> bound = HookKeyApi.HookKeyToUnityKeyBound;
        if(bound != null) return bound(label);
        if(HookKeyApi.HookKeyCache.TryGetValue(label, out KeyCode cached)) return cached;
        KeyCode resolved = Refl.Invoke(HookKeyApi.HookKeyToUnityKeyMethod, null, label) as KeyCode? ?? KeyCode.None;
        HookKeyApi.HookKeyCache[label] = resolved;
        return resolved;
    }
    public static string GameString(string key) =>
        MiscApi.RdStringGetFast != null ? MiscApi.RdStringGetFast(key) ?? key
        : Refl.Invoke(MiscApi.RdStringGet, null, key) as string ?? key;
    public static AudioClip FindAudioClip(string clipName) => Refl.Invoke(MiscApi.FindOrLoadClip, AudioManager.Instance, clipName) as AudioClip;
    public static MethodBase OnDamageTarget => Refl.Method(PlayerKeyApi.PlayerStateType, "OnDamage");
    public static T EventGet<T>(ADOFAI.LevelEvent ev, string key) {
        if(ev == null) return default;
        Func<ADOFAI.LevelEvent, string, T, T> fast = EventApi.EventGetter<T>.Fast;
        if(fast != null) return fast(ev, key, default);
        return Refl.Invoke(EventApi.EventGetter<T>.Bound, ev, key) is T t ? t : default;
    }
    public static string SceneLevelSelect => WorldApi.SceneLevelSelectMember.Get(null, "scnLevelSelect");
    public static scrCamera Camera => MiscApi.CameraInstanceFast != null ? MiscApi.CameraInstanceFast() : MiscApi.CameraInstanceMember.Get(null) as scrCamera;
    public static Material FontMaterial(TMPro.TMP_Asset asset) =>
        asset == null ? null : MiscApi.FontAssetMaterialFast != null ? MiscApi.FontAssetMaterialFast(asset) : MiscApi.FontAssetMaterialMember.Get(asset) as Material;
    public static Renderer PlanetRing(PlanetRenderer renderer) =>
        renderer == null ? null : PlanetApi.PlanetRingFast != null ? PlanetApi.PlanetRingFast(renderer) : PlanetApi.PlanetRingMember.Get(renderer) as Renderer;
    public static bool TryGetRingColor(PlanetRenderer renderer, out Color color) {
        switch(PlanetRing(renderer)) {
            case LineRenderer line: color = line.startColor; return true;
            case SpriteRenderer sprite: color = sprite.color; return true;
            default: color = default; return false;
        }
    }
    public static void SetRingColor(PlanetRenderer renderer, Color color) {
        switch(PlanetRing(renderer)) {
            case LineRenderer line:
                if(line.startColor != color) line.startColor = color;
                if(line.endColor != color) line.endColor = color;
                break;
            case SpriteRenderer sprite:
                if(sprite.color != color) sprite.color = color;
                break;
        }
    }
    public static GameObject ResultsReadout(scrUIController ui) {
        if(ui == null) return null;
        Component comp = HitTextApi.ResultsReadoutFast != null ? HitTextApi.ResultsReadoutFast(ui) : HitTextApi.ResultsReadoutMember.Get(ui) as Component;
        return comp?.gameObject;
    }
    public static TMPro.TMP_Text HitTextLabel(scrHitTextMesh mesh) =>
        mesh == null ? null : HitTextApi.HitTextLabelFast != null ? HitTextApi.HitTextLabelFast(mesh) : HitTextApi.HitTextLabelMember.Get(mesh) as TMPro.TMP_Text;
    public static void ClearHitTextLabel(scrHitTextMesh mesh) {
        if(mesh == null) return;
        if(HitTextLabel(mesh) is TMPro.TMP_Text tmp) { tmp.text = ""; return; }
        object label = HitTextApi.HitTextLabelMember.Get(mesh);
        if(label == null) return;
        if(HitTextApi.HitTextStringMember == null) {
            Type labelType = label.GetType();
            HitTextApi.HitTextStringMember = new Refl.Member(labelType, "text");
            HitTextApi.HitTextStringSetterFast = BindSet<string>(labelType, "text");
        }
        if(HitTextApi.HitTextStringSetterFast != null) HitTextApi.HitTextStringSetterFast(label, "");
        else HitTextApi.HitTextStringMember.Set(label, "");
    }
    public static MethodBase MenuSpeedStartEffectTarget =>
        AccessTools.Method(typeof(ffxMenuPlanetSpeedChange), "StartEffect", new[] { typeof(scrPlanet) })
        ?? AccessTools.Method(typeof(ffxMenuPlanetSpeedChange), "StartEffect", Type.EmptyTypes)
        ?? Refl.Method(typeof(ffxMenuPlanetSpeedChange), "StartEffect");
    public static MethodBase PlanetPaletteMethod(string name) =>
        Refl.Method(typeof(PlanetarySystem), name) ?? Refl.Method(typeof(scnLevelSelect), name);
    public static bool EventHas(ADOFAI.LevelEvent ev, string key) {
        if(ev == null) return false;
        if(EventApi.LevelEventContainsFast != null) return EventApi.LevelEventContainsFast(ev, key);
        if(EventApi.LevelEventContainsMethod != null)
            return Refl.Invoke(EventApi.LevelEventContainsMethod, ev, key) is bool b && b;
        IDictionary data = EventApi.LevelEventDataFast != null ? EventApi.LevelEventDataFast(ev) : EventApi.LevelEventDataMember.Get(ev) as IDictionary;
        return data != null && data.Contains(key);
    }
    public static MethodBase CountValidKeysPressedTarget => Refl.Method(PlayerKeyApi.PlayerStateType, "CountValidKeysPressed", 0);
    public static MethodBase PlayerControlUpdateTarget => Refl.Method(PlayerKeyApi.PlayerStateType, "Simulated_PlayerControl_Update");
    public static MethodBase ShowHitTextTarget => Refl.Method(HitTextApi.HitTextManagerType, "ShowHitText");
    public static MethodBase LegacyShowHitTextTarget => HitTextApi.HitTextManagerType != null ? null : Refl.Method(typeof(scrController), "ShowHitText", 3);
    public static MethodBase SwitchChosenTarget => Refl.Method(typeof(scrPlanet), "SwitchChosen", 0);
    public static bool HasCalibrationScreen => CalibrationApi.CalibrationType != null;
    public static MethodBase CalibrationMethod(string name) => Refl.Method(CalibrationApi.CalibrationType, name);
    public static object CalibrationOffsets(object screen) =>
        CalibrationApi.CalibrationOffsetsFast != null ? CalibrationApi.CalibrationOffsetsFast(screen) : CalibrationApi.CalibrationOffsetsMember.Get(screen);
    public static bool CalibrationDone(object screen) =>
        CalibrationApi.CalibrationDoneFast != null ? CalibrationApi.CalibrationDoneFast(screen) : CalibrationApi.CalibrationDoneMember.Get(screen, false);
    public static double AverageOffset(object listOffsets, out int count) {
        count = 0;
        if(listOffsets is not IEnumerable items) return 0.0;
        double sum = 0.0;
        foreach(object item in items) {
            if(item == null) continue;
            if(item is double d) {
                sum += d;
            } else {
                CalibrationApi.EnsureOffsetItem(item.GetType());
                sum += CalibrationApi.OffsetFast != null ? CalibrationApi.OffsetFast(item) : CalibrationApi.OffsetMember.Get(item, 0.0);
            }
            count++;
        }
        return count == 0 ? 0.0 : sum / count;
    }
    public static bool AsyncKeyboardActive() {
        object input = InputApi.AsyncKeyboardFast != null ? InputApi.AsyncKeyboardFast() : InputApi.AsyncKeyboardMember.Get(null);
        if(input == null) return false;
        return InputApi.InputActiveFast != null && input is RDInputType typed ? InputApi.InputActiveFast(typed) : InputApi.InputActiveMember.Get(input, false);
    }
    public static void MainPressKeys(List<AnyKeyCode> into) {
        into.Clear();
        if(InputApi.MainPressKeysFill != null) {
            InputApi.MainPressKeysFill(into);
            return;
        }
        List<AnyKeyCode> keys = InputApi.MainPressKeysReturn?.Invoke();
        if(keys != null) into.AddRange(keys);
    }
    public static void LogDetectedVersion() =>
        MainCore.Log.Msg($"[Compat] ADOFAI {GameVersion.DisplayRelease}"
            + (GameVersion.IsLegacy ? " — legacy (pre-3.0) game API" : " — current game API"));
}
