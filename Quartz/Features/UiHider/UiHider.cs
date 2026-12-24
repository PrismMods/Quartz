using System.Reflection;
using HarmonyLib;
using Quartz.Core;
using Quartz.Features.Replay;
using Quartz.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using Quartz.Compat.Game;
namespace Quartz.Features.UiHider;
public static partial class UiHider {
    public static SettingsFile<UiHiderSettings> ConfMgr { get; private set; }
    public static UiHiderSettings Conf => ConfMgr?.Data;
    internal static readonly Vector3 HiddenPosition = new(123456f, 123456f, 123456f);
    public static void EnsureConf() {
        if(ConfMgr != null) return;
        ConfMgr = SettingsFile<UiHiderSettings>.Loaded("UiHider.json");
        EnsureTicker();
    }
    public static void Save() => ConfMgr?.RequestSave();
    private static bool IsFeatureActive() {
        EnsureConf();
        return MainCore.IsModEnabled && Conf.Enabled;
    }
    internal static UiHiderProfile SelectedProfile
        => Conf.RecordingMode ? Conf.Recording : Conf.Playing;
    public static void ApplyNow() {
        EnsureConf();
        ShowOrHideElements();
    }
    public static void Restore() => ShowOrHideElements(true);
    public static void ToggleRecordingMode() {
        EnsureConf();
        Conf.RecordingMode = !Conf.RecordingMode;
        Save();
        ShowOrHideElements();
    }
    private static bool lastActive = true;
    private static float nextReconcileAt;
    private const float ReconcileInterval = 0.05f;
    private static void TickInternal() {
        if(!MainCore.IsModEnabled) {
            if(lastActive) {
                Restore();
                lastActive = false;
            }
            return;
        }
        if(ShouldToggleRecordingMode()) ToggleRecordingMode();
        bool active = IsFeatureActive();
        if(!active && !lastActive) {
            return;
        }
        float now = Time.unscaledTime;
        if(active == lastActive && now < nextReconcileAt) return;
        nextReconcileAt = now + ReconcileInterval;
        ShowOrHideElements();
        lastActive = active;
    }
    private static void ShowOrHideElements(bool forceDisabled = false) {
        EnsureConf();
        bool tweakEnabled = !forceDisabled && IsFeatureActive();
        UiHiderProfile profile = tweakEnabled ? SelectedProfile : null;
        bool hideEverything = profile != null && profile.HideEverything;
        bool hideOtto = profile != null && (hideEverything || profile.HideOtto);
        bool hideTimingTarget = profile != null && (hideEverything || profile.HideTimingTarget);
        bool hideNoFail = profile != null && (hideEverything || profile.HideNoFailIcon);
        bool hideBeta = profile != null && (hideEverything || profile.HideBeta);
        bool hideTitle = profile != null && (hideEverything || profile.HideTitle);
        bool hideMeter = profile != null && (hideEverything || profile.HideHitErrorMeter);
        try {
            if(RDC.noHud != hideEverything) RDC.noHud = hideEverything;
        } catch(Exception e) { Diag.Ignore(e); }
        ReconcileHitErrorMeter(hideMeter);
        if(HasSteamBranchName()) SetBetaObjectsActiveIfMatches(hideBeta);
        scrUIController uiController = scrUIController.instance;
        if(uiController == null) return;
        if(IsEditingLevel() || scnEditor.instance != null) {
            object editor = scnEditor.instance;
            if(editor is scnEditor ed && !ed.playMode) GameUi.HideDifficultyContainer(uiController);
            SetEnabled(GetMemberValueCached(editor, "autoImage"), !hideOtto);
            SetEnabled(GetMemberValueCached(editor, "buttonAuto"), !hideOtto);
            SetMemberGameObjectActiveIfMatches(editor, "editorDifficultySelector", hideTimingTarget);
            SetMemberGameObjectActiveIfMatches(editor, "buttonNoFail", hideNoFail);
        } else {
            SetEnabled(uiController.noFailImage, !hideNoFail);
            SetEnabled(uiController.difficultyImage, !hideTimingTarget);
            SetGameObjectActiveIfMatches(
                uiController.difficultyContainer != null ? uiController.difficultyContainer.gameObject : null,
                hideTimingTarget);
            SetMemberGameObjectActiveIfMatches(uiController, "difficultyFadeContainer", hideTimingTarget);
        }
        SetGameObjectActiveIfMatches(
            uiController.txtLevelName != null ? uiController.txtLevelName.gameObject : null,
            hideTitle);
    }
    internal static bool ShouldHideJudgementText()
        => IsFeatureActive() && (SelectedProfile.HideEverything || SelectedProfile.HideJudgment);
    internal static bool ShouldHideMissIndicators()
        => IsFeatureActive() && (SelectedProfile.HideEverything || SelectedProfile.HideMissIndicators);
    internal static bool ShouldHideOtto()
        => IsFeatureActive() && (SelectedProfile.HideEverything || SelectedProfile.HideOtto);
    internal static bool ShouldHideResult()
        => IsFeatureActive() && (SelectedProfile.HideEverything || SelectedProfile.HideResult);
    internal static bool ShouldHideHitErrorMeter()
        => IsFeatureActive() && (SelectedProfile.HideEverything || SelectedProfile.HideHitErrorMeter);
    internal static bool ShouldHideLastFloorFlash()
        => IsFeatureActive() && (SelectedProfile.HideEverything || SelectedProfile.HideLastFloorFlash);
    internal static bool ShouldHideShortcutHints()
        => IsFeatureActive() && (SelectedProfile.HideEverything || SelectedProfile.HideShortcutHints);
    private static bool ShouldToggleRecordingMode() {
        if(!Conf.Enabled || !Conf.UseShortcut || Keybind.Capturing || ReplaySession.Active) return false;
        KeyCode key = (KeyCode)Conf.ShortcutKey;
        if(!Keybind.IsUsableKey(key)) return false;
        try {
            // KeyDown first: it must be polled every frame, and it sees Option+letter on macOS.
            return Keybind.KeyDown(key)
                && Keybind.ModifierHeld((Keybind.KeyModifier)Conf.ShortcutModifier);
        } catch(Exception e) {
            Diag.Ignore(e);
            return false;
        }
    }
    private static PropertyInfo isEditingLevelProperty;
    private static MethodInfo isEditingLevelGetter;
    private static bool isEditingLevelGetterStatic;
    private static Func<bool> isEditingLevelStaticFunc;
    private static bool reflectionReady;
    private static bool IsEditingLevel() {
        EnsureReflection();
        if(isEditingLevelProperty != null && isEditingLevelGetter != null) {
            try {
                if(isEditingLevelGetterStatic) {
                    if(isEditingLevelStaticFunc != null) return isEditingLevelStaticFunc();
                    return Convert.ToBoolean(isEditingLevelProperty.GetValue(null, null));
                }
                object target = scnEditor.instance;
                if(target != null) return Convert.ToBoolean(isEditingLevelProperty.GetValue(target, null));
            } catch(Exception e) { Diag.Ignore(e); }
        }
        return scnEditor.instance != null && scnGame.instance == null;
    }
    private static void EnsureReflection() {
        if(reflectionReady) return;
        reflectionReady = true;
        Type adoBase = AccessTools.TypeByName("ADOBase");
        if(adoBase != null) {
            isEditingLevelProperty = AccessTools.Property(adoBase, "isEditingLevel");
            if(isEditingLevelProperty != null) {
                isEditingLevelGetter = isEditingLevelProperty.GetGetMethod(true);
                isEditingLevelGetterStatic = isEditingLevelGetter != null && isEditingLevelGetter.IsStatic;
                if(isEditingLevelGetterStatic) {
                    try {
                        isEditingLevelStaticFunc =
                            (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), isEditingLevelGetter);
                    } catch(Exception e) {
                        Diag.Ignore(e);
                        isEditingLevelStaticFunc = null;
                    }
                }
            }
        }
    }
    private static readonly object MissingValueSentinel = new();
    private static readonly Dictionary<(Type, string), MemberInfo> memberCache = [];
    private static readonly Dictionary<(int, string), object> memberValueCache = [];
    private static readonly Dictionary<Type, PropertyInfo> enabledPropertyCache = [];
    private static scrController lastErrorMeterCtrl;
    private static GameObject cachedErrorMeter;
    private static bool hasCachedErrorMeter;
    internal static void ClearMemberValueCache() {
        memberValueCache.Clear();
        lastErrorMeterCtrl = null;
        cachedErrorMeter = null;
        hasCachedErrorMeter = false;
    }
    internal static GameObject GetErrorMeter(scrController controller) {
        if(controller == null) return null;
        if(ReferenceEquals(controller, lastErrorMeterCtrl) && hasCachedErrorMeter) {
            if(cachedErrorMeter != null) return cachedErrorMeter;
            if(ReferenceEquals(cachedErrorMeter, null)) return null;
        }
        lastErrorMeterCtrl = controller;
        cachedErrorMeter = GetGameObject(GetMemberValueCached(controller, "errorMeter"));
        hasCachedErrorMeter = true;
        return cachedErrorMeter;
    }
    internal static object GetMemberValueCached(object owner, string memberName) {
        if(owner is not UnityEngine.Object unityOwner) return GetMemberValue(owner, memberName);
        (int, string) key = (unityOwner.GetInstanceID(), memberName);
        if(memberValueCache.TryGetValue(key, out object cached)) {
            if(ReferenceEquals(cached, MissingValueSentinel)) return null;
            if(cached is UnityEngine.Object unityCached) {
                if(unityCached != null) return unityCached;
            } else if(cached != null) {
                return cached;
            }
        }
        object value = GetMemberValue(owner, memberName);
        if(value == null || (value is UnityEngine.Object unityValue && unityValue == null)) {
            memberValueCache[key] = MissingValueSentinel;
            return null;
        }
        memberValueCache[key] = value;
        return value;
    }
    internal static object GetMemberValue(object owner, string memberName) {
        if(owner == null || string.IsNullOrEmpty(memberName)) return null;
        Type type = owner.GetType();
        var key = (type, memberName);
        if(!memberCache.TryGetValue(key, out MemberInfo member)) {
            member = (MemberInfo)AccessTools.Field(type, memberName)
                  ?? AccessTools.Property(type, memberName);
            memberCache[key] = member;
        }
        try {
            if(member is FieldInfo field) return field.GetValue(owner);
            if(member is PropertyInfo property) return property.GetValue(owner, null);
        } catch(Exception e) { Diag.Ignore(e); }
        return null;
    }
    internal static GameObject GetGameObject(object value) {
        if(value == null) return null;
        if(value is UnityEngine.Object unityObject && unityObject == null) return null;
        if(value is GameObject gameObject) return gameObject;
        return value is Component component ? component.gameObject : null;
    }
    private static void SetEnabled(object value, bool enabled) {
        if(value == null) return;
        if(value is Behaviour behaviour) {
            if(behaviour.enabled != enabled) behaviour.enabled = enabled;
            return;
        }
        Type type = value.GetType();
        if(!enabledPropertyCache.TryGetValue(type, out PropertyInfo property)) {
            property = AccessTools.Property(type, "enabled");
            if(property != null && !property.CanWrite) property = null;
            enabledPropertyCache[type] = property;
        }
        if(property == null) return;
        try { property.SetValue(value, enabled, null); } catch(Exception e) { Diag.Ignore(e); }
    }
    private static void SetMemberGameObjectActiveIfMatches(object owner, string memberName, bool hide)
        => SetGameObjectActiveIfMatches(GetGameObject(GetMemberValueCached(owner, memberName)), hide);
    private static void SetGameObjectActiveIfMatches(GameObject gameObject, bool hide) {
        if(gameObject == null) return;
        if(gameObject.activeSelf == hide) gameObject.SetActive(!hide);
    }
    private static void ReconcileHitErrorMeter(bool hide) {
        scrController controller = scrController.instance;
        if(controller == null || !controller.gameworld) return;
        GameObject errorMeter = GetErrorMeter(controller);
        if(errorMeter == null) return;
        if(hide) {
            if(errorMeter.activeSelf) errorMeter.SetActive(false);
            return;
        }
        if(!errorMeter.activeSelf && !controller.paused && HitErrorMeterEnabledInGame() && !GameHidesGameplayUi())
            errorMeter.SetActive(true);
    }
    private static bool HitErrorMeterEnabledInGame() {
        try { return Persistence.hitErrorMeterSize != ErrorMeterSize.Off; }
        catch(Exception e) { Diag.Ignore(e); return true; }
    }
    private static bool GameHidesGameplayUi()
        => GetMemberValue(scnEditor.instance, "shouldHideGameplayUIForAutoplay") is true;
    private static bool HasSteamBranchName() {
        try { return !string.IsNullOrEmpty(GCS.steamBranchName); }
        catch(Exception e) { Diag.Ignore(e); return false; }
    }
    private static Type betaType;
    private static bool betaTypeResolved;
    private static UnityEngine.Object[] cachedBetaObjects;
    private static int cachedBetaSceneHandle;
    private static readonly HashSet<int> betaHiddenIds = [];
    internal static void ClearBetaCache() {
        cachedBetaObjects = null;
        cachedBetaSceneHandle = 0;
        betaHiddenIds.Clear();
    }
    private static bool IsBetaCacheAlive() {
        for(int i = 0; i < cachedBetaObjects.Length; i++)
            if(cachedBetaObjects[i] == null) return false;
        return true;
    }
    private static void SetBetaObjectsActiveIfMatches(bool hide) {
        if(!betaTypeResolved) {
            betaType = AccessTools.TypeByName("scrEnableIfBeta");
            betaTypeResolved = true;
        }
        if(betaType == null) return;
        int scene = SceneManager.GetActiveScene().GetHashCode();
        if(cachedBetaObjects == null || cachedBetaSceneHandle != scene || !IsBetaCacheAlive()) {
            try { cachedBetaObjects = Resources.FindObjectsOfTypeAll(betaType); }
            catch(Exception e) { Diag.Ignore(e); cachedBetaObjects = null; }
            cachedBetaSceneHandle = scene;
        }
        if(cachedBetaObjects == null) return;
        for(int i = 0; i < cachedBetaObjects.Length; i++) {
            GameObject gameObject = GetGameObject(cachedBetaObjects[i]);
            if(gameObject == null) continue;
            int id = gameObject.GetInstanceID();
            if(hide) {
                if(!gameObject.activeSelf) continue;
                gameObject.SetActive(false);
                betaHiddenIds.Add(id);
                continue;
            }
            if(!betaHiddenIds.Remove(id) || gameObject.activeSelf) continue;
            gameObject.SetActive(true);
        }
    }
    private static Ticker ticker;
    private static void EnsureTicker() {
        if(ticker != null || MainCore.Root == null) return;
        ticker = MainCore.Root.AddComponent<Ticker>();
    }
    private sealed class Ticker : MonoBehaviour {
        private void Update() => TickInternal();
    }
}
