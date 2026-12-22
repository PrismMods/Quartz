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
using Quartz.Overlay;
using Quartz.Features.Overlay;
namespace Quartz.Features.Combo;
public static class ComboOverlay {
    public const string FontKey = "combo";
    public static SettingsFile<ComboSettings> ConfMgr { get; private set; }
    public static ComboSettings Conf => ConfMgr.Data;
    private static GameObject canvasObj;
    private static GraphicRaycaster raycaster;
    private static RectTransform root;
    private static TextMeshProUGUI valueText;
    private static TextMeshProUGUI captionText;
    private static GameObject dragObj;
    private static Updater updater;
    private static bool ShouldShow() =>
        (OverlaySwitch.Enabled && Conf.Enabled && Conf.ShowCounter && GameStats.InGame) || UICore.IsArranging || OverlayPreview.Is(FontKey);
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
    private const float VerticalGap = 32f;
    private const float CaptionGap = 24f;
    // Caption sits on the value's baseline and its own cap height, not on line boxes, so tight-metric fonts don't collide.
    // These are Cookie Run's descent and ascent-to-cap gap (per em), which the default offsets were tuned on.
    private const float RefDescent = 0.335f;
    private const float RefCapGap = 0.319f;
    private static float PerEm(TMP_FontAsset font, float line) =>
        font == null || font.faceInfo.pointSize <= 0f ? 0f : line / font.faceInfo.pointSize * font.faceInfo.scale;
    public static void EnsureConf() => ConfMgr ??= SettingsFile<ComboSettings>.Loaded("Combo.json");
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
        canvasObj = UnityUtils.CreateOverlayCanvas("QuartzComboCanvas", rootObject.transform, 28757, out raycaster);
        canvasObj.AddComponent<OverlayFontScope>().Key = FontKey;
        GameObject rootObj = new("ComboRoot");
        rootObj.transform.SetParent(canvasObj.transform, false);
        root = rootObj.AddComponent<RectTransform>();
        valueText = CreateLabel(root, "Value");
        captionText = CreateLabel(root, "Caption");
        dragObj = ReorganizeHandle.CreateDragSurface(root, () => MainCore.Tr.Get("COMBO", "Combo"), Moved);
        ReorganizeHandle.SetLayoutTarget(dragObj, LayoutIds.Combo);
        ReorganizeHandle.SetAnchorSource(dragObj, () => Conf.AnchorClosest, a => {
            OverlayAnchors.Rebase(root, () => { Conf.Anchor = (int)a; Apply(); });
            Moved();
        }, v => { Conf.AnchorClosest = v; Save(); });
        ReorganizeHandle.SetSizeSource(
            dragObj,
            () => Conf.MasterSize,
            v => { Conf.MasterSize = v; Apply(); },
            0.25f, 3f
        );
        ReorganizeHandle.SetRotationSource(dragObj, () => Conf.Rotation, v => { Conf.Rotation = v; Apply(); });
        updater = canvasObj.AddComponent<Updater>();
        RectTransform[] frame = [root];
        // The end hides the element at once where it rests hidden: given back as it was lent, it would flash on the screen
        // until the next Update.
        OverlayPreview.Register(FontKey, () => canvasObj ? canvasObj.GetComponent<Canvas>() : null, () => frame,
            end: () => { if(root) root.gameObject.SetActive(ShouldShow()); }, shown: () => root ? root.gameObject : null);
        gateWant = true;
        updaterRan = false;
        gateRunning = true;
        Apply();
    }
    private static TextMeshProUGUI CreateLabel(Transform parent, string name) {
        GameObject obj = new(name);
        obj.transform.SetParent(parent, false);
        obj.AddComponent<RectTransform>();
        TextMeshProUGUI text = obj.AddComponent<TextMeshProUGUI>();
        text.font = FontManager.For(FontKey);
        text.color = Color.white;
        text.raycastTarget = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.text = "";
        return text;
    }
    public static void Apply() {
        if(root == null) return;
        ApplyFont();
        ApplyAnchor();
        root.anchoredPosition = GetDefaultPosition();
        root.localScale = Vector3.one * Mathf.Max(0.01f, Conf.MasterSize);
        root.localEulerAngles = new Vector3(0f, 0f, Conf.Rotation);
        ApplyCaption();
        ApplyValueMaterial();
        ApplyCaptionMaterial();
    }
    private static OverlayAnchor Anchor => OverlayAnchors.Parse(Conf.Anchor);
    private static bool relayout = true;
    private static void ApplyLabelAnchor(TextMeshProUGUI label, Vector2 labelAnchor, OverlayAnchor anchor) {
        if(label == null) return;
        RectTransform rt = label.rectTransform;
        rt.anchorMin = labelAnchor;
        rt.anchorMax = labelAnchor;
        rt.pivot = labelAnchor;
        label.alignment = OverlayAnchors.HorizontalAlign(anchor);
    }
    private static void ApplyAnchor() {
        OverlayAnchor anchor = Anchor;
        Vector2 a = OverlayAnchors.Vector(anchor);
        Vector2 labelAnchor = new(a.x, 1f);
        ApplyLabelAnchor(valueText, labelAnchor, anchor);
        ApplyLabelAnchor(captionText, labelAnchor, anchor);
        root.anchorMin = a;
        root.anchorMax = a;
        root.pivot = a;
        relayout = true;
    }
    private static float TopBand() => OverlayAnchors.IsTop(Anchor)
        ? OverlayLayout.BottomEdge(ProgressBarBandId, NoProgressBarBand) + VerticalGap
        : 0f;
    private static void ApplyFont() {
        TMP_FontAsset font = FontManager.For(FontKey);
        if(valueText != null) valueText.font = font;
        if(captionText != null) captionText.font = font;
    }
    private static void ApplyCaption() {
        if(captionText == null) return;
        string caption = Conf.CaptionText ?? "Combo";
        if(Conf.XPerfectComboEnabled && XPerfectBridge.Active) caption = "X" + caption;
        captionText.text = caption;
        captionText.gameObject.SetActive(Conf.ShowCaption);
    }
    private const string ProgressBarBandId = "progressbar";
    private const float NoProgressBarBand = 0f;
    private static Vector2 GetDefaultPosition() {
        float y = -(TopBand() + Conf.OffsetY);
        return OverlayCalibration.Scale(new Vector2(Conf.OffsetX, y));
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
        Conf.OffsetY = GetOffsetYFromPosition(stored.y);
    }
    public static void ResetPosition() {
        ComboSettings def = new();
        OverlayAnchor anchor = Anchor;
        Vector2 d = OverlayAnchors.DefaultOffset(anchor);
        Conf.OffsetX = (int)anchor == def.Anchor ? def.OffsetX : d.x;
        Conf.OffsetY = OverlayAnchors.IsTop(anchor) ? def.OffsetY : -d.y;
        Apply();
        Save();
    }
    public static void SetAnchor(OverlayAnchor anchor) {
        Conf.Anchor = (int)anchor;
        ResetPosition();
    }
    public static void ApplyCountShadow() => ApplyValueMaterial();
    public static void ApplyCaptionShadow() => ApplyCaptionMaterial();
    public static void Dispose() {
        if(canvasObj == null) return;
        OverlayPreview.Unregister(FontKey);   // first: a borrowed canvas goes back before its position is kept
        CapturePosition();
        ConfMgr?.Save();
        Object.Destroy(canvasObj);
        canvasObj = null;
        raycaster = null;
        root = null;
        valueText = null;
        captionText = null;
        dragObj = null;
        updater = null;
    }
    private static float GetOffsetYFromPosition(float anchoredY) {
        return -(anchoredY + TopBand());
    }
    private static void ApplyValueMaterial() {
        if(valueText == null) return;
        ApplyThickness(valueText, Conf.CountThickness);
        TMPTextShadow.Apply(
            valueText,
            Conf.CountShadowEnabled,
            Conf.CountShadowX,
            Conf.CountShadowY,
            Conf.CountShadowSoftness,
            Conf.GetCountShadowColor()
        );
    }
    private static void ApplyCaptionMaterial() {
        if(captionText == null) return;
        TMPTextShadow.Apply(
            captionText,
            Conf.CaptionShadowEnabled,
            Conf.CaptionShadowX,
            Conf.CaptionShadowY,
            Conf.CaptionShadowSoftness,
            Conf.GetCaptionShadowColor()
        );
    }
    private static Material thicknessMat;
    private static float lastThicknessDilate = float.NaN;
    private static void ApplyThickness(TextMeshProUGUI text, float dilate) {
        float clamped = Mathf.Clamp(dilate, -1f, 1f);
        if(clamped == lastThicknessDilate && ReferenceEquals(text.fontSharedMaterial, thicknessMat)) return;
        Material mat = text.fontMaterial;
        if(mat == null) return;
        mat.SetFloat("_FaceDilate", clamped);
        thicknessMat = text.fontSharedMaterial;
        lastThicknessDilate = clamped;
    }
    private static readonly string[] DigitSamples = [
        "0", "00", "000", "0000", "00000", "000000",
        "0000000", "00000000", "000000000", "0000000000",
    ];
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
    private static string DigitSample(int digits) =>
        DigitSamples[Mathf.Clamp(digits, 1, DigitSamples.Length) - 1];
    private sealed class Updater : MonoBehaviour {
        private int cachedCount = -1;
        private int lastValueDigits = -1;
        private float lastBaseValueSize = float.NaN;
        private Color lastColor;
        private bool lastCaptionShown;
        private float lastBaseCaptionSize = float.NaN;
        private float lastCaptionOffsetY = float.NaN;
        private float lastCaptionPosY = float.NaN;
        private float lastValuePosY = float.NaN;
        private float lastPulse = float.NaN;
        private float lastCapPulse = float.NaN;
        private float lastBlockH = float.NaN;
        private float lastOverhang = float.NaN;
        private float cachedFontMetricTop;
        private float cachedBaseCapTop;
        private float cachedOverhang;
        private float cachedValueH;
        private string lastCaptionText;
        private bool lastCountShadowEnabled = true;
        private bool lastCaptionShadowEnabled = true;
        private bool lastUseUnderlay = TMPTextShadow.UseMaterialUnderlay;
        private float lastUnderlayScale = TMPTextShadow.UnderlayOffsetScale;
        private void Update() {
            updaterRan = true;
            if(root == null || valueText == null) return;
            bool isReorganizing = UICore.IsReorganizing;
            bool arranging = UICore.IsArranging;
            bool show = ShouldShow();
            if(raycaster != null && raycaster.enabled != isReorganizing) raycaster.enabled = isReorganizing;
            if(root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if(dragObj != null && dragObj.activeSelf != isReorganizing) dragObj.SetActive(isReorganizing);
            if(!show) return;
            // Arranging copies the RectTransform into Conf every frame: a shared-editor SetBox must move the RectTransform (or this capture skip shared sessions), or it is overwritten.
            if(arranging) CapturePosition();
            bool useUnderlay = TMPTextShadow.UseMaterialUnderlay;
            float underlayScale = TMPTextShadow.UnderlayOffsetScale;
            bool shadowModeChanged = useUnderlay != lastUseUnderlay || underlayScale != lastUnderlayScale;
            if(shadowModeChanged) {
                lastUseUnderlay = useUnderlay;
                lastUnderlayScale = underlayScale;
            }
            TMP_FontAsset font = FontManager.For(FontKey);
            bool fontChanged = false;
            if(valueText.font != font) {
                valueText.font = font;
                fontChanged = true;
            }
            bool captionFontChanged = false;
            if(captionText != null && captionText.font != font) {
                captionText.font = font;
                captionFontChanged = true;
            }
            int count = (arranging || (OverlayPreview.Is(FontKey) && !GameStats.InLevel)) && Combo.Count <= 0 ? 42 : Combo.Count;
            (float pulseUnit, float pulseIntensity) = Combo.EvaluatePulse(1f, Conf.PulseDuration);
            float pulse = 1f + (pulseUnit - 1f) * Mathf.Max(0f, Conf.CountPulseScale);
            float capPulse = 1f + (pulseUnit - 1f) * Mathf.Max(0f, Conf.LabelPulseScale);
            float baseValueSize = Conf.FontSize;
            Color color = Conf.GetComboColor(count);
            bool textChanged = count != cachedCount;
            bool valueSizeChanged = baseValueSize != lastBaseValueSize;
            int digits = DigitCount(count);
            bool valueDigitsChanged = digits != lastValueDigits;
            if(valueSizeChanged) {
                valueText.fontSize = baseValueSize;
                lastBaseValueSize = baseValueSize;
            }
            if(color != lastColor) {
                valueText.color = color;
                lastColor = color;
            }
            bool measured = fontChanged || valueSizeChanged || valueDigitsChanged;
            if(measured) {
                Vector2 pref = valueText.GetPreferredValues(DigitSample(digits));
                valueText.rectTransform.sizeDelta = new Vector2(Mathf.Max(pref.x, 200f), pref.y);
                lastValueDigits = digits;
                relayout = true;
            }
            if(textChanged || measured) {
                cachedCount = count;
                UnityUtils.SetCount(valueText, count);
            }
            bool captionShown = captionText != null && Conf.ShowCaption;
            float baseCaptionSize = baseValueSize * Conf.CaptionScale;
            float labelKick = pulseIntensity * Conf.LabelPulseOffsetY;
            bool capSizeChanged = false;
            bool capTextChanged = false;
            bool capBecameShown = false;
            if(captionText != null) {
                if(captionShown) {
                    capSizeChanged = baseCaptionSize != lastBaseCaptionSize;
                    capTextChanged = captionText.text != lastCaptionText;
                    capBecameShown = !lastCaptionShown;
                    if(capSizeChanged) {
                        captionText.fontSize = baseCaptionSize;
                        lastBaseCaptionSize = baseCaptionSize;
                    }
                    if(capBecameShown || capSizeChanged || captionFontChanged) captionText.color = Color.white;
                    if(captionFontChanged || capSizeChanged || capTextChanged || capBecameShown) {
                        Vector2 capPref = captionText.GetPreferredValues(captionText.text);
                        captionText.rectTransform.sizeDelta = new Vector2(Mathf.Max(capPref.x, 200f), capPref.y);
                        lastCaptionText = captionText.text;
                        relayout = true;
                    }
                } else if(lastCaptionShown) {
                    relayout = true;
                }
            }
            bool pulseChanged = pulse != lastPulse || capPulse != lastCapPulse;
            if(pulseChanged) {
                valueText.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
                if(captionText != null) captionText.rectTransform.localScale = new Vector3(capPulse, capPulse, 1f);
                lastPulse = pulse;
                lastCapPulse = capPulse;
            }
            bool layoutUpdated = false;
            if(relayout || Conf.CaptionOffsetY != lastCaptionOffsetY) {
                relayout = false;
                lastCaptionOffsetY = Conf.CaptionOffsetY;
                float valueH = valueText.rectTransform.sizeDelta.y;
                float fontMetricTop = 0f;
                float baseCapTop = 0f;
                float baseCapBottom = 0f;
                if(captionShown && captionText != null) {
                    TMP_FontAsset vf = valueText.font, cf = captionText.font;
                    float valueBaseline = baseValueSize * PerEm(vf, vf != null ? vf.faceInfo.ascentLine : 0f);
                    float capGap = baseCaptionSize * PerEm(cf, cf != null ? cf.faceInfo.ascentLine - cf.faceInfo.capLine : 0f);
                    fontMetricTop = valueBaseline + baseValueSize * RefDescent + baseCaptionSize * RefCapGap - capGap;
                    baseCapTop = fontMetricTop + CaptionGap + Conf.CaptionOffsetY;
                    baseCapBottom = baseCapTop + captionText.rectTransform.sizeDelta.y;
                }
                float overhang = Mathf.Max(0f, -baseCapTop);
                float blockH = Mathf.Max(1f, Mathf.Max(valueH, baseCapBottom) + overhang);
                cachedFontMetricTop = fontMetricTop;
                cachedBaseCapTop = baseCapTop;
                cachedOverhang = overhang;
                cachedValueH = valueH;
                if(blockH != lastBlockH || overhang != lastOverhang) {
                    Vector2 a = OverlayAnchors.Vector(Anchor);
                    root.sizeDelta = new Vector2(768f, blockH);
                    root.pivot = new Vector2(a.x, a.y == 1f ? 1f - overhang / blockH : a.y);
                    lastBlockH = blockH;
                    lastOverhang = overhang;
                    layoutUpdated = true;
                }
                lastCaptionPosY = float.NaN;
                lastValuePosY = float.NaN;
            }
            float originDepth = cachedFontMetricTop > 0f ? cachedFontMetricTop : cachedValueH;
            float origin = Mathf.Clamp(Conf.PulseOrigin, 0, 2) * 0.5f;
            float valuePosY = -cachedOverhang + origin * originDepth * (pulse - 1f);
            if(valuePosY != lastValuePosY) {
                valueText.rectTransform.anchoredPosition = new Vector2(0f, valuePosY);
                lastValuePosY = valuePosY;
            }
            bool capPosChanged = false;
            if(captionShown && captionText != null) {
                float capPosY = -(cachedOverhang + cachedBaseCapTop + cachedFontMetricTop * (pulse - 1f) * (1f - origin)) + labelKick;
                if(capPosY != lastCaptionPosY) {
                    captionText.rectTransform.anchoredPosition = new Vector2(0f, capPosY);
                    lastCaptionPosY = capPosY;
                    capPosChanged = true;
                }
            }
            bool countShadowOn = Conf.CountShadowEnabled;
            bool countShadowChanged = countShadowOn != lastCountShadowEnabled;
            lastCountShadowEnabled = countShadowOn;
            if(fontChanged || shadowModeChanged || valueSizeChanged || countShadowChanged
                || (!useUnderlay && countShadowOn && (textChanged || valueDigitsChanged || pulseChanged || layoutUpdated))) {
                ApplyValueMaterial();
            }
            if(captionText != null) {
                bool captionShadowOn = Conf.CaptionShadowEnabled;
                bool captionShadowChanged = captionShadowOn != lastCaptionShadowEnabled;
                lastCaptionShadowEnabled = captionShadowOn;
                if(captionShown) {
                    if(captionFontChanged || shadowModeChanged || capSizeChanged || capBecameShown || captionShadowChanged
                        || (!useUnderlay && captionShadowOn && (capTextChanged || pulseChanged || capPosChanged || layoutUpdated))) {
                        ApplyCaptionMaterial();
                    }
                } else if(lastCaptionShown || captionFontChanged || shadowModeChanged || captionShadowChanged) {
                    ApplyCaptionMaterial();
                }
                lastCaptionShown = captionShown;
            }
        }
    }
}
