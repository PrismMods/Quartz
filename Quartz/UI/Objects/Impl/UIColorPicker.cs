using Quartz.Core;
using Quartz.Tween;
using Quartz.UI.Generator;
using Quartz.UI.Utility;
using GTweens.Builders;
using GTweens.Easings;
using GTweens.Tweens;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GTweenExtensions = GTweens.Extensions.GTweenExtensions;
using TMPro;
namespace Quartz.UI.Objects.Impl;
public sealed partial class UIColorPicker : UIObject {
    private const int TextureSize = 256;
    private const float PopupScale = 0.9f;
    private const float RingInner = 0.37f;
    private const float RingOuter = 0.49f;
    private const float TriangleRadius = 0.32f;
    public Color DefaultValue { get; }
    public TextMeshProUGUI Label { get; }
    public Color Value { get; private set; }
    public bool Expanded { get; private set; }
    public Action<bool> OnExpandedChanged { get; set; }
    private static readonly string[] RgbLabels = ["R", "G", "B", "A"];
    private static readonly string[] HsvLabels = ["H", "S", "V", "A"];
    private static readonly string[] OklchLabels = ["L", "C", "H", "A"];
    private static readonly float[] UnitMaxs = [1f, 1f, 1f, 1f];
    private static readonly float[] OklchMaxs = [1f, OklchMaxChroma, 360f, 1f];
    private static readonly string[] StandardFormats = ["F2", "F2", "F2", "F2"];
    private static readonly string[] OklchFormats = ["F2", "F3", "F0", "F2"];
    private static readonly Color AlphaChannelColor = new(0.45f, 0.45f, 0.45f, 1f);
    private static readonly Color[] RgbChannelColors = [
        new(1f, 0.42f, 0.44f, 1f),
        new(0.48f, 0.82f, 0.48f, 1f),
        new(0.56f, 0.56f, 0.9f, 1f),
        AlphaChannelColor
    ];
    private static readonly float[] channelScratch = new float[4];
    private static readonly Color[] colorScratch = new Color[4];
    private readonly RectTransform canvasRect;
    private readonly Func<UIColorPicker, PopupParts> buildPopup;
    private bool popupBuilt;
    private bool tickRegistered;
    private RectTransform popupRect;
    private GameObject popup;
    private GameObject popupBlocker;
    private CanvasGroup popupCanvas;
    private GameObject body;
    private RectTransform bodyRect;
    private CanvasGroup bodyCanvas;
    public Image Preview => preview;
    public TextMeshProUGUI PreviewLabel => previewLabel;
    private readonly Image preview;
    private readonly TextMeshProUGUI previewLabel;
    private RectTransform wheelRect;
    private RectTransform hueHandle;
    private RectTransform colorHandle;
    private readonly UIInput hexInput;
    private readonly Image hexOutline;
    private UISlider[] sliders;
    private Image rgbModeBackground;
    private Image hsvModeBackground;
    private TextMeshProUGUI rgbModeLabel;
    private TextMeshProUGUI hsvModeLabel;
    private Image oklchModeBackground;
    private TextMeshProUGUI oklchModeLabel;
    private readonly Action<Color> onChanged;
    private readonly Action<Color> onComplete;
    private static readonly Color32[] sharedPixels = new Color32[TextureSize * TextureSize];
    private Texture2D texture;
    private Sprite textureSprite;
    private readonly float popupWidth;
    private readonly float popupHeight;
    private float hue;
    private float saturation;
    private float brightness;
    private float renderedHue = -1f;
    private bool suppressHex;
    private Color? pendingHexColor;
    private UIColorMode mode;
    public UIColorMode Mode => mode;
    public bool HsvMode => mode == UIColorMode.Hsv;
    private float handleLayoutSize = -1f;
    private DragTarget dragTarget;
    private GTween popupTween, validationTween;
    private enum DragTarget { None, Hue, Triangle }
    internal UIColorPicker(
        string id,
        RectTransform rect,
        Image preview,
        TextMeshProUGUI previewLabel,
        TextMeshProUGUI label,
        UIInput hexInput,
        Image sharedOutline,
        Color defaultValue,
        Color value,
        Action<Color> onChanged,
        Action<Color> onComplete,
        float popupWidth,
        float popupHeight,
        Func<UIColorPicker, PopupParts> buildPopup
    ) : base(id, rect) {
        canvasRect = UICore.CanvasRect;
        this.preview = preview;
        this.previewLabel = previewLabel;
        Label = label;
        this.hexInput = hexInput;
        hexOutline = sharedOutline;
        hexInput.FlashOnExternalChange = false;
        this.onChanged = onChanged;
        this.onComplete = onComplete;
        this.popupWidth = popupWidth;
        this.popupHeight = popupHeight;
        this.buildPopup = buildPopup;
        DefaultValue = defaultValue;
        mode = UIColorMode.Rgb;
        Set(value, false);
        OnDisposed += () => {
            if(popup != null) UnityEngine.Object.Destroy(popup);
            if(popupBlocker != null) UnityEngine.Object.Destroy(popupBlocker);
        };
    }
    public void Reset() {
        Set(DefaultValue);
        onComplete?.Invoke(Value);
    }
    public void Set(Color value, bool invoke = true) {
        if(IsDisposed) return;
        value.r = Mathf.Clamp01(value.r);
        value.g = Mathf.Clamp01(value.g);
        value.b = Mathf.Clamp01(value.b);
        value.a = Mathf.Clamp01(value.a);
        bool changed = Value != value;
        Value = value;
        Color.RGBToHSV(value, out float h, out saturation, out brightness);
        if(saturation > 0.0001f && brightness > 0.0001f) hue = h;
        SyncOklch();
        UpdateVisuals();
        if(invoke) onChanged?.Invoke(Value);
        FlashIfExternal(changed, invoke);
    }
    public void SetMode(bool useHsv) => SetMode(useHsv ? UIColorMode.Hsv : UIColorMode.Rgb);
    public void SetMode(UIColorMode to) {
        if(IsDisposed) return;
        mode = to;
        if(!popupBuilt) return;
        ApplyModeToPopup();
    }
    private void ApplyModeToPopup() {
        TintTab(rgbModeBackground, rgbModeLabel, UIColorMode.Rgb);
        TintTab(hsvModeBackground, hsvModeLabel, UIColorMode.Hsv);
        TintTab(oklchModeBackground, oklchModeLabel, UIColorMode.Oklch);
        string[] labels = mode switch {
            UIColorMode.Hsv => HsvLabels,
            UIColorMode.Oklch => OklchLabels,
            _ => RgbLabels,
        };
        float[] maxs = mode == UIColorMode.Oklch ? OklchMaxs : UnitMaxs;
        string[] formats = mode == UIColorMode.Oklch ? OklchFormats : StandardFormats;
        FillChannelsOf(DefaultValue, channelScratch);
        FillModeColors(colorScratch);
        for(int i = 0; i < sliders.Length; i++) {
            sliders[i].Label.text = labels[i];
            sliders[i].Max = maxs[i];
            sliders[i].Format = formats[i];
            sliders[i].SetAccent(colorScratch[i]);
            sliders[i].SetDefaultValue(channelScratch[i], true);
        }
        UpdateSliderValues();
        UpdateTexture();
        UpdateHandles();
    }
    private void TintTab(Image background, TextMeshProUGUI label, UIColorMode tab) {
        background.color = mode == tab ? UIColors.ObjectActive : Color.clear;
        label.color = mode == tab ? Color.white : new Color(1f, 1f, 1f, 0.6f);
    }
    private void FillChannelsOf(Color color, float[] dst) {
        switch(mode) {
            case UIColorMode.Hsv:
                Color.RGBToHSV(color, out float h, out float s, out float v);
                dst[0] = h;
                dst[1] = s;
                dst[2] = v;
                dst[3] = color.a;
                break;
            case UIColorMode.Oklch:
                Oklch.FromRgb(color, out float ol, out float oc, out float oh);
                dst[0] = ol;
                dst[1] = Mathf.Min(oc, OklchMaxChroma);
                dst[2] = oh * 360f;
                dst[3] = color.a;
                break;
            default:
                dst[0] = color.r;
                dst[1] = color.g;
                dst[2] = color.b;
                dst[3] = color.a;
                break;
        }
    }
    private void FillModeColors(Color[] dst) {
        switch(mode) {
            case UIColorMode.Hsv:
                dst[0] = Color.HSVToRGB(hue, 1f, 1f);
                dst[1] = new Color(0.38f, 0.78f, 1f, 1f);
                dst[2] = new Color(1f, 0.82f, 0.35f, 1f);
                dst[3] = AlphaChannelColor;
                break;
            case UIColorMode.Oklch:
                Color previewColor = Oklch.ToRgb(0.7f, 0.18f, oklchH);
                dst[0] = new Color(0.85f, 0.85f, 0.85f, 1f);
                dst[1] = previewColor;
                dst[2] = previewColor;
                dst[3] = AlphaChannelColor;
                break;
            default:
                dst[0] = RgbChannelColors[0];
                dst[1] = RgbChannelColors[1];
                dst[2] = RgbChannelColors[2];
                dst[3] = RgbChannelColors[3];
                break;
        }
    }
    public void SetChannel(int channel, float value) {
        if(IsDisposed) return;
        if(mode == UIColorMode.Oklch && channel < 3) {
            SetOklchChannel(channel, value);
            return;
        }
        value = Mathf.Clamp01(value);
        if(mode == UIColorMode.Rgb) {
            Color color = Value;
            color[channel] = value;
            Set(color);
            return;
        }
        switch(channel) {
            case 0: hue = value; break;
            case 1: saturation = value; break;
            case 2: brightness = value; break;
            case 3:
                Value = new Color(Value.r, Value.g, Value.b, value);
                UpdateVisuals();
                onChanged?.Invoke(Value);
                return;
        }
        Color rgb = Color.HSVToRGB(hue, saturation, brightness);
        rgb.a = Value.a;
        Value = rgb;
        SyncOklch();
        UpdateVisuals();
        onChanged?.Invoke(Value);
    }
    public void BeginPointer(PointerEventData data) {
        if(IsDisposed || !TryGetPointerPosition(data, out Vector2 normalized)) return;
        if(mode == UIColorMode.Oklch) {
            if(BeginOklch(normalized)) ApplyPointer(normalized);
            return;
        }
        float distance = normalized.magnitude;
        if(distance > 0.56f) return;
        dragTarget = distance >= RingInner - 0.03f ? DragTarget.Hue : DragTarget.Triangle;
        ApplyPointer(normalized);
    }
    public void DragPointer(PointerEventData data) {
        if(IsDisposed || dragTarget == DragTarget.None || !TryGetPointerPosition(data, out Vector2 normalized)) return;
        ApplyPointer(normalized);
    }
    public void EndPointer(PointerEventData data) {
        if(dragTarget == DragTarget.None) return;
        dragTarget = DragTarget.None;
        onComplete?.Invoke(Value);
    }
    private bool TryGetPointerPosition(PointerEventData pointer, out Vector2 normalized) {
        normalized = default;
        if(pointer == null || pointer.button != PointerEventData.InputButton.Left) return false;
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            wheelRect, pointer.position, pointer.pressEventCamera, out Vector2 local
        )) return false;
        float radius = Mathf.Min(wheelRect.rect.width, wheelRect.rect.height);
        if(radius <= 0f) return false;
        normalized = local / radius;
        return true;
    }
    private void ApplyPointer(Vector2 normalized) {
        if(mode == UIColorMode.Oklch) {
            ApplyOklchPointer(normalized);
            return;
        }
        if(dragTarget == DragTarget.Hue) {
            hue = Mathf.Repeat(Mathf.Atan2(normalized.y, normalized.x) / (Mathf.PI * 2f), 1f);
            Color rgb = Color.HSVToRGB(hue, saturation, brightness);
            rgb.a = Value.a;
            Value = rgb;
            SyncOklch();
            UpdateVisuals();
            onChanged?.Invoke(Value);
            return;
        }
        Vector2 huePoint = Direction(hue) * TriangleRadius;
        Vector2 whitePoint = Direction(hue + (1f / 3f)) * TriangleRadius;
        Vector2 blackPoint = Direction(hue - (1f / 3f)) * TriangleRadius;
        Vector2 point = ClosestPointOnTriangle(normalized, huePoint, whitePoint, blackPoint);
        if(!Barycentric(point, huePoint, whitePoint, blackPoint, out Vector3 weights)) return;
        saturation = weights.x / Mathf.Max(weights.x + weights.y, 0.0001f);
        brightness = Mathf.Clamp01(weights.x + weights.y);
        Color picked = Color.HSVToRGB(hue, saturation, brightness);
        picked.a = Value.a;
        Value = picked;
        SyncOklch();
        UpdateVisuals();
        onChanged?.Invoke(Value);
    }
    private void UpdateVisuals() {
        preview.color = Value;
        UpdateLabelColor(Value);
        SetHexText();
        if(!popupBuilt) return;
        UpdateSliderValues();
        UpdateTexture();
        UpdateHandles();
    }
    private void UpdateSliderValues() {
        if(sliders == null) return;
        switch(mode) {
            case UIColorMode.Hsv:
                channelScratch[0] = hue;
                channelScratch[1] = saturation;
                channelScratch[2] = brightness;
                channelScratch[3] = Value.a;
                break;
            case UIColorMode.Oklch:
                channelScratch[0] = oklchL;
                channelScratch[1] = oklchC;
                channelScratch[2] = oklchH * 360f;
                channelScratch[3] = Value.a;
                break;
            default:
                channelScratch[0] = Value.r;
                channelScratch[1] = Value.g;
                channelScratch[2] = Value.b;
                channelScratch[3] = Value.a;
                break;
        }
        for(int i = 0; i < sliders.Length; i++) sliders[i].Set(channelScratch[i], false);
        if(mode == UIColorMode.Rgb) return;
        FillModeColors(colorScratch);
        for(int i = 0; i < 3; i++) sliders[i].SetAccent(colorScratch[i]);
    }
    private void UpdateHandles() {
        if(!popupBuilt) return;
        float size = Mathf.Min(wheelRect.rect.width, wheelRect.rect.height);
        if(mode == UIColorMode.Oklch) {
            PlaceOklchHandles(size);
            return;
        }
        hueHandle.anchoredPosition = Direction(hue) * (size * 0.43f);
        float hueWeight = saturation * brightness;
        float whiteWeight = (1f - saturation) * brightness;
        float blackWeight = 1f - brightness;
        Vector2 position = Direction(hue) * hueWeight;
        position += Direction(hue + (1f / 3f)) * whiteWeight;
        position += Direction(hue - (1f / 3f)) * blackWeight;
        colorHandle.anchoredPosition = position * (size * TriangleRadius);
    }
    public override void Dispose() {
        if(IsDisposed) return;
        SetTickActive(false);
        validationTween?.Kill();
        popupTween?.Kill();
        validationTween = null;
        popupTween = null;
        if(sliders != null)
            for(int i = 0; i < sliders.Length; i++) sliders[i]?.Dispose();
        hexInput?.Dispose();
        if(textureSprite != null) {
            UnityEngine.Object.Destroy(textureSprite);
            textureSprite = null;
        }
        if(texture != null) {
            UnityEngine.Object.Destroy(texture);
            texture = null;
        }
        base.Dispose();
    }
}
