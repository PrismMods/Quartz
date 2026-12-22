using System.Globalization;
using Quartz.Core;
using Quartz.Features.Interop;
using Quartz.Game.Stats;
using Quartz.IO;
using Quartz.Resource;
using Quartz.UI;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using TMPro;
using Quartz.Compat.Game;
using Quartz.Overlay;
using Quartz.Features.Overlay;
namespace Quartz.Features.Judgement;
public static class JudgementOverlay {
    public const string FontKey = "judgement";
    public static SettingsFile<JudgementSettings> ConfMgr { get; private set; }
    public static JudgementSettings Conf => ConfMgr.Data;
    internal const float BaseFontSize = 38f;
    private const float BottomMargin = 6.5f;
    private static GameObject canvasObj;
    private static GraphicRaycaster raycaster;
    private static RectTransform root;
    private static HorizontalLayoutGroup rowLayout;
    private static readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[Judgement.Slots];
    private static TextMeshProUGUI rowLabel;
    private static bool compact;
    private static GameObject dragObj;
    private static Updater updater;
    private static bool ShouldShow() =>
        (OverlaySwitch.Enabled && Conf.Enabled && GameStats.InGame) || UICore.IsArranging || OverlayPreview.Is(FontKey);
    private static bool gateWant;
    // Roots start visible; keep the updater until it has hidden them once.
    private static bool updaterRan;
    private static bool gateRunning = true;
    internal static void Gate() {
        if(updater == null) return;
        bool want = ShouldShow() || UICore.IsArranging;
        bool run = want || gateWant;
        gateWant = want || !updaterRan;
        if(gateRunning == run) return;
        gateRunning = run;
        updater.enabled = run;
    }
    private const int PerfectSlot = 4;
    // What a preview shows outside a level, where every count is 0: one count per slot.
    private static readonly int[] Sample = [0, 2, 5, 31, 412, 27, 4, 1, 0];
    // The perfect slot counts X judgements while they are shown.
    private static int Count(int slot, bool xpMode) =>
        OverlayPreview.Is(FontKey) && !GameStats.InLevel ? Sample[slot]
        : slot == PerfectSlot && xpMode ? XPerfectBridge.XCount() : Judgement.SlotCount(slot);
    private static TextMeshProUGUI xPlusLabel;
    private static TextMeshProUGUI xMinusLabel;
    private static TextMeshProUGUI xBorder;
    private static string xPrefix;
    private static readonly Color XPerfectColor = new(0.30f, 0.80f, 1f, 1f);
    private static readonly Color PlusMinusPerfectColor = new(0.38f, 1f, 0.31f, 1f);
    private static readonly string[] SlotHex =
        System.Array.ConvertAll(Judgement.SlotColors, ColorUtility.ToHtmlStringRGB);
    private static readonly string[] SlotPrefix =
        System.Array.ConvertAll(Judgement.SlotColors, c => "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">");
    internal static Color XColor() => XPerfectBridge.Native ? XPerfectBridge.NativeXColor() : XPerfectColor;
    private static void SyncBorder(TextMeshProUGUI target, bool show, string text) {
        if(!show) {
            if(xBorder != null && xBorder.gameObject.activeSelf) xBorder.gameObject.SetActive(false);
            return;
        }
        xBorder ??= XPerfectBorder.Create(target);
        if(!xBorder.gameObject.activeSelf) xBorder.gameObject.SetActive(true);
        XPerfectBorder.Sync(target, xBorder, text);
    }
    private static readonly string PlusMinusPrefix = "<color=#" + ColorUtility.ToHtmlStringRGB(PlusMinusPerfectColor) + ">";
    public static void EnsureConf() => ConfMgr ??= SettingsFile<JudgementSettings>.Loaded("Judgement.json");
    internal static void Rescale(float fx, float fy) {
        EnsureConf();
        Conf.OffsetX *= fx;
        Conf.OffsetY *= fy;
        Apply();
        Save();
    }
    public static void Initialize(GameObject rootObject) {
        if(canvasObj != null) return;
        EnsureConf();
        compact = Conf.CompactRow;
        canvasObj = UnityUtils.CreateOverlayCanvas("QuartzJudgementCanvas", rootObject.transform, 28756, out raycaster);
        canvasObj.AddComponent<OverlayFontScope>().Key = FontKey;
        GameObject rowObj = new("JudgementRow");
        rowObj.transform.SetParent(canvasObj.transform, false);
        root = rowObj.AddComponent<RectTransform>();
        if(compact) BuildCompactRow(rowObj);
        else BuildMultiLabelRow(rowObj);
        dragObj = ReorganizeHandle.CreateDragSurface(root, () => MainCore.Tr.Get("JUDGEMENT", "Judgement"), Moved, ignoreLayout: true);
        ReorganizeHandle.SetLayoutTarget(dragObj, LayoutIds.Judgement);
        ReorganizeHandle.SetAnchorSource(dragObj, () => Conf.AnchorClosest, a => {
            OverlayAnchors.Rebase(root, () => { Conf.Anchor = (int)a; Apply(); });
            Moved();
        }, v => { Conf.AnchorClosest = v; Save(); });
        ReorganizeHandle.SetSizeSource(
            dragObj,
            () => Conf.Size,
            v => { Conf.Size = v; Apply(); },
            0.3f, 3f
        );
        ReorganizeHandle.SetRotationSource(dragObj, () => Conf.Rotation, v => { Conf.Rotation = v; Apply(); });
        updater = canvasObj.AddComponent<Updater>();
        RectTransform[] frame = [root];
        // The end hides the row at once where it rests hidden, or it would flash on the screen until the next Update.
        OverlayPreview.Register(FontKey, () => canvasObj ? canvasObj.GetComponent<Canvas>() : null, () => frame,
            end: () => { if(root) root.gameObject.SetActive(ShouldShow()); });
        gateWant = true;
        updaterRan = false;
        gateRunning = true;
        Apply();
    }
    private static void BuildMultiLabelRow(GameObject rowObj) {
        rowLayout = rowObj.AddComponent<HorizontalLayoutGroup>();
        rowLayout.childAlignment = TextAnchor.MiddleCenter;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;
        ContentSizeFitter fit = rowObj.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        for(int i = 0; i < labels.Length; i++) {
            GameObject obj = new("Judgement_" + i);
            obj.transform.SetParent(rowObj.transform, false);
            obj.AddComponent<RectTransform>();
            TextMeshProUGUI text = obj.AddComponent<TextMeshProUGUI>();
            text.font = FontManager.For(FontKey);
            text.alignment = TextAlignmentOptions.Center;
            text.color = Judgement.SlotColors[i];
            text.raycastTarget = false;
            TextCompat.NoWrap(text);
            text.text = "0";
            labels[i] = text;
        }
        xPlusLabel = CreateJudgementLabel("Judgement_XPlus", PlusMinusPerfectColor);
        xMinusLabel = CreateJudgementLabel("Judgement_XMinus", PlusMinusPerfectColor);
        xPlusLabel.transform.SetSiblingIndex(PerfectSlot);
        xMinusLabel.transform.SetSiblingIndex(PerfectSlot + 2);
        xPlusLabel.gameObject.SetActive(false);
        xMinusLabel.gameObject.SetActive(false);
    }
    private static void BuildCompactRow(GameObject rowObj) {
        HorizontalLayoutGroup layout = rowObj.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        ContentSizeFitter fit = rowObj.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        GameObject labelObj = new("RowLabel");
        labelObj.transform.SetParent(rowObj.transform, false);
        labelObj.AddComponent<RectTransform>();
        rowLabel = labelObj.AddComponent<TextMeshProUGUI>();
        rowLabel.font = FontManager.For(FontKey);
        rowLabel.alignment = TextAlignmentOptions.Center;
        rowLabel.richText = true;
        rowLabel.raycastTarget = false;
        TextCompat.NoWrap(rowLabel);
        rowLabel.text = "0";
    }
    public static void Apply() {
        if(root == null) return;
        OverlayAnchor anchor = OverlayAnchors.Parse(Conf.Anchor);
        OverlayAnchors.Pin(root, anchor);
        if(root.TryGetComponent(out HorizontalLayoutGroup layout)) layout.childAlignment = OverlayAnchors.LayoutAlign(anchor);
        root.anchoredPosition = OverlayCalibration.Scale(new Vector2(Conf.OffsetX, BottomMargin + Conf.OffsetY));
        root.localEulerAngles = new Vector3(0f, 0f, Conf.Rotation);
        float fontSize = FontSize();
        if(compact) {
            ApplyTextStyle(rowLabel, fontSize);
            return;
        }
        rowLayout.spacing = RowSpacing();
        foreach(TextMeshProUGUI label in labels) ApplyTextStyle(label, fontSize);
        ApplyTextStyle(xPlusLabel, fontSize);
        ApplyTextStyle(xMinusLabel, fontSize);
    }
    private static float FontSize() => BaseFontSize * Mathf.Clamp(Conf.Size, 0.3f, 3f);
    private static float RowSpacing() => Mathf.Max(3f, FontSize() * 0.07f) + Mathf.Clamp(Conf.Spacing, -20f, 80f);
    private static void ApplyTextStyle(TextMeshProUGUI label, float fontSize) {
        if(label == null) return;
        label.fontSize = fontSize;
        TMPTextShadow.Apply(
            label,
            Conf.TextShadowEnabled,
            Conf.TextShadowX,
            Conf.TextShadowY,
            Conf.TextShadowSoftness,
            Conf.GetTextShadowColor()
        );
    }
    private static TextMeshProUGUI CreateJudgementLabel(string name, Color color) {
        GameObject obj = new(name);
        obj.transform.SetParent(root, false);
        obj.AddComponent<RectTransform>();
        TextMeshProUGUI text = obj.AddComponent<TextMeshProUGUI>();
        text.font = FontManager.For(FontKey);
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.raycastTarget = false;
        TextCompat.NoWrap(text);
        text.text = "0";
        return text;
    }
    public static void Save() => ConfMgr?.RequestSave();
    // A move lands on the RectTransform (a drag, an undo, the shared editor), in or out of arranging: keep it before saving.
    private static void Moved() {
        CapturePosition();
        Save();
    }
    private static void CapturePosition() {
        if(root == null) return;
        Vector2 stored = OverlayCalibration.Unscale(root.anchoredPosition);
        Conf.OffsetX = stored.x;
        Conf.OffsetY = stored.y - BottomMargin;
    }
    public static void ResetPosition() {
        JudgementSettings def = new();
        OverlayAnchor anchor = OverlayAnchors.Parse(Conf.Anchor);
        Vector2 d = (int)anchor == def.Anchor
            ? new Vector2(def.OffsetX, def.OffsetY)
            : OverlayAnchors.DefaultOffset(anchor) - new Vector2(0f, BottomMargin);
        Conf.OffsetX = d.x;
        Conf.OffsetY = d.y;
        Apply();
        Save();
    }
    public static void SetAnchor(OverlayAnchor anchor) {
        Conf.Anchor = (int)anchor;
        ResetPosition();
    }
    public static void Dispose() {
        if(canvasObj == null) return;
        OverlayPreview.Unregister(FontKey);   // first: a borrowed canvas goes back before it is destroyed
        ConfMgr?.Save();
        Object.Destroy(canvasObj);
        canvasObj = null;
        raycaster = null;
        root = null;
        rowLayout = null;
        rowLabel = null;
        System.Array.Clear(labels, 0, labels.Length);
        xPlusLabel = null;
        xMinusLabel = null;
        xBorder = null;
        dragObj = null;
        updater = null;
    }
    private static int DigitCount(int n) {
        if(n < 0) n = n == int.MinValue ? int.MaxValue : -n;
        if(n < 10) return 1;
        if(n < 100) return 2;
        if(n < 1000) return 3;
        if(n < 10000) return 4;
        if(n < 100000) return 5;
        if(n < 1000000) return 6;
        if(n < 10000000) return 7;
        if(n < 100000000) return 8;
        return n < 1000000000 ? 9 : 10;
    }
    private sealed class Updater : MonoBehaviour {
        private readonly int[] cached = new int[Judgement.Slots];
        private int cachedPlus = -1;
        private int cachedMinus = -1;
        private bool lastXpMode;
        private bool cacheValid;
        private float lastFontSize = float.NaN;
        private TMP_FontAsset lastFont;
        private float lastRowSpacing = float.NaN;
        private string lastGap;
        private char[] rowChars = new char[512];
        private char[] borderChars = new char[320];
        private float lastGapSpacing = float.NaN;
        private bool lastUseUnderlay = TMPTextShadow.UseMaterialUnderlay;
        private float lastUnderlayScale = TMPTextShadow.UnderlayOffsetScale;
        private void Update() {
            updaterRan = true;
            if(root == null) return;
            bool isReorganizing = UICore.IsReorganizing;
            bool arranging = UICore.IsArranging;
            bool show = ShouldShow();
            if(raycaster != null && raycaster.enabled != isReorganizing) raycaster.enabled = isReorganizing;
            if(root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if(dragObj != null && dragObj.activeSelf != isReorganizing) dragObj.SetActive(isReorganizing);
            if(!show) return;
            // Arranging copies the RectTransform into Conf every frame: a shared-editor SetBox must move the RectTransform (or this capture skip shared sessions), or it is overwritten.
            if(arranging) CapturePosition();
            TMP_FontAsset font = FontManager.For(FontKey);
            float fontSize = FontSize();
            if(compact) UpdateCompact(font, fontSize);
            else UpdateMultiLabel(font, fontSize);
        }
        private void UpdateMultiLabel(TMP_FontAsset font, float fontSize) {
            float rowSpacing = RowSpacing();
            bool spacingChanged = rowSpacing != lastRowSpacing;
            if(spacingChanged) {
                rowLayout.spacing = rowSpacing;
                lastRowSpacing = rowSpacing;
            }
            bool useUnderlay = TMPTextShadow.UseMaterialUnderlay;
            float underlayScale = TMPTextShadow.UnderlayOffsetScale;
            bool shadowModeChanged = useUnderlay != lastUseUnderlay || underlayScale != lastUnderlayScale;
            if(shadowModeChanged) {
                lastUseUnderlay = useUnderlay;
                lastUnderlayScale = underlayScale;
            }
            bool xpMode = Conf.ShowXPerfect && XPerfectBridge.Active;
            bool xpModeChanged = xpMode != lastXpMode;
            bool styleChanged = !cacheValid || fontSize != lastFontSize || font != lastFont
                || xpModeChanged || shadowModeChanged;
            bool layoutChanged = styleChanged || spacingChanged;
            int changedMask = 0;
            for(int i = 0; i < labels.Length; i++) {
                TextMeshProUGUI label = labels[i];
                if(label.font != font) label.font = font;
                if(label.fontSize != fontSize) label.fontSize = fontSize;
                int count = Count(i, xpMode);
                if(!cacheValid || count != cached[i] || xpModeChanged) {
                    if(!cacheValid || DigitCount(count) != DigitCount(cached[i])) layoutChanged = true;
                    cached[i] = count;
                    UnityUtils.SetCount(label, count);
                    changedMask |= 1 << i;
                }
            }
            UpdateXPerfectLabels(xpMode, xpModeChanged, font, fontSize, ref layoutChanged, out bool plusChanged, out bool minusChanged);
            if(xpModeChanged) labels[PerfectSlot].color = xpMode ? XColor() : Judgement.SlotColors[PerfectSlot];
            cacheValid = true;
            lastFontSize = fontSize;
            lastFont = font;
            lastXpMode = xpMode;
            bool anyChanged = changedMask != 0 || plusChanged || minusChanged;
            bool syncShadow = anyChanged && !useUnderlay && Conf.TextShadowEnabled;
            if(layoutChanged || syncShadow) LayoutRebuilder.ForceRebuildLayoutImmediate(root);
            if(layoutChanged || (changedMask & (1 << PerfectSlot)) != 0 || xpModeChanged) {
                bool showBorder = xpMode && XPerfectBridge.Native;
                SyncBorder(
                    labels[PerfectSlot],
                    showBorder,
                    showBorder ? cached[PerfectSlot].ToString(CultureInfo.InvariantCulture) : null
                );
            }
            if(styleChanged || ((layoutChanged || syncShadow) && !useUnderlay)) {
                for(int i = 0; i < labels.Length; i++) ApplyTextStyle(labels[i], fontSize);
                if(xpMode) {
                    ApplyTextStyle(xPlusLabel, fontSize);
                    ApplyTextStyle(xMinusLabel, fontSize);
                }
            } else if(!useUnderlay) {
                if(changedMask != 0) {
                    for(int i = 0; i < labels.Length; i++) {
                        if((changedMask & (1 << i)) != 0) ApplyTextStyle(labels[i], fontSize);
                    }
                }
                if(xpMode && plusChanged) ApplyTextStyle(xPlusLabel, fontSize);
                if(xpMode && minusChanged) ApplyTextStyle(xMinusLabel, fontSize);
            }
        }
        private void UpdateCompact(TMP_FontAsset font, float fontSize) {
            if(rowLabel.font != font) rowLabel.font = font;
            if(rowLabel.fontSize != fontSize) rowLabel.fontSize = fontSize;
            float rowSpacing = RowSpacing();
            bool useUnderlay = TMPTextShadow.UseMaterialUnderlay;
            float underlayScale = TMPTextShadow.UnderlayOffsetScale;
            bool shadowModeChanged = useUnderlay != lastUseUnderlay || underlayScale != lastUnderlayScale;
            if(shadowModeChanged) {
                lastUseUnderlay = useUnderlay;
                lastUnderlayScale = underlayScale;
            }
            bool xpMode = Conf.ShowXPerfect && XPerfectBridge.Active;
            bool xpModeChanged = xpMode != lastXpMode;
            bool styleChanged = !cacheValid || fontSize != lastFontSize || font != lastFont
                || xpModeChanged || shadowModeChanged;
            bool spacingChanged = rowSpacing != lastRowSpacing;
            bool layoutChanged = styleChanged || spacingChanged;
            bool changed = layoutChanged;
            for(int i = 0; i < Judgement.Slots; i++) {
                int count = Count(i, xpMode);
                if(!cacheValid || count != cached[i] || xpModeChanged) {
                    if(!cacheValid || DigitCount(count) != DigitCount(cached[i])) layoutChanged = true;
                    cached[i] = count;
                    changed = true;
                }
            }
            if(xpMode) {
                int plus = XPerfectBridge.EarlyCount();
                if(!cacheValid || plus != cachedPlus || xpModeChanged) {
                    if(!cacheValid || DigitCount(plus) != DigitCount(cachedPlus)) layoutChanged = true;
                    cachedPlus = plus;
                    changed = true;
                }
                int minus = XPerfectBridge.LateCount();
                if(!cacheValid || minus != cachedMinus || xpModeChanged) {
                    if(!cacheValid || DigitCount(minus) != DigitCount(cachedMinus)) layoutChanged = true;
                    cachedMinus = minus;
                    changed = true;
                }
            }
            cacheValid = true;
            lastFontSize = fontSize;
            lastFont = font;
            lastXpMode = xpMode;
            lastRowSpacing = rowSpacing;
            if(!changed) return;
            if(xpModeChanged || xPrefix == null) xPrefix = "<color=#" + ColorUtility.ToHtmlStringRGB(XColor()) + ">";
            bool border = xpMode && XPerfectBridge.Native;
            if(lastGap == null || rowSpacing != lastGapSpacing) {
                lastGap = "<space=" + rowSpacing.ToString("0.##", CultureInfo.InvariantCulture) + "px>";
                lastGapSpacing = rowSpacing;
            }
            JudgementRowFormatter.BuildCompactRow(
                ref rowChars, out int rowLen, ref borderChars, out int borderLen, border,
                SlotPrefix, PlusMinusPrefix, xPrefix, lastGap, cached, xpMode, cachedPlus, cachedMinus, PerfectSlot
            );
            rowLabel.text = new string(rowChars, 0, rowLen);
            if(layoutChanged || (!useUnderlay && Conf.TextShadowEnabled))
                LayoutRebuilder.ForceRebuildLayoutImmediate(root);
            SyncBorder(rowLabel, border, border ? new string(borderChars, 0, borderLen) : null);
            if(styleChanged || !useUnderlay) ApplyTextStyle(rowLabel, fontSize);
        }
        private void UpdateXPerfectLabels(
            bool xpMode, bool xpModeChanged, TMP_FontAsset font, float fontSize,
            ref bool layoutChanged, out bool plusChanged, out bool minusChanged
        ) {
            plusChanged = false;
            minusChanged = false;
            if(xPlusLabel == null || xMinusLabel == null) return;
            if(xPlusLabel.gameObject.activeSelf != xpMode) {
                xPlusLabel.gameObject.SetActive(xpMode);
                xMinusLabel.gameObject.SetActive(xpMode);
                layoutChanged = true;
            }
            if(!xpMode) return;
            if(xPlusLabel.font != font) xPlusLabel.font = font;
            if(xMinusLabel.font != font) xMinusLabel.font = font;
            if(xPlusLabel.fontSize != fontSize) xPlusLabel.fontSize = fontSize;
            if(xMinusLabel.fontSize != fontSize) xMinusLabel.fontSize = fontSize;
            int plus = XPerfectBridge.EarlyCount();
            if(!cacheValid || plus != cachedPlus || xpModeChanged) {
                if(!cacheValid || DigitCount(plus) != DigitCount(cachedPlus)) layoutChanged = true;
                cachedPlus = plus;
                UnityUtils.SetCount(xPlusLabel, plus);
                plusChanged = true;
            }
            int minus = XPerfectBridge.LateCount();
            if(!cacheValid || minus != cachedMinus || xpModeChanged) {
                if(!cacheValid || DigitCount(minus) != DigitCount(cachedMinus)) layoutChanged = true;
                cachedMinus = minus;
                UnityUtils.SetCount(xMinusLabel, minus);
                minusChanged = true;
            }
        }
    }
}
