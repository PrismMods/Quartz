using System.Globalization;
using Newtonsoft.Json.Linq;
using Quartz.Core;
using Quartz.Game.Stats;
using Quartz.IO;
using Quartz.Overlay;
using Quartz.Resource;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using TMPro;
using Quartz.Compat.Game;
using Quartz.Utility;
using Quartz.Features.KeyViewer.Js;
namespace Quartz.Features.KeyViewer;
public static partial class KeyViewerOverlay {
    public static void Initialize(GameObject rootObject) {
        if(canvasObj != null) return;
        EnsureConf();
        Layout.KvMigration.RunOnce(Conf);
        canvasObj = new GameObject("QuartzKeyViewerCanvas");
        canvasObj.transform.SetParent(rootObject.transform, false);
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32758;
        canvas.pixelPerfect = true;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        raycaster = canvasObj.AddComponent<GraphicRaycaster>();
        canvasObj.AddComponent<OverlayFontScope>().Key = FontKey;
        raycaster.enabled = false;
        GameObject gridObj = new("KeyViewerGrid");
        gridObj.transform.SetParent(canvasObj.transform, false);
        root = gridObj.AddComponent<RectTransform>();
        GameObject footObj = new("KeyViewerFootGrid");
        footObj.transform.SetParent(canvasObj.transform, false);
        footRoot = footObj.AddComponent<RectTransform>();
        rainManager = canvasObj.AddComponent<RainManager>();
        footRainManager = canvasObj.AddComponent<RainManager>();
        canvasObj.AddComponent<Updater>();
        BuildTabub();
        Rebuild();
    }
    public static void Rebuild() {
        if(root == null) return;
        CaptureCounts();
        rainManager?.Clear();
        footRainManager?.Clear();
        Quartz.UI.Generator.GenerateUI.ClearChildren(root);
        if(footRoot != null) Quartz.UI.Generator.GenerateUI.ClearChildren(footRoot);
        boxes.Clear();
        counterBounces.Clear();
        cssFx.Clear();
        cachedGradOwners.Clear();
        cssGlowLayer = null;
        dragObj = null;
        dragRect = null;
        rainLayerRef = null;
        footDragObj = null;
        footDragRect = null;
        footRainLayerRef = null;
        footBuilt = false;
        kpsMax = 0;
        kpsSum = 0;
        kpsSamples = 0;
        nextKpsSample = 0f;
        inputWasActive = false;
        inputPrimed = false;
        tabubActive = false;
        layoutRebuildPending = false;
        BuildDmNote();
        Js.KvJs.Attach(root);
        SyncKeysToKeyLimiter();
    }
    public static void RequestLayoutRebuild() {
        if(root == null || Conf == null) return;
        layoutRebuildPending = true;
        layoutRebuildAt = KvClock.Now + LayoutRebuildDebounceSeconds;
    }
    public static event Action SyncSettingChanged;
    public static void RaiseSyncSettingChanged() {
        SyncSettingChanged?.Invoke();
        Quartz.Game.KeyBindSync.Raise();
    }
    public static bool IsSyncingToKeyLimiter {
        get {
            EnsureConf();
            return Conf is { SyncToKeyLimiter: true };
        }
    }
    public static void SetSyncToKeyLimiter(bool value) {
        EnsureConf();
        if(Conf == null) return;
        Conf.SyncToKeyLimiter = value;
        Save();
        if(value) SyncKeysToKeyLimiter();
        RaiseSyncSettingChanged();
    }
    public static void SyncKeysToKeyLimiter() {
        EnsureConf();
        if(Conf is not { SyncToKeyLimiter: true }) return;
        if(!KvKeyLimiterBridge.Available) return;
        List<int> result = [];
        HashSet<int> seen = [];
        void Add(KeyCode key) {
            int normalized = (int)KeyCodes.Normalize(key);
            if(normalized != 0 && seen.Add(normalized)) result.Add(normalized);
        }
        AddLayoutKeys(Add);
        if(result.Count == 0) return;
        int[] current = KvKeyLimiterBridge.AllowedKeys();
        if(current != null && current.Length == result.Count) {
            bool same = true;
            for(int i = 0; i < current.Length; i++) {
                if(current[i] != result[i]) {
                    same = false;
                    break;
                }
            }
            if(same) return;
        }
        KvKeyLimiterBridge.SetAllowedKeys([.. result]);
    }
    private static void AddLayoutKeys(Action<KeyCode> add) {
        Layout.KvDocument doc = Layout.KvStore.Current;
        if(doc == null) return;
        foreach(string tab in RenderTabs(doc))
            foreach(Layout.KvElement el in doc.BoundKeyElements(tab)) add(el.KeyCodeValue);
    }
    public static void Apply() {
        if(root == null) return;
        if(!built) {
            Rebuild();
            return;
        }
        ApplyDmRuntimeSettings();
        OverlayAnchors.Pin(root, Anchor);
        OverlayAnchors.Pin(footRoot, Anchor);
        root.anchoredPosition = OverlayCalibration.Scale(new Vector2(Conf.DmOffsetX, Conf.DmOffsetY));
        float dmScale = Mathf.Clamp(Conf.DmScale, 0.2f, 4f);
        root.localScale = new Vector3(dmScale, dmScale, 1f);
        root.localEulerAngles = new Vector3(0f, 0f, Conf.DmRotation);
        if(footRoot != null) {
            footRoot.anchoredPosition = OverlayCalibration.Scale(
                new Vector2(Conf.DmOffsetX + Conf.DmFootOffsetX, Conf.DmOffsetY + Conf.DmFootOffsetY)
            );
            float footScale = Mathf.Clamp(Conf.DmFootScale, 0.2f, 4f);
            footRoot.localScale = new Vector3(footScale, footScale, 1f);
            footRoot.localEulerAngles = new Vector3(0f, 0f, Conf.DmFootRotation);
        }
        handAnchoredPrev = root.anchoredPosition;
        ApplyBorderScale(dmScale);
        ApplyTabub();
        if(!Conf.DmNoteEffect) {
            rainManager?.Clear();
            footRainManager?.Clear();
        }
    }
    private static void ApplyBorderScale(float scale) {
        foreach(Box box in boxes) {
            if(box?.Fill == null || box.Dm is { IsGraph: true }) continue;
            float boxScale = ScreenScaleOf(box.Fill.rectTransform.parent, scale);
            if(Mathf.Approximately(boxScale, box.AppliedBorderScale)) continue;
            box.AppliedBorderScale = boxScale;
            float stroke = box.Dm?.BoxBorderWidth ?? BorderWidth;
            float radius = Mathf.Max(0.5f, box.Dm?.BorderRadius ?? KeyRadius);
            bool bordered = stroke > 0.01f && box.Border != null;
            box.Fill.sprite = MainCore.Spr.GetInsetFill(radius, bordered ? stroke : 0f, boxScale);
            box.Fill.pixelsPerUnitMultiplier = 1f;
            if(bordered && box.Border != null) box.Border.sprite = MainCore.Spr.GetRing(radius, stroke, boxScale);
        }
    }
    private static float ScreenScaleOf(Transform parent, float fallback) {
        float canvasScale = canvasObj != null ? Mathf.Abs(canvasObj.transform.lossyScale.x) : 0f;
        if(parent == null || canvasScale <= 0.0001f) return fallback;
        float s = Mathf.Abs(parent.lossyScale.x) / canvasScale;
        return s > 0.0001f ? s : fallback;
    }
    internal static OverlayAnchor Anchor => OverlayAnchors.Parse(Conf.DmAnchor);
    // Re-anchors hand and foot together without moving either on screen.
    private static void RebaseAnchor(OverlayAnchor anchor) {
        Vector3 footBefore = footRoot != null ? footRoot.TransformPoint(footRoot.rect.center) : Vector3.zero;
        OverlayAnchors.Rebase(root, () => {
            Conf.DmAnchor = (int)anchor;
            OverlayAnchors.Pin(root, anchor);
            OverlayAnchors.Pin(footRoot, anchor);
        });
        Vector2 stored = OverlayCalibration.Unscale(root.anchoredPosition);
        Conf.DmOffsetX = stored.x;
        Conf.DmOffsetY = stored.y;
        if(footRoot != null) {
            footRoot.position += footBefore - footRoot.TransformPoint(footRoot.rect.center);
            Vector2 storedFoot = OverlayCalibration.Unscale(footRoot.anchoredPosition);
            Conf.DmFootOffsetX = storedFoot.x - stored.x;
            Conf.DmFootOffsetY = storedFoot.y - stored.y;
        }
        handAnchoredPrev = root.anchoredPosition;
        Save();
    }
    public static void SetAnchor(OverlayAnchor anchor) {
        Conf.DmAnchor = (int)anchor;
        ResetPosition();
    }
    public static void ResetPosition() {
        KeyViewerSettings def = new();
        Vector2 d = Conf.DmAnchor == def.DmAnchor
            ? new Vector2(def.DmOffsetX, def.DmOffsetY)
            : OverlayAnchors.DefaultOffset(Anchor);
        Conf.DmOffsetX = d.x;
        Conf.DmOffsetY = d.y;
        Conf.DmFootPlaced = false;
        Save();
        Rebuild();
    }
    public static bool ImportDmNoteCss(out string error) =>
        ImportDmNoteFile(out error, "CSS", "css", "Select DM Note custom CSS", "CSS",
            (text, picked) => {
                Conf.DmCssText = text;
                Conf.DmCssPath = picked;
                Conf.DmCssEnabled = true;
            });
    private static bool ImportDmNoteFile(out string error, string filterName, string ext,
        string title, string what, Action<string, string> store) {
        error = null;
        string picked;
        try {
            picked = FileDialog.PickFile(
                "", filterName, new[] { ext }, title);
        } catch(Exception ex) {
            error = "Picker failed: " + ex.Message;
            MainCore.Log.Msg("[KeyViewer] " + error);
            return false;
        }
        if(string.IsNullOrEmpty(picked)) return false;
        try {
            string text = File.ReadAllText(picked);
            store(text, picked);
            Rebuild();
            Save();
            MainCore.Log.Msg("[KeyViewer] Imported DM Note " + what + " from " + picked);
            return true;
        } catch(Exception ex) {
            error = "Import failed: " + ex.Message;
            MainCore.Log.Msg("[KeyViewer] " + error);
            return false;
        }
    }
    public static void ResetCounts() {
        countsDirty = false;
        nextCountsSave = 0f;
        Conf.Counts.Clear();
        pressLog.Clear();
        kpsMax = 0;
        kpsSum = 0;
        kpsSamples = 0;
        totalCount = 0;
        bool layout = false;
        foreach(Box box in boxes) {
            box.Count = 0;
            box.LastShown = int.MinValue;
            if(box.Source != null && box.Source.Count != 0) {
                box.Source.Count = 0;
                layout = true;
            }
        }
        if(layout) Layout.KvStore.RequestSave();
        Save();
    }
    private static void MarkCountsDirty(float now) {
        countsDirty = true;
        nextCountsSave = KeyViewerPersistence.CountSaveDeadline(now);
    }
    private static void TryFlushCounts(float now, bool inGame) {
        if(KeyViewerPersistence.ShouldFlushCounts(countsDirty, inGame, now, nextCountsSave)) FlushCounts();
    }
    private static void CaptureCounts() {
        if(!countsDirty) return;
        foreach(Box box in boxes) {
            if(!KeyViewerPersistence.ShouldPersistBoxCount(box.IsStat, box.IsFoot)) continue;
            if(box.Source != null) box.Source.Count = box.Count;
            else Conf.SetCount(box.Name, box.Count);
        }
    }
    private static bool FlushCounts(bool immediate = false) {
        if(!countsDirty) return false;
        CaptureCounts();
        countsDirty = false;
        if(built) {
            if(immediate) Layout.KvStore.Save();
            else Layout.KvStore.RequestSave();
        }
        ConfMgr?.Save();
        return true;
    }
    public static void Dispose() {
        if(canvasObj == null) return;
        Js.KvJs.Detach();
        KvInputQueue.Shutdown();
        keyMap.Clear();
        pollBoxes.Clear();
        drainBuffer.Clear();
        uncoveredBindings = 0;
        hookWasActive = false;
        resyncRequested = false;
        if(!FlushCounts(immediate: true)) ConfMgr?.Save();
        DisposeTabub();
        Object.Destroy(canvasObj);
        canvasObj = null;
        raycaster = null;
        root = null;
        footRoot = null;
        dragObj = null;
        dragRect = null;
        rainLayerRef = null;
        footDragObj = null;
        footDragRect = null;
        footRainLayerRef = null;
        rainManager = null;
        footRainManager = null;
        footBuilt = false;
        boxes.Clear();
        pressLog.Clear();
        kpsMax = 0;
        kpsSum = 0;
        kpsSamples = 0;
        countsDirty = false;
        nextCountsSave = 0f;
        gameStateKnown = false;
        wasInGame = false;
        built = false;
        DisposeCssRenderCaches();
        DisposeCssImageCache();
        SyncSettingChanged = null;
        OnKeyPressChanged = null;
    }
}
