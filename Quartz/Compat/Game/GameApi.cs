using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Quartz.Core;
using UnityEngine;
namespace Quartz.Compat.Game;
public static class GameApi {
    private static readonly Type MarginTrackerType = Refl.Type("scrMarginTracker");
    private static readonly Type MistakesManagerType = Refl.Type("scrMistakesManager");
    private static readonly Type PlayerManagerType = Refl.Type("scrPlayerManager");
    private static readonly Refl.Member CtrlMistakes = new(typeof(scrController), "mistakesManager");
    private static readonly Refl.Member CtrlPlanetary = new(typeof(scrController), "planetarySystem");
    private static readonly Refl.Member CtrlPlayerOne = new(typeof(scrController), "playerOne");
    private static readonly Func<scrController, scrMistakesManager> CtrlMistakesFast = CtrlMistakes.BindAnyGetter<scrController, scrMistakesManager>();
    private static readonly Func<scrController, PlanetarySystem> CtrlPlanetaryFast = CtrlPlanetary.BindAnyGetter<scrController, PlanetarySystem>();
    private static readonly Refl.Member AccPercent = new(MistakesManagerType, "percentAcc");
    private static readonly Refl.Member XAccPercent = new(MistakesManagerType, "percentXAcc");
    private static readonly Refl.Member PlayerCountMember = new(PlayerManagerType, "playerCount");
    private static readonly Refl.Member PlayersMember = new(PlayerManagerType, "players");
    private static readonly Refl.Member MarginTrackerMember = new(Refl.Type("scrPlayer"), "marginTracker");
    private static readonly Refl.Member PlayerManagerMember = new(typeof(ADOBase), "playerManager");
    public static MethodBase AddHitTarget =>
        Refl.Method(MarginTrackerType ?? MistakesManagerType, "AddHit", 1);
    public static scrMistakesManager MistakesManager {
        get {
            scrController ctrl = scrController.instance;
            if(ctrl == null) return null;
            return CtrlMistakesFast != null ? CtrlMistakesFast(ctrl) : CtrlMistakes.Get(ctrl) as scrMistakesManager;
        }
    }
    private static readonly Func<scrMistakesManager, float> AccPercentFast = AccPercent.BindGetter<scrMistakesManager, float>();
    private static readonly Func<scrMistakesManager, float> XAccPercentFast = XAccPercent.BindGetter<scrMistakesManager, float>();
    public static float PercentAcc(scrMistakesManager m) =>
        m == null ? 1f : AccPercentFast != null ? AccPercentFast(m) : AccPercent.Get(m, 1f);
    public static float PercentXAcc(scrMistakesManager m) =>
        m == null ? 1f : XAccPercentFast != null ? XAccPercentFast(m) : XAccPercent.Get(m, 1f);
    private static readonly Func<int> PlayerCountFast = BindStaticGet<int>(PlayerManagerType, "playerCount");
    private static readonly Func<object> PlayerManagerFast = BindStaticGet<object>(typeof(ADOBase), "playerManager");
    private static readonly Func<object, Array> PlayersFast = BindGet<Array>(PlayerManagerType, "players");
    private static readonly Func<object, object> MarginTrackerFast = BindGet<object>(Refl.Type("scrPlayer"), "marginTracker");
    public static int PlayerCount() {
        if(!PlayerCountMember.Exists) return 1;
        int n = PlayerCountFast != null ? PlayerCountFast() : PlayerCountMember.Get(null, 1);
        return n < 1 ? 1 : n;
    }
    public static object Tracker(int playerID) {
        if(MarginTrackerType == null)
            return playerID == 0 ? MistakesManager : null;
        object pm = PlayerManagerFast != null ? PlayerManagerFast() : PlayerManagerMember.Get(null);
        if(pm == null) return null;
        Array players = PlayersFast != null ? PlayersFast(pm) : PlayersMember.Get(pm) as Array;
        if(players == null || playerID < 0 || playerID >= players.Length) return null;
        object player = players.GetValue(playerID);
        if(player == null) return null;
        return MarginTrackerFast != null ? MarginTrackerFast(player) : MarginTrackerMember.Get(player);
    }
    private static readonly Type TrackerType = MarginTrackerType ?? MistakesManagerType;
    private static readonly MethodInfo TrackerGetDeaths = Refl.Method(TrackerType, "GetDeaths", 0);
    private static readonly MethodInfo TrackerGetHits = Refl.Method(TrackerType, "GetHits", 1);
    private static readonly Refl.Member TrackerCounts = new(TrackerType, "hitMarginsCount");
    private static readonly Refl.Member TrackerMargins = new(TrackerType, "hitMargins");
    private static readonly Refl.Member TrackerDeadTiles = new(TrackerType, "deadTiles");
    private static readonly Refl.Member TrackerMaxXAcc = new(TrackerType, "maxPossibleXAcc");
    private static readonly Func<object, int[]> TrackerCountsFast = BindGet<int[]>(TrackerType, "hitMarginsCount");
    private static readonly Func<object, ICollection> TrackerMarginsFast = BindGet<ICollection>(TrackerType, "hitMargins");
    private static readonly Func<object, int> TrackerDeadTilesFast = BindGet<int>(TrackerType, "deadTiles");
    private static readonly Func<object, float> TrackerMaxXAccFast = BindGet<float>(TrackerType, "maxPossibleXAcc");
    public static float? NativeMaxXAcc(object tracker) => tracker != null && TrackerMaxXAcc.Exists
        ? (TrackerMaxXAccFast != null ? TrackerMaxXAccFast(tracker) : TrackerMaxXAcc.Get(tracker, 1f)) : null;
    private static readonly Refl.Member TrackerXScore = new(TrackerType, "xScore");
    private static readonly Refl.Member TrackerMaxXScore = new(TrackerType, "maxXScore");
    private static readonly Refl.Member ShowXScorePref = new(typeof(Persistence), "showXScore");
    private static readonly Func<object, int> TrackerXScoreFast = BindGet<int>(TrackerType, "xScore");
    private static readonly Func<object, int> TrackerMaxXScoreFast = BindGet<int>(TrackerType, "maxXScore");
    private static readonly Func<bool> ShowXScoreFast = BindStaticGet<bool>(typeof(Persistence), "showXScore");
    public static bool ShowXScore => ShowXScorePref.Exists && (ShowXScoreFast != null ? ShowXScoreFast() : ShowXScorePref.Get(null, false));
    public static int XScore(object tracker) => tracker == null ? 0 : TrackerXScoreFast != null ? TrackerXScoreFast(tracker) : TrackerXScore.Get(tracker, 0);
    public static int MaxXScore(object tracker) => tracker == null ? 0 : TrackerMaxXScoreFast != null ? TrackerMaxXScoreFast(tracker) : TrackerMaxXScore.Get(tracker, 0);
    public static int GetDeaths(object tracker) => tracker == null ? 0 : Refl.Invoke(TrackerGetDeaths, tracker) as int? ?? 0;
    public static int GetHits(object tracker, HitMargin hit) => tracker == null ? 0 : Refl.Invoke(TrackerGetHits, tracker, hit) as int? ?? 0;
    public static int[] HitMarginCounts(object tracker) => tracker == null ? null : TrackerCountsFast != null ? TrackerCountsFast(tracker) : TrackerCounts.Get(tracker) as int[];
    public static int HitMarginTotal(object tracker) {
        if(tracker == null) return -1;
        ICollection c = TrackerMarginsFast != null ? TrackerMarginsFast(tracker) : TrackerMargins.Get(tracker) as ICollection;
        return c != null ? c.Count : -1;
    }
    public static int DeadTiles(object tracker) => tracker == null ? 0 : TrackerDeadTilesFast != null ? TrackerDeadTilesFast(tracker) : TrackerDeadTiles.Get(tracker, 0);
    public static PlanetarySystem Planetary(scrController ctrl) {
        if(ctrl == null) return null;
        return CtrlPlanetaryFast != null ? CtrlPlanetaryFast(ctrl) : CtrlPlanetary.Get(ctrl) as PlanetarySystem;
    }
    private static readonly Func<scrController, object> CtrlPlayerOneFast = CtrlPlayerOne.BindAnyGetter<scrController, object>();
    public static object PlayerOne() {
        scrController ctrl = scrController.instance;
        if(ctrl == null) return null;
        return CtrlPlayerOneFast != null ? CtrlPlayerOneFast(ctrl) : CtrlPlayerOne.Get(ctrl);
    }
    private static object PlayerState(scrController ctrl) {
        if(ctrl == null) return null;
        if(!CtrlPlayerOne.Exists) return ctrl;
        return CtrlPlayerOneFast != null ? CtrlPlayerOneFast(ctrl) : CtrlPlayerOne.Get(ctrl);
    }
    private static readonly Type PlayerStateType = Refl.Type("scrPlayer") ?? typeof(scrController);
    private static readonly Refl.Member KeyFrequencyMember = new(PlayerStateType, "keyFrequency");
    private static readonly Refl.Member KeyTotalMember = new(PlayerStateType, "keyTotal");
    private static readonly Refl.Member KeyLimiterOverMember = new(PlayerStateType, "keyLimiterOverCounter");
    private static readonly Func<object, IDictionary<object, int>> KeyFrequencyFast = BindGet<IDictionary<object, int>>(PlayerStateType, "keyFrequency");
    private static readonly Func<object, int> KeyTotalGetFast = BindGet<int>(PlayerStateType, "keyTotal");
    private static readonly Action<object, int> KeyTotalSetFast = BindSet<int>(PlayerStateType, "keyTotal");
    private static readonly Action<object, int> KeyLimiterOverSetFast = BindSet<int>(PlayerStateType, "keyLimiterOverCounter");
    public static void RecordKeyPress(scrController ctrl, object key) {
        object state = PlayerState(ctrl);
        if(state == null) return;
        IDictionary<object, int> freq = KeyFrequencyFast != null ? KeyFrequencyFast(state) : KeyFrequencyMember.Get(state) as IDictionary<object, int>;
        if(freq == null) return;
        freq[key] = freq.TryGetValue(key, out int pressCount) ? pressCount + 1 : 1;
        if(KeyTotalGetFast != null && KeyTotalSetFast != null) KeyTotalSetFast(state, KeyTotalGetFast(state) + 1);
        else KeyTotalMember.Set(state, KeyTotalMember.Get(state, 0) + 1);
    }
    public static void ResetKeyLimiterOverCounter(scrController ctrl) {
        object state = PlayerState(ctrl);
        if(state == null) return;
        if(KeyLimiterOverSetFast != null) KeyLimiterOverSetFast(state, 0);
        else KeyLimiterOverMember.Set(state, 0);
    }
    private static readonly MethodInfo FailByHitboxMethod = Refl.Method(PlayerStateType, "DieByHitbox", 1) ?? Refl.Method(PlayerStateType, "FailByHitbox", 1);
    public static bool FailByHitbox(scrController ctrl, string reason) {
        object state = PlayerState(ctrl);
        if(state == null || FailByHitboxMethod == null) return false;
        Refl.Invoke(FailByHitboxMethod, state, reason ?? "");
        return true;
    }
    private static readonly Refl.Member PlanetarySpeedMember = new(typeof(PlanetarySystem), "speed");
    private static readonly Refl.Member CtrlSpeedMember = new(typeof(scrController), "speed");
    private static readonly Func<PlanetarySystem, double> PlanetarySpeedFast = PlanetarySpeedMember.BindAnyGetter<PlanetarySystem, double>();
    public static double PlanetSpeed(scrController ctrl) {
        if(ctrl == null) return 1.0;
        if(PlanetarySpeedMember.Exists && Planetary(ctrl) is PlanetarySystem ps)
            return PlanetarySpeedFast != null ? PlanetarySpeedFast(ps) : PlanetarySpeedMember.Get(ps, 1.0);
        return CtrlSpeedMember.Get(ctrl, 1.0);
    }
    public static void SetPlanetSpeed(double speed) {
        scrController ctrl = scrController.instance;
        if(ctrl == null) return;
        if(!PlanetarySpeedMember.Exists) {
            CtrlSpeedMember.Set(ctrl, speed);
            return;
        }
        foreach(PlanetarySystem sys in AllPlanetarySystems()) PlanetarySpeedMember.Set(sys, speed);
    }
    private static Refl.Member playerPlanetarySystemMember;
    private static Type playerPlanetarySystemOwner;
    public static IEnumerable<PlanetarySystem> AllPlanetarySystems() {
        object pm = PlayerManagerMember.Get(null);
        if(pm != null && PlayersMember.Get(pm) is IEnumerable players) {
            foreach(object p in players) {
                if(p == null) continue;
                Type owner = p.GetType();
                if(playerPlanetarySystemMember == null || playerPlanetarySystemOwner != owner) {
                    playerPlanetarySystemMember = new Refl.Member(owner, "planetarySystem");
                    playerPlanetarySystemOwner = owner;
                }
                if(playerPlanetarySystemMember.Get(p) is PlanetarySystem sys) yield return sys;
            }
            yield break;
        }
        if(Planetary(scrController.instance) is PlanetarySystem only) yield return only;
    }
    private static readonly Refl.Member EditorPausedInPlayMode = new(typeof(scnEditor), "pausedInPlayMode");
    public static void ClearEditorPlayModePause(scnEditor editor) => EditorPausedInPlayMode.Set(editor, false);
    private static readonly Type FloorHelperType = Refl.Type("FloorHelper");
    private static readonly MethodInfo TransformCharMethod = FindTransform(typeof(char));
    private static readonly MethodInfo TransformFloatMethod = FindTransform(typeof(float));
    private static readonly object RotateCw90Op = TransformOperation("ClockwiseRotation90");
    private static readonly object RotateCcw90Op = TransformOperation("ClockwiseRotation270");
    private static readonly MethodInfo LegacyRotCharMethod = FindLegacyRot(typeof(char));
    private static readonly MethodInfo LegacyRotFloatMethod = FindLegacyRot(typeof(float));
    private static MethodInfo FindTransform(Type directionType) => FindByFirstArg(FloorHelperType, "Transform", directionType, 2);
    private static MethodInfo FindLegacyRot(Type directionType) => FindByFirstArg(typeof(scrLevelMaker), "GetRotDirection", directionType, 2);
    private static MethodInfo FindByFirstArg(Type owner, string name, Type firstArg, int argCount) {
        if(owner == null) return null;
        try {
            foreach(MethodInfo m in owner.GetMethods(Refl.Any)) {
                if(m.Name != name) continue;
                ParameterInfo[] ps = m.GetParameters();
                if(ps.Length == argCount && ps[0].ParameterType == firstArg) return m;
            }
        } catch(Exception e) { Diag.Ignore(e); }
        return null;
    }
    private static object TransformOperation(string name) {
        try {
            Type op = FloorHelperType?.GetNestedType("TransformOperation", Refl.Any);
            return op is { IsEnum: true } ? Enum.Parse(op, name) : null;
        } catch(Exception e) { Diag.Ignore(e); return null; }
    }
    public static char RotateDirection(char direction, bool clockwise) {
        object op = clockwise ? RotateCw90Op : RotateCcw90Op;
        if(TransformCharMethod != null && op != null)
            return Refl.Invoke(TransformCharMethod, null, direction, op) as char? ?? direction;
        return Refl.Invoke(LegacyRotCharMethod, scrLevelMaker.instance, direction, clockwise)
            as char? ?? direction;
    }
    public static float RotateDirection(float direction, bool clockwise) {
        object op = clockwise ? RotateCw90Op : RotateCcw90Op;
        if(TransformFloatMethod != null && op != null)
            return Refl.Invoke(TransformFloatMethod, null, direction, op) as float? ?? direction;
        return Refl.Invoke(LegacyRotFloatMethod, scrLevelMaker.instance, direction, clockwise)
            as float? ?? direction;
    }
    public static MethodBase RotateCharTarget => TransformCharMethod ?? LegacyRotCharMethod;
    public static MethodBase RotateFloatTarget => TransformFloatMethod ?? LegacyRotFloatMethod;
    private static readonly MethodInfo ShowSteamTextInputMethod = Refl.Method(
        Refl.Type("ADOFAI.SteamIntegration.SteamWorkshop") ?? Refl.Type("SteamWorkshop"), "ShowTextInput", 0);
    public static bool? ShowSteamTextInput() => ShowSteamTextInputMethod == null ? null : Refl.Invoke(ShowSteamTextInputMethod, null) as bool?;
    private static readonly Refl.Member BundleLevelMember = new(typeof(ADOBase), "isBundleLevel");
    public static bool IsBundleLevel() => BundleLevelMember.Get(null, false);
    private static readonly Refl.Member WorldDataMember = new(Refl.Type("GCNS"), "worldData");
    private static readonly Refl.Member WorldDataDictMember = new(Refl.Type("WorldData"), "dict");
    public static IDictionary WorldTable() => (WorldDataDictMember.Exists ? WorldDataDictMember.Get(null) : WorldDataMember.Get(null)) as IDictionary;
    public static int WorldLevelCount(string world) {
        IDictionary table = WorldTable();
        if(string.IsNullOrEmpty(world) || table == null || !table.Contains(world)) return -1;
        object entry = table[world];
        return entry == null ? -1 : new Refl.Member(entry.GetType(), "levelCount").Get(entry, -1);
    }
    public static bool IsInternalLevelCode(string code) {
        MethodInfo direct = Refl.Method(typeof(scrController), "IsWorldAndLevelInternalLevel", 1);
        if(direct != null) return Refl.Invoke(direct, null, code) is bool b && b;
        if(string.IsNullOrEmpty(code)) return false;
        int dash = code.IndexOf('-');
        string world = dash > 0 ? code[..dash] : code;
        IDictionary table = WorldTable();
        if(table == null || !table.Contains(world)) return false;
        object entry = table[world];
        return entry != null && new Refl.Member(entry.GetType(), "internalLevel").Get(entry, false);
    }
    private static readonly Refl.Member LoaderMember = new(typeof(ADOBase), "loader");
    public static bool LoadSceneWithTransition(WipeDirection direction) {
        object loader = LoaderMember.Get(null);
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
    private static readonly MethodInfo HookKeyToUnityKeyMethod = ResolveHookKeyMapper();
    private static readonly Func<SkyHook.KeyLabel, KeyCode> HookKeyToUnityKeyBound =
        Refl.BindMethod<Func<SkyHook.KeyLabel, KeyCode>>(HookKeyToUnityKeyMethod);
    private static readonly ConcurrentDictionary<SkyHook.KeyLabel, KeyCode> HookKeyCache = new();
    private static MethodInfo ResolveHookKeyMapper() {
        try {
            Assembly skyhook = typeof(SkyHook.SkyHookManager).Assembly;
            Type t = skyhook.GetType("SkyHook.SkyHookKeyMapper") ?? skyhook.GetType("SkyHook.AsyncKeyMapper");
            return Refl.Method(t, "SkyHookKeyToUnityKey", 1) ?? Refl.Method(t, "AsyncKeyToUnityKey", 1);
        } catch(Exception e) { Diag.Ignore(e); return null; }
    }
    public static KeyCode HookKeyToUnityKey(SkyHook.KeyLabel label) {
        Func<SkyHook.KeyLabel, KeyCode> bound = HookKeyToUnityKeyBound;
        if(bound != null) return bound(label);
        if(HookKeyCache.TryGetValue(label, out KeyCode cached)) return cached;
        KeyCode resolved = Refl.Invoke(HookKeyToUnityKeyMethod, null, label) as KeyCode? ?? KeyCode.None;
        HookKeyCache[label] = resolved;
        return resolved;
    }
    private static readonly MethodInfo RdStringGet = Refl.Method(typeof(RDString), "Get", 1);
    public static string GameString(string key) => Refl.Invoke(RdStringGet, null, key) as string ?? key;
    private static readonly MethodInfo FindOrLoadClip = Refl.Method(typeof(AudioManager), "FindOrLoadAudioClip", 1);
    public static AudioClip FindAudioClip(string clipName) => Refl.Invoke(FindOrLoadClip, AudioManager.Instance, clipName) as AudioClip;
    public static MethodBase OnDamageTarget => Refl.Method(PlayerStateType, "OnDamage");
    private static readonly MethodInfo LevelEventGetMethod = Refl.Method(typeof(ADOFAI.LevelEvent), "Get", 1);
    private static readonly MethodInfo LevelEventContainsMethod = Refl.Method(typeof(ADOFAI.LevelEvent), "ContainsKey", 1);
    private static readonly Refl.Member LevelEventDataMember = new(typeof(ADOFAI.LevelEvent), "data");
    private static class EventGetter<T> {
        internal static readonly MethodInfo Bound = Bind();
        internal static readonly Func<ADOFAI.LevelEvent, string, T, T> Fast = Refl.BindMethod<Func<ADOFAI.LevelEvent, string, T, T>>(Bound);
        private static MethodInfo Bind() {
            try { return LevelEventGetMethod is { IsGenericMethodDefinition: true } ? LevelEventGetMethod.MakeGenericMethod(typeof(T)) : null; }
            catch(Exception e) { Diag.Ignore(e); return null; }
        }
    }
    public static T EventGet<T>(ADOFAI.LevelEvent ev, string key) {
        if(ev == null) return default;
        Func<ADOFAI.LevelEvent, string, T, T> fast = EventGetter<T>.Fast;
        if(fast != null) return fast(ev, key, default);
        return Refl.Invoke(EventGetter<T>.Bound, ev, key) is T t ? t : default;
    }
    private static readonly Refl.Member SceneLevelSelectMember = new(Refl.Type("GCNS"), "sceneLevelSelect");
    private static readonly Refl.Member CameraInstanceMember = new(typeof(scrCamera), "instance");
    private static readonly Func<scrCamera> CameraInstanceFast = BindStaticGet<scrCamera>(typeof(scrCamera), "instance");
    private static readonly Refl.Member FontAssetMaterialMember = new(typeof(TMPro.TMP_Asset), "material");
    public static string SceneLevelSelect => SceneLevelSelectMember.Get(null, "scnLevelSelect");
    public static scrCamera Camera => CameraInstanceFast != null ? CameraInstanceFast() : CameraInstanceMember.Get(null) as scrCamera;
    public static Material FontMaterial(TMPro.TMP_Asset asset) => asset == null ? null : FontAssetMaterialMember.Get(asset) as Material;
    private static readonly Refl.Member PlanetRingMember = new(typeof(PlanetRenderer), "ring");
    private static readonly Func<PlanetRenderer, Renderer> PlanetRingFast = PlanetRingMember.BindAnyGetter<PlanetRenderer, Renderer>();
    public static Renderer PlanetRing(PlanetRenderer renderer) =>
        renderer == null ? null : PlanetRingFast != null ? PlanetRingFast(renderer) : PlanetRingMember.Get(renderer) as Renderer;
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
    private static readonly Refl.Member ResultsReadoutMember = new(typeof(scrUIController), "txtResults");
    public static GameObject ResultsReadout(scrUIController ui) => ui == null ? null : (ResultsReadoutMember.Get(ui) as Component)?.gameObject;
    private static readonly Refl.Member HitTextLabelMember = new(typeof(scrHitTextMesh), "text");
    private static readonly Func<object, TMPro.TMP_Text> HitTextLabelFast = BindGet<TMPro.TMP_Text>(typeof(scrHitTextMesh), "text");
    private static Refl.Member hitTextStringMember;
    private static Action<object, string> hitTextStringSetterFast;
    public static TMPro.TMP_Text HitTextLabel(scrHitTextMesh mesh) =>
        mesh == null ? null : HitTextLabelFast != null ? HitTextLabelFast(mesh) : HitTextLabelMember.Get(mesh) as TMPro.TMP_Text;
    public static void ClearHitTextLabel(scrHitTextMesh mesh) {
        if(mesh == null) return;
        if(HitTextLabel(mesh) is TMPro.TMP_Text tmp) { tmp.text = ""; return; }
        object label = HitTextLabelMember.Get(mesh);
        if(label == null) return;
        if(hitTextStringMember == null) {
            Type labelType = label.GetType();
            hitTextStringMember = new Refl.Member(labelType, "text");
            hitTextStringSetterFast = BindSet<string>(labelType, "text");
        }
        if(hitTextStringSetterFast != null) hitTextStringSetterFast(label, "");
        else hitTextStringMember.Set(label, "");
    }
    public static MethodBase MenuSpeedStartEffectTarget =>
        AccessTools.Method(typeof(ffxMenuPlanetSpeedChange), "StartEffect", new[] { typeof(scrPlanet) })
        ?? AccessTools.Method(typeof(ffxMenuPlanetSpeedChange), "StartEffect", Type.EmptyTypes)
        ?? Refl.Method(typeof(ffxMenuPlanetSpeedChange), "StartEffect");
    public static MethodBase PlanetPaletteMethod(string name) =>
        Refl.Method(typeof(PlanetarySystem), name) ?? Refl.Method(typeof(scnLevelSelect), name);
    private static readonly Func<ADOFAI.LevelEvent, string, bool> LevelEventContainsFast = Refl.BindMethod<Func<ADOFAI.LevelEvent, string, bool>>(LevelEventContainsMethod);
    private static readonly Func<object, IDictionary> LevelEventDataFast = BindGet<IDictionary>(typeof(ADOFAI.LevelEvent), "data");
    public static bool EventHas(ADOFAI.LevelEvent ev, string key) {
        if(ev == null) return false;
        if(LevelEventContainsFast != null) return LevelEventContainsFast(ev, key);
        if(LevelEventContainsMethod != null)
            return Refl.Invoke(LevelEventContainsMethod, ev, key) is bool b && b;
        IDictionary data = LevelEventDataFast != null ? LevelEventDataFast(ev) : LevelEventDataMember.Get(ev) as IDictionary;
        return data != null && data.Contains(key);
    }
    private static readonly Type PlayerType = Refl.Type("scrPlayer");
    private static readonly Type HitTextManagerType = Refl.Type("scrHitTextManager");
    public static MethodBase CountValidKeysPressedTarget => Refl.Method(PlayerType ?? typeof(scrController), "CountValidKeysPressed", 0);
    public static MethodBase PlayerControlUpdateTarget => Refl.Method(PlayerType ?? typeof(scrController), "Simulated_PlayerControl_Update");
    public static MethodBase ShowHitTextTarget => Refl.Method(HitTextManagerType, "ShowHitText");
    public static MethodBase LegacyShowHitTextTarget => HitTextManagerType != null ? null : Refl.Method(typeof(scrController), "ShowHitText", 3);
    public static MethodBase SwitchChosenTarget => Refl.Method(typeof(scrPlanet), "SwitchChosen", 0);
    private static readonly Type CalibrationType = Refl.Type("scnCalibration") ?? Refl.Type("scrCalibrationPlanet");
    public static bool HasCalibrationScreen => CalibrationType != null;
    public static MethodBase CalibrationMethod(string name) => Refl.Method(CalibrationType, name);
    private static readonly Refl.Member CalibrationOffsetsMember = new(CalibrationType, "listOffsets");
    private static readonly Refl.Member CalibrationDoneMember = new(CalibrationType, "calibrated");
    public static object CalibrationOffsets(object screen) => CalibrationOffsetsMember.Get(screen);
    public static bool CalibrationDone(object screen) => CalibrationDoneMember.Get(screen, false);
    public static double AverageOffset(object listOffsets, out int count) {
        count = 0;
        if(listOffsets is not System.Collections.IEnumerable items) return 0.0;
        double sum = 0.0;
        Refl.Member offsetMember = null;
        foreach(object item in items) {
            if(item == null) continue;
            if(item is double d) {
                sum += d;
            } else {
                offsetMember ??= new Refl.Member(item.GetType(), "offset");
                sum += offsetMember.Get(item, 0.0);
            }
            count++;
        }
        return count == 0 ? 0.0 : sum / count;
    }
    private static readonly Refl.Member AsyncKeyboardMember = new(typeof(RDInput), "asyncKeyboard", "asyncKeyboardMouseInput");
    private static readonly Refl.Member InputActiveMember = new(typeof(RDInputType), "isActive");
    private static readonly Func<RDInputType> AsyncKeyboardFast = BindStaticGet<RDInputType>(typeof(RDInput), "asyncKeyboard", "asyncKeyboardMouseInput");
    private static readonly Func<RDInputType, bool> InputActiveFast = InputActiveMember.BindAnyGetter<RDInputType, bool>();
    public static bool AsyncKeyboardActive() {
        object input = AsyncKeyboardFast != null ? AsyncKeyboardFast() : AsyncKeyboardMember.Get(null);
        if(input == null) return false;
        return InputActiveFast != null && input is RDInputType typed ? InputActiveFast(typed) : InputActiveMember.Get(input, false);
    }
    private static readonly Func<List<AnyKeyCode>> MainPressKeysReturn = BindMainPressKeys<Func<List<AnyKeyCode>>>(typeof(List<AnyKeyCode>), 0);
    private static readonly Action<List<AnyKeyCode>> MainPressKeysFill = BindMainPressKeys<Action<List<AnyKeyCode>>>(typeof(void), 1);
    private static TDelegate BindMainPressKeys<TDelegate>(Type returnType, int argCount) where TDelegate : Delegate {
        foreach(MethodInfo m in AccessTools.GetDeclaredMethods(typeof(RDInput)))
            if(m.Name == "GetMainPressKeys" && m.ReturnType == returnType && m.GetParameters().Length == argCount)
                return Refl.BindMethod<TDelegate>(m);
        return null;
    }
    public static void MainPressKeys(List<AnyKeyCode> into) {
        into.Clear();
        if(MainPressKeysFill != null) {
            MainPressKeysFill(into);
            return;
        }
        List<AnyKeyCode> keys = MainPressKeysReturn?.Invoke();
        if(keys != null) into.AddRange(keys);
    }
    public static void LogDetectedVersion() =>
        MainCore.Log.Msg($"[Compat] ADOFAI {GameVersion.DisplayRelease}"
            + (GameVersion.IsLegacy ? " — legacy (pre-3.0) game API" : " — current game API"));
    private static bool CanReturnAs<TValue>(Type source) =>
        source == typeof(TValue) || (!source.IsValueType && typeof(TValue).IsAssignableFrom(source));
    private static TDel Wrap<TDel>(string name, Type[] types, object arg) where TDel : class =>
        typeof(GameApi).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)
            ?.MakeGenericMethod(types).Invoke(null, [arg]) as TDel;
    private static (PropertyInfo Prop, FieldInfo Field) FindMember(Type owner, string[] names) {
        if(owner == null) return default;
        foreach(string n in names) {
            PropertyInfo prop = AccessTools.Property(owner, n);
            if(prop != null && prop.GetIndexParameters().Length == 0) return (prop, null);
            FieldInfo field = AccessTools.Field(owner, n);
            if(field != null) return (null, field);
        }
        return default;
    }
    private static Func<TValue> BindStaticGet<TValue>(Type owner, params string[] names) {
        try {
            (PropertyInfo prop, FieldInfo field) = FindMember(owner, names);
            if(prop is { CanRead: true } && prop.GetGetMethod(true) is { IsStatic: true } g && CanReturnAs<TValue>(g.ReturnType))
                return Delegate.CreateDelegate(typeof(Func<TValue>), g) as Func<TValue>;
            if(field is { IsStatic: true }) {
                if(field.FieldType == typeof(TValue)) return Wrap<Func<TValue>>(nameof(WrapStaticField), [typeof(TValue)], field);
                if(CanReturnAs<TValue>(field.FieldType)) return Wrap<Func<TValue>>(nameof(WrapStaticFieldRef), [field.FieldType, typeof(TValue)], field);
            }
        } catch(Exception e) { Diag.Ignore(e); }
        return null;
    }
    private static Func<object, TValue> BindGet<TValue>(Type owner, params string[] names) {
        try {
            (PropertyInfo prop, FieldInfo field) = FindMember(owner, names);
            if(prop is { CanRead: true } && prop.GetGetMethod(true) is { IsStatic: false, DeclaringType: { IsValueType: false } pd } g
                && CanReturnAs<TValue>(g.ReturnType))
                return Wrap<Func<object, TValue>>(nameof(WrapPropGet), [pd, typeof(TValue)], g);
            if(field is { IsStatic: false, DeclaringType: { IsValueType: false } fd }) {
                if(field.FieldType == typeof(TValue)) return Wrap<Func<object, TValue>>(nameof(WrapFieldGet), [fd, typeof(TValue)], field);
                if(CanReturnAs<TValue>(field.FieldType)) return Wrap<Func<object, TValue>>(nameof(WrapFieldGetRef), [fd, field.FieldType, typeof(TValue)], field);
            }
        } catch(Exception e) { Diag.Ignore(e); }
        return null;
    }
    private static Action<object, TValue> BindSet<TValue>(Type owner, params string[] names) {
        try {
            (PropertyInfo prop, FieldInfo field) = FindMember(owner, names);
            if(prop is { CanWrite: true } && prop.GetSetMethod(true) is { IsStatic: false, DeclaringType: { IsValueType: false } pd } s
                && s.GetParameters() is [{ ParameterType: var pt }] && pt == typeof(TValue))
                return Wrap<Action<object, TValue>>(nameof(WrapPropSet), [pd, typeof(TValue)], s);
            if(field is { IsStatic: false, IsInitOnly: false, DeclaringType: { IsValueType: false } fd } && field.FieldType == typeof(TValue))
                return Wrap<Action<object, TValue>>(nameof(WrapFieldSet), [fd, typeof(TValue)], field);
        } catch(Exception e) { Diag.Ignore(e); }
        return null;
    }
    private static Func<T> WrapStaticField<T>(FieldInfo f) { var r = AccessTools.StaticFieldRefAccess<T>(f); return r == null ? null : () => r(); }
    private static Func<TV> WrapStaticFieldRef<TF, TV>(FieldInfo f) where TF : class, TV { var r = AccessTools.StaticFieldRefAccess<TF>(f); return r == null ? null : () => r(); }
    private static Func<object, TV> WrapPropGet<TO, TV>(MethodInfo g) where TO : class { var d = (Func<TO, TV>)Delegate.CreateDelegate(typeof(Func<TO, TV>), g); return o => o is TO t ? d(t) : default; }
    private static Func<object, TV> WrapFieldGet<TO, TV>(FieldInfo f) where TO : class { var r = AccessTools.FieldRefAccess<TO, TV>(f); return r == null ? null : o => o is TO t ? r(t) : default; }
    private static Func<object, TV> WrapFieldGetRef<TO, TF, TV>(FieldInfo f) where TO : class where TF : class, TV { var r = AccessTools.FieldRefAccess<TO, TF>(f); return r == null ? null : o => o is TO t ? r(t) : default; }
    private static Action<object, TV> WrapPropSet<TO, TV>(MethodInfo s) where TO : class { var d = (Action<TO, TV>)Delegate.CreateDelegate(typeof(Action<TO, TV>), s); return (o, v) => { if(o is TO t) d(t, v); }; }
    private static Action<object, TV> WrapFieldSet<TO, TV>(FieldInfo f) where TO : class { var r = AccessTools.FieldRefAccess<TO, TV>(f); return r == null ? null : (o, v) => { if(o is TO t) r(t) = v; }; }
}
