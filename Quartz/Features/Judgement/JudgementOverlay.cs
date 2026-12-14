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
        (OverlaySwitch.Enabled && Conf.Enabled && GameStats.InGame) || UICore.IsReorganizing;
    private static bool gateWant;
    // Roots start visible; keep the updater until it has hidden them once.
    private static bool updaterRan;
    private static bool gateRunning = true;
    internal static void Gate() {
        if(updater == null) return;
        bool want = ShouldShow() || UICore.IsReorganizing;
        bool run = want || gateWant;
        gateWant = want || !updaterRan;
        if(gateRunning == run) return;
        gateRunning = run;
        updater.enabled = run;
    }
    private const int PerfectSlot = 4;
    private static TextMeshProUGUI xPlusLabel;
    private static TextMeshProUGUI xMinusLabel;
    private static TextMeshProUGUI xBorder;
    private static string xPrefix;
    private static readonly Color XPerfectColor = new(0.30f, 0.80f, 1f, 1f);
    private static readonly Color PlusMinusPerfectColor = new(0.38f, 1f, 0.31f, 1f);
    private static readonly string[] SlotPrefix =
        System.Array.ConvertAll(Judgement.SlotColors, c => "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">");
    private static Color XColor() => XPerfectBridge.Native ? XPerfectBridge.NativeXColor() : XPerfectColor;
    private static void SyncBorder(TextMeshProUGUI target, bool show, char[] textBuffer, int start, int length) {
        if(!show) {
            if(xBorder != null && xBorder.gameObject.activeSelf) xBorder.gameObject.SetActive(false);
            return;
        }
        xBorder ??= XPerfectBorder.Create(target);
        if(!xBorder.gameObject.activeSelf) xBorder.gameObject.SetActive(true);
        XPerfectBorder.Sync(target, xBorder, textBuffer, start, length);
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
        canvasObj = UnityUtils.CreateOverlayCanvas("QuartzJudgementCanvas", rootObject.transform, 32756, out raycaster);
        canvasObj.AddComponent<OverlayFontScope>().Key = FontKey;
        GameObject rowObj = new("JudgementRow");
        rowObj.transform.SetParent(canvasObj.transform, false);
        root = rowObj.AddComponent<RectTransform>();
        if(compact) BuildCompactRow(rowObj);
        else BuildMultiLabelRow(rowObj);
        dragObj = ReorganizeHandle.CreateDragSurface(root, () => MainCore.Tr.Get("JUDGEMENT", "Judgement"), Save, ignoreLayout: true);
        ReorganizeHandle.SetAnchorSource(dragObj, () => Conf.AnchorClosest, a => {
            OverlayAnchors.Rebase(root, () => { Conf.Anchor = (int)a; Apply(); });
            Vector2 stored = OverlayCalibration.Unscale(root.anchoredPosition);
            Conf.OffsetX = stored.x;
            Conf.OffsetY = stored.y - BottomMargin;
            Save();
        });
        ReorganizeHandle.SetSizeSource(
            dragObj,
            () => Conf.Size,
            v => { Conf.Size = v; Apply(); },
            0.3f, 3f
        );
        ReorganizeHandle.SetRotationSource(dragObj, () => Conf.Rotation, v => { Conf.Rotation = v; Apply(); });
        updater = canvasObj.AddComponent<Updater>();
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
        GameObject labelObj = new("RowLabel");
        labelObj.transform.SetParent(rowObj.transform, false);
        RectTransform labelRect = labelObj.AddComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.pivot = new Vector2(0.5f, 0.5f);
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        rowLabel = labelObj.AddComponent<TextMeshProUGUI>();
        rowLabel.font = FontManager.For(FontKey);
        rowLabel.alignment = TextAlignmentOptions.Center;
        rowLabel.overflowMode = TextOverflowModes.Overflow;
        rowLabel.richText = true;
        rowLabel.raycastTarget = false;
        TextCompat.NoWrap(rowLabel);
        rowLabel.text = "0";
    }
    public static void Apply() {
        if(root == null) return;
        OverlayAnchor anchor = OverlayAnchors.Parse(Conf.Anchor);
        OverlayAnchors.Pin(root, anchor);
        root.anchoredPosition = OverlayCalibration.Scale(new Vector2(Conf.OffsetX, BottomMargin + Conf.OffsetY));
        root.localEulerAngles = new Vector3(0f, 0f, Conf.Rotation);
        float fontSize = FontSize();
        if(compact) {
            if(rowLabel != null) rowLabel.alignment = OverlayAnchors.HorizontalAlign(anchor);
            ApplyTextStyle(rowLabel, fontSize);
            updater?.MarkLayoutDirty();
            return;
        }
        if(rowLayout != null) {
            rowLayout.childAlignment = OverlayAnchors.LayoutAlign(anchor);
            rowLayout.spacing = RowSpacing();
        }
        foreach(TextMeshProUGUI label in labels) ApplyTextStyle(label, fontSize);
        ApplyTextStyle(xPlusLabel, fontSize);
        ApplyTextStyle(xMinusLabel, fontSize);
        updater?.MarkLayoutDirty();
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
    private static int DigitCount(int n) => JudgementRowFormatter.DigitCount(n);
    private sealed class Updater : MonoBehaviour {
        private readonly int[] cached = new int[Judgement.Slots];
        private readonly Vector4[] lastMultiRects = new Vector4[Judgement.Slots + 2];
        private readonly char[] intBuf = new char[16];
        private char[] rowChars = new char[512];
        private char[] borderChars = new char[320];
        private int cachedPlus = -1;
        private int cachedMinus = -1;
        private bool lastXpMode;
        private bool cacheValid;
        private bool layoutDirty;
        private bool lastShadowEnabled;
        private bool lastReorganizing;
        private float lastFontSize = float.NaN;
        private TMP_FontAsset lastFont;
        private float lastRowSpacing = float.NaN;
        private string lastGap;
        private float lastGapSpacing = float.NaN;
        private bool lastUseUnderlay = TMPTextShadow.UseMaterialUnderlay;
        private float lastUnderlayScale = TMPTextShadow.UnderlayOffsetScale;
        internal void MarkLayoutDirty() => layoutDirty = true;
        private static Vector4 CaptureRect(RectTransform rt) {
            Vector2 min = rt.offsetMin;
            Vector2 max = rt.offsetMax;
            return new Vector4(min.x, min.y, max.x, max.y);
        }
        private bool RectChanged(RectTransform rt, int slot) {
            Vector4 now = CaptureRect(rt);
            if(now == lastMultiRects[slot]) return false;
            lastMultiRects[slot] = now;
            return true;
        }
        private void Update() {
            updaterRan = true;
            if(root == null) return;
            bool isReorganizing = UICore.IsReorganizing;
            bool show = ShouldShow();
            if(raycaster != null && raycaster.enabled != isReorganizing) raycaster.enabled = isReorganizing;
            if(root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if(dragObj != null && dragObj.activeSelf != isReorganizing) dragObj.SetActive(isReorganizing);
            if(!show) return;
            if(isReorganizing) {
                Vector2 stored = OverlayCalibration.Unscale(root.anchoredPosition);
                Conf.OffsetX = stored.x;
                Conf.OffsetY = stored.y - BottomMargin;
            }
            TMP_FontAsset font = FontManager.For(FontKey);
            float fontSize = FontSize();
            if(compact) UpdateCompact(font, fontSize, isReorganizing);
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
            bool shadowEnabled = Conf.TextShadowEnabled;
            bool shadowEnabledChanged = !cacheValid || shadowEnabled != lastShadowEnabled;
            bool xpMode = Conf.ShowXPerfect && XPerfectBridge.Active;
            bool xpModeChanged = xpMode != lastXpMode;
            bool styleChanged = !cacheValid || layoutDirty || fontSize != lastFontSize || font != lastFont
                || xpModeChanged || shadowModeChanged || shadowEnabledChanged;
            bool layoutChanged = styleChanged || spacingChanged;
            int changedMask = 0;
            for(int i = 0; i < labels.Length; i++) {
                TextMeshProUGUI label = labels[i];
                if(label.font != font) label.font = font;
                if(label.fontSize != fontSize) label.fontSize = fontSize;
                int count = i == PerfectSlot && xpMode ? XPerfectBridge.XCount() : Judgement.SlotCount(i);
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
            layoutDirty = false;
            lastFontSize = fontSize;
            lastFont = font;
            lastXpMode = xpMode;
            lastShadowEnabled = shadowEnabled;
            bool anyChanged = changedMask != 0 || plusChanged || minusChanged;
            bool syncShadow = anyChanged && !useUnderlay && shadowEnabled;
            if(layoutChanged || syncShadow) LayoutRebuilder.ForceRebuildLayoutImmediate(root);
            if(layoutChanged || (changedMask & (1 << PerfectSlot)) != 0 || xpModeChanged) {
                bool showBorder = xpMode && XPerfectBridge.Native;
                if(showBorder) {
                    int start = JudgementRowFormatter.WriteInt(intBuf, cached[PerfectSlot]);
                    SyncBorder(labels[PerfectSlot], true, intBuf, start, intBuf.Length - start);
                } else {
                    SyncBorder(labels[PerfectSlot], false, null, 0, 0);
                }
            }
            if(styleChanged) {
                for(int i = 0; i < labels.Length; i++) {
                    ApplyTextStyle(labels[i], fontSize);
                    lastMultiRects[i] = CaptureRect(labels[i].rectTransform);
                }
                if(xpMode) {
                    ApplyTextStyle(xPlusLabel, fontSize);
                    ApplyTextStyle(xMinusLabel, fontSize);
                    lastMultiRects[Judgement.Slots] = CaptureRect(xPlusLabel.rectTransform);
                    lastMultiRects[Judgement.Slots + 1] = CaptureRect(xMinusLabel.rectTransform);
                }
            } else if(!useUnderlay && shadowEnabled && (layoutChanged || anyChanged)) {
                for(int i = 0; i < labels.Length; i++) {
                    if((changedMask & (1 << i)) != 0 || RectChanged(labels[i].rectTransform, i))
                        ApplyTextStyle(labels[i], fontSize);
                }
                if(xpMode) {
                    if(plusChanged || RectChanged(xPlusLabel.rectTransform, Judgement.Slots))
                        ApplyTextStyle(xPlusLabel, fontSize);
                    if(minusChanged || RectChanged(xMinusLabel.rectTransform, Judgement.Slots + 1))
                        ApplyTextStyle(xMinusLabel, fontSize);
                }
            }
        }
        private void UpdateCompact(TMP_FontAsset font, float fontSize, bool isReorganizing) {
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
            bool shadowEnabled = Conf.TextShadowEnabled;
            bool shadowEnabledChanged = !cacheValid || shadowEnabled != lastShadowEnabled;
            bool reorgChanged = isReorganizing != lastReorganizing;
            bool xpMode = Conf.ShowXPerfect && XPerfectBridge.Active;
            bool xpModeChanged = xpMode != lastXpMode;
            bool styleChanged = !cacheValid || layoutDirty || fontSize != lastFontSize || font != lastFont
                || xpModeChanged || shadowModeChanged || shadowEnabledChanged;
            bool spacingChanged = rowSpacing != lastRowSpacing;
            bool layoutChanged = styleChanged || spacingChanged;
            bool changed = layoutChanged || reorgChanged;
            for(int i = 0; i < Judgement.Slots; i++) {
                int count = i == PerfectSlot && xpMode ? XPerfectBridge.XCount() : Judgement.SlotCount(i);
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
            layoutDirty = false;
            lastFontSize = fontSize;
            lastFont = font;
            lastXpMode = xpMode;
            lastRowSpacing = rowSpacing;
            lastShadowEnabled = shadowEnabled;
            lastReorganizing = isReorganizing;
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
            bool needBox = layoutChanged || isReorganizing;
            if(needBox || (!useUnderlay && shadowEnabled)) {
                rowLabel.text = new string(rowChars, 0, rowLen);
            } else {
                rowLabel.SetText(rowChars, 0, rowLen);
            }
            if(needBox) {
                Vector2 pref = rowLabel.GetPreferredValues();
                if(root.sizeDelta != pref) root.sizeDelta = pref;
            }
            if(border) SyncBorder(rowLabel, true, borderChars, 0, borderLen);
            else SyncBorder(rowLabel, false, null, 0, 0);
            if(styleChanged || (!useUnderlay && shadowEnabled)) ApplyTextStyle(rowLabel, fontSize);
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
