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
using Quartz.Features.Overlay;
using Quartz.UI;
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
        canvas.sortingOrder = 28758;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        raycaster = canvasObj.AddComponent<GraphicRaycaster>();
        canvasObj.AddComponent<OverlayFontScope>().Key = FontKey;
        raycaster.enabled = false;
        GameObject gridObj = new("KeyViewerGrid");
        gridObj.transform.SetParent(canvasObj.transform, false);
        rootObj = gridObj;
        root = gridObj.AddComponent<RectTransform>();
        GameObject footObj = new("KeyViewerFootGrid");
        footObj.transform.SetParent(canvasObj.transform, false);
        footRootObj = footObj;
        footRoot = footObj.AddComponent<RectTransform>();
        visStateValid = false;
        rainManager = canvasObj.AddComponent<RainManager>();
        footRainManager = canvasObj.AddComponent<RainManager>();
        canvasObj.AddComponent<Updater>();
        BuildTabub();
        Rebuild();
        OverlayPreview.Register(FontKey, () => canvasObj ? canvasObj.GetComponent<Canvas>() : null, PreviewFrame, end: EndPreview,
            shown: () => root ? root.gameObject : null);
    }
    /// <summary>Where the Key Viewer shows without a preview, and where a press counts.</summary>
    private static bool Shows(bool inGame) => OverlaySwitch.Enabled && Conf.Enabled && (Conf.ShowOutsideGame || inGame) || UICore.IsArranging;
    // Hidden again at once where it rests hidden: given back as it was lent, the keys would flash on the screen until the next Update.
    private static void EndPreview() {
        bool show = Shows(GameStats.InGame);
        if(root) root.gameObject.SetActive(show);
        if(footRoot) footRoot.gameObject.SetActive(show && footBuilt);
        UpdateTabubVisibility(show, UICore.IsReorganizing, UICore.IsArranging);
    }
    // The preview frames the hand and foot as their drag handles cover them, fitted afresh: the handles are fitted only when
    // arranging starts or they show. One array per shape, refilled: a rebuild makes new handles.
    private static readonly RectTransform[] handFrame = new RectTransform[1], bothFrame = new RectTransform[2];
    private static IEnumerable<RectTransform> PreviewFrame() {
        RefreshDragBounds();
        if(footBuilt && footDragRect != null) {
            (bothFrame[0], bothFrame[1]) = (dragRect, footDragRect);
            return bothFrame;
        }
        handFrame[0] = dragRect;
        return handFrame;
    }
    private static void ClearChildren(Transform t) {
        for(int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
    }
    public static void Rebuild() {
        if(root == null) return;
        CaptureCounts();
        rainManager?.Clear();
        footRainManager?.Clear();
        ClearChildren(root);
        if(footRoot != null) ClearChildren(footRoot);
        boxes.Clear();
        statBoxes.Clear();
        activeBoxes.Clear();
        counterBounces.Clear();
        visStateValid = false;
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
        ApplyBorderScale();
        ApplyTabub();
        if(!Conf.DmNoteEffect) {
            rainManager?.Clear();
            footRainManager?.Clear();
        }
    }
    private static void ApplyBorderScale() {
        foreach(Box box in boxes) {
            if(box?.Fill == null || box.Dm is { IsGraph: true }) continue;
            if(box.AppliedBorderScale > 0f) continue;
            box.AppliedBorderScale = 1f;
            float stroke = box.Dm?.BoxBorderWidth ?? BorderWidth;
            float radius = Mathf.Max(0.5f, box.Dm?.BorderRadius ?? KeyRadius);
            bool bordered = stroke > 0.01f && box.Border != null;
            box.Fill.sprite = MainCore.Spr.GetKeyShape(radius, bordered ? stroke : 0f, true);
            box.Fill.pixelsPerUnitMultiplier = 1f;
            if(bordered && box.Border != null) box.Border.sprite = MainCore.Spr.GetKeyShape(radius, stroke, false);
        }
    }
    internal static OverlayAnchor Anchor => OverlayAnchors.Parse(Conf.DmAnchor);
    // Re-anchors hand and foot together without moving either on screen. A foot with no keys is not built: its inactive
    // root gives no real spot to keep, so it is reseeded beside the hand once foot keys appear instead.
    private static void RebaseAnchor(OverlayAnchor anchor) {
        RectTransform foot = footBuilt ? footRoot : null;
        Vector3 footBefore = foot != null ? foot.TransformPoint(foot.rect.center) : Vector3.zero;
        OverlayAnchors.Rebase(root, () => {
            Conf.DmAnchor = (int)anchor;
            OverlayAnchors.Pin(root, anchor);
            OverlayAnchors.Pin(footRoot, anchor);
        });
        Vector2 stored = OverlayCalibration.Unscale(root.anchoredPosition);
        Conf.DmOffsetX = stored.x;
        Conf.DmOffsetY = stored.y;
        if(foot != null) {
            foot.position += footBefore - foot.TransformPoint(foot.rect.center);
            Vector2 storedFoot = OverlayCalibration.Unscale(foot.anchoredPosition);
            Conf.DmFootOffsetX = storedFoot.x - stored.x;
            Conf.DmFootOffsetY = storedFoot.y - stored.y;
        } else Conf.DmFootPlaced = false;
        handAnchoredPrev = root.anchoredPosition;
        Save();
    }
    // A move lands on the RectTransform (a drag, an undo, the shared editor), in or out of arranging and with or without
    // focus: keep it before saving. Hand and foot handles both come here.
    private static void Moved() {
        CapturePosition();
        Save();
    }
    // The foot follows the hand's move and keeps its own offset from it; an unbuilt foot keeps its settings untouched.
    private static void CapturePosition() {
        if(root == null) return;
        Vector2 stored = OverlayCalibration.Unscale(root.anchoredPosition);
        Conf.DmOffsetX = stored.x;
        Conf.DmOffsetY = stored.y;
        if(footBuilt && footRoot != null) {
            Vector2 handDelta = root.anchoredPosition - handAnchoredPrev;
            if(handDelta != Vector2.zero) footRoot.anchoredPosition += handDelta;
            Vector2 storedFoot = OverlayCalibration.Unscale(footRoot.anchoredPosition);
            Conf.DmFootOffsetX = storedFoot.x - stored.x;
            Conf.DmFootOffsetY = storedFoot.y - stored.y;
        }
        handAnchoredPrev = root.anchoredPosition;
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
            if(!box.IsStat) ActivateBox(box);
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
    internal static void CaptureLiveCounts() => CaptureCounts();
    private static void CaptureCounts() {
        if(!countsDirty) return;
        foreach(Box box in boxes) {
            if(!KeyViewerPersistence.ShouldPersistBoxCount(box.IsStat, box.IsFoot)) continue;
            if(box.Source != null) box.Source.Count = box.Count;
            else Conf.SetCount(box.Name, box.Count);
        }
    }
    internal static bool FlushCounts(bool immediate = false) {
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
        OverlayPreview.Unregister(FontKey);   // first: a borrowed canvas goes back before it is destroyed
        KvInputQueue.Shutdown();
        ClearKeyTable();
        keyMapOverflow.Clear();
        pollBoxes.Clear();
        uncoveredBoxes.Clear();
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
        rootObj = null;
        footRoot = null;
        footRootObj = null;
        visStateValid = false;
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
        statBoxes.Clear();
        activeBoxes.Clear();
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
