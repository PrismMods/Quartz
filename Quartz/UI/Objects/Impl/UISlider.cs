using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using GTweens.Tweens;
using Quartz.Core;
using Quartz.UI.Utility;
using Quartz.Utility.Math;
using GTweens.Easings;
using TMPro;
namespace Quartz.UI.Objects.Impl;
// Interaction and visuals ported from O5Kit's O5Slider (LGPLv3, see THIRD-PARTY-NOTICES.md).
public partial class UISlider : UIObject, IValueControl {
    public float DefaultValue { get; private set; }
    public float Min;
    public float Max;
    public float Value { get; private set; }
    public string Format {
        get;
        set {
            field = value;
            UpdateValueText();
        }
    }
    public Action<float> OnChanged;
    public Action<float> OnComplete;
    public Func<float, float> Filter;
    private Color? accentOverride;
    public Color AccentColor => accentOverride ?? UIColors.ObjectButton;
    internal Color HoverOutline => accentOverride ?? UIColors.ObjectActive;
    public RectTransform FillRect { get; }
    public Image FillImage { get; }
    public TextMeshProUGUI Label { get; }
    public Image ChangedImage { get; }
    public Image ChangedUpImage { get; }
    public Image OutlineImage { get; }
    public TextMeshProUGUI PreviewLabel { get; }
    public TMP_InputField EditField => input.Field;
    private readonly UIInputCore input;
    private float? lastValid;
    private float lastRaw = float.NaN;
    private GTween fillTween, changeTween, stateTween;
    internal UISlider(
        string id,
        RectTransform rect,
        RectTransform fillRect,
        Image fillImage,
        TextMeshProUGUI label,
        TMP_InputField valueField,
        Image changedImage,
        Image changedUpImage,
        Image outlineImage,
        TextMeshProUGUI previewLabel,
        float defaultValue,
        float min,
        float max,
        float value,
        Func<float, float> filter,
        Action<float> onChanged,
        Action<float> onComplete,
        string format = "0.##"
    ) : base(id, rect) {
        FillRect = fillRect;
        FillImage = fillImage;
        FillImage.color = AccentColor;
        Label = label;
        ChangedImage = changedImage;
        ChangedUpImage = changedUpImage;
        ChangedUpImage.color = UIColors.ObjectBG;
        OutlineImage = outlineImage;
        PreviewLabel = previewLabel;
        DefaultValue = defaultValue;
        Min = min;
        Max = max;
        OnChanged = onChanged;
        OnComplete = onComplete;
        Filter = filter;
        Value = Mathf.Clamp(ApplyFilter(value), Min, Max);
        lastValid = Value;
        input = new UIInputCore(valueField, null, string.Empty, PreviewExpression, CommitExpression);
        valueField.onSelect.AddListener(_ => {
            lastValid = Value;
            input.SetValue(Value.ToString("R", CultureInfo.InvariantCulture));
        });
        Format = format;
        RegisterTick();
        UpdateVisual(true);
    }
    public override void Tick() {
        if(!IsDisposed) input.Tick();
    }
    public override void OnHidden() => input.Hidden();
    public void Set(float value, bool invoke = true) {
        if(IsDisposed || float.IsNaN(value)) return;
        bool changed = value != lastRaw && value != Value;
        lastRaw = value;
        Value = Mathf.Clamp(ApplyFilter(value), Min, Max);
        if(invoke) OnChanged?.Invoke(Value);
        UpdateValueText();
        UpdateVisual();
        FlashIfExternal(changed, invoke);
    }
    public void Reset() {
        Set(DefaultValue);
        OnComplete?.Invoke(Value);
    }
    public void SetAccent(Color color) {
        accentOverride = color;
        FillImage.color = WithAlpha(color, FillImage.color.a);
        ChangedImage.color = WithAlpha(color, ChangedImage.color.a);
        if(OutlineImage.color.a > 0.001f) OutlineImage.color = WithAlpha(color, OutlineImage.color.a);
        EditField.caretColor = WithAlpha(color, EditField.caretColor.a);
        EditField.selectionColor = WithAlpha(color, 0.25f);
    }
    public void SetDefaultValue(float value, bool noAnimate = false) {
        if(IsDisposed || float.IsNaN(value)) return;
        DefaultValue = Mathf.Clamp(ApplyFilter(value), Min, Max);
        UpdateVisual(noAnimate);
    }
    public void SetOnlyValue(float value, bool noAnimate = false) {
        if(IsDisposed || float.IsNaN(value)) return;
        Value = Mathf.Clamp(ApplyFilter(value), Min, Max);
        UpdateValueText();
        UpdateVisual(noAnimate);
    }
    // For a value that is not a number, e.g. several selected elements that differ.
    internal void ShowText(string text) => input.SetValue(text);
    public float Normalize() => Mathf.InverseLerp(Min, Max, Value);
    public float Normalize(float value) => Mathf.InverseLerp(Min, Max, value);
    private float ApplyFilter(float v) => Filter?.Invoke(v) ?? v;
    private static Color WithAlpha(Color c, float a) => new(c.r, c.g, c.b, a);
    private void UpdateValueText() {
        // Someone typing keeps what they typed until they commit it.
        if(input != null && !EditField.isFocused) input.SetValue(Value.ToString(Format));
    }
    public void UpdateVisual(bool noAnimate = false) {
        if(IsDisposed) return;
        fillTween?.Kill();
        changeTween?.Kill();
        float changeAlpha = Mathf.Abs(DefaultValue - Value) > 0.0001f ? 1f : 0f;
        if(noAnimate) {
            SetFill(Normalize());
            ChangedImage.color = WithAlpha(ChangedImage.color, changeAlpha);
            ChangedUpImage.color = WithAlpha(ChangedUpImage.color, changeAlpha);
            return;
        }
        fillTween = TweenFill(Normalize(), 0.6f);
        float from = ChangedImage.color.a;
        float fromUp = ChangedUpImage.color.a;
        changeTween = UITween.Progress(t => {
            if(ChangedImage != null) ChangedImage.color = WithAlpha(ChangedImage.color, Mathf.LerpUnclamped(from, changeAlpha, t));
            if(ChangedUpImage != null) ChangedUpImage.color = WithAlpha(ChangedUpImage.color, Mathf.LerpUnclamped(fromUp, changeAlpha, t));
        }, 0.2f);
    }
    // The fill keeps its full width and slides under a background-shaped clip, so small values never squash
    // the rounded corners; the changed dot counter-slides to stay put.
    private void SetFill(float t) {
        FillRect.anchorMin = new Vector2(t - 1f, FillRect.anchorMin.y);
        FillRect.anchorMax = new Vector2(t, FillRect.anchorMax.y);
        RectTransform dot = ChangedUpImage.rectTransform;
        dot.anchorMin = new Vector2(1f - t, dot.anchorMin.y);
        dot.anchorMax = new Vector2(1f - t, dot.anchorMax.y);
    }
    private GTween TweenFill(float target, float duration) {
        float from = FillRect.anchorMax.x;
        return UITween.Progress(t => {
            if(FillRect != null && ChangedUpImage != null) SetFill(Mathf.LerpUnclamped(from, target, t));
        }, duration, Easing.OutExpo);
    }
    private static bool TryParseLiteral(string raw, out float value) =>
        float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
        || float.TryParse(raw, out value);
    public void PreviewExpression(string raw) {
        var (result, state) = Evaluator.Evaluate(raw, Value, Min, Max);
        if(state == EvalState.Error) {
            lastValid = null;
            PreviewLabel.text = "";
            SetStateVisuals(MathVisuals.GetStateColor(state), true);
            return;
        }
        lastValid = ApplyFilter(result);
        bool literal = state is not (EvalState.OverRange or EvalState.UnderRange)
            && TryParseLiteral(raw, out float typed) && Mathf.Abs(typed - result) < 0.0000001f;
        if(literal) {
            PreviewLabel.text = "";
        } else {
            string symbol = state switch {
                EvalState.OverRange => "<",
                EvalState.UnderRange => ">",
                _ => "="
            };
            // The typed text again, invisible, so the result sits right before it.
            PreviewLabel.text = $"{lastValid.Value.ToString(CultureInfo.InvariantCulture)} {symbol} <color=#00000000>{raw}</color>";
        }
        SetStateVisuals(MathVisuals.GetStateColor(state), true, result);
    }
    public void CommitExpression(string raw) {
        if(IsDisposed) return;
        if(lastValid.HasValue) {
            lastRaw = lastValid.Value;
            Value = Mathf.Clamp(lastValid.Value, Min, Max);
            OnChanged?.Invoke(Value);
            input.SetValue(Value.ToString(Format));
            UpdateVisual();
            OnComplete?.Invoke(Value);
        } else {
            input.SetValue(Value.ToString(Format));
            UpdateVisual();
            PlayErrorShake();
        }
        PreviewLabel.text = "";
        SetStateVisuals(HoverOutline, false);
    }
    private void SetStateVisuals(Color target, bool calculating, float? value = null) {
        if(IsDisposed) return;
        stateTween?.Kill();
        float fillAlpha = calculating ? (value.HasValue ? 0.3f : 0f) : 1f;
        Color outlineTo = WithAlpha(target, calculating ? target.a : 0f);
        Color fillTo = WithAlpha(calculating ? target : AccentColor, fillAlpha);
        Color outlineFrom = OutlineImage.color;
        Color fillFrom = FillImage.color;
        Color changedFrom = ChangedImage.color;
        Color caretFrom = EditField.caretColor;
        stateTween = UITween.Progress(t => {
            if(OutlineImage != null) OutlineImage.color = Color.Lerp(outlineFrom, outlineTo, t);
            if(FillImage != null) FillImage.color = Color.Lerp(fillFrom, fillTo, t);
            if(ChangedImage != null) ChangedImage.color = Color.Lerp(changedFrom, WithAlpha(target, ChangedImage.color.a), t);
            if(EditField != null) EditField.caretColor = Color.Lerp(caretFrom, WithAlpha(target, EditField.caretColor.a), t);
        }, 0.2f);
        if(!value.HasValue || !calculating) return;
        fillTween?.Kill();
        fillTween = TweenFill(Normalize(value.Value), 0.4f);
    }
    public override void Dispose() {
        if(IsDisposed) return;
        fillTween?.Kill();
        changeTween?.Kill();
        stateTween?.Kill();
        ResetShake();
        input.Dispose();
        base.Dispose();
    }
}
