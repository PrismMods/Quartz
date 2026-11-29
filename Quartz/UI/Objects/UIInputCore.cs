using GTweens.Easings;
using GTweens.Tweens;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
namespace Quartz.UI.Objects;
// Focus, caret and placeholder behaviour shared by text-based controls. Ported from O5Kit's O5InputCore (LGPLv3).
internal sealed class UIInputCore {
    private const float FaintAlpha = 0.2f;
    internal string Value { get; private set; }
    internal TMP_InputField Field { get; }
    private readonly TextMeshProUGUI placeholder;
    private readonly Action<string> onChanged;
    private GTween caretTween, placeholderTween;
    private bool caretLooping, focused, suppressChanged;
    internal UIInputCore(
        TMP_InputField field, TextMeshProUGUI placeholder, string value, Action<string> onChanged, Action<string> onEndEdit
    ) {
        Field = field;
        this.placeholder = placeholder;
        this.onChanged = onChanged;
        Value = value ?? string.Empty;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.lineLimit = 0;
        field.richText = false;
        field.customCaretColor = true;
        field.caretColor = UIColors.ObjectActive;
        field.caretBlinkRate = 0f;
        field.caretWidth = 2;
        field.selectionColor = UIColors.MenuHover;
        field.SetTextWithoutNotify(Value);
        field.onValueChanged.AddListener(Changed);
        field.onEndEdit.AddListener(v => onEndEdit?.Invoke(v));
    }
    internal void Tick() {
        bool now = Field != null && Field.isFocused;
        if(now == focused) return;
        focused = now;
        Input.imeCompositionMode = now ? IMECompositionMode.On : IMECompositionMode.Auto;
        AnimateCaret(now);
        if(placeholder == null) return;
        placeholderTween?.Kill();
        placeholderTween = UITween.Alpha(placeholder, now ? 0f : FaintAlpha, now ? 0.2f : 0.3f, Easing.OutQuad);
    }
    internal void SetValue(string value) {
        Value = value ?? string.Empty;
        if(Field.text == Value) return;
        suppressChanged = true;
        Field.text = Value;
        suppressChanged = false;
    }
    private void Changed(string value) {
        Value = value;
        AnimateCaret(Field.isFocused);
        if(!suppressChanged) onChanged?.Invoke(value);
    }
    private void AnimateCaret(bool on) {
        if(on && caretLooping) return;
        caretLooping = on;
        caretTween?.Kill();
        Field.caretColor = UIColors.ObjectActive;
        if(on) CaretDown();
    }
    private void CaretDown() => FadeCaret(0.35f, 0.55f, Easing.InOutSine, CaretUp);
    private void CaretUp() => FadeCaret(1f, 0.12f, Easing.OutSine, CaretDown);
    private void FadeCaret(float to, float duration, Easing ease, Action next) {
        if(!caretLooping) return;
        caretTween = UITween.Float(
            () => Field == null ? to : Field.caretColor.a,
            v => {
                if(Field == null) return;
                Color c = Field.caretColor;
                c.a = v;
                Field.caretColor = c;
            },
            to, duration, ease, next);
    }
    // Hidden controls are not ticked, so nothing else would notice the lost focus.
    internal void Hidden() {
        if(!focused && !caretLooping) return;
        focused = false;
        caretLooping = false;
        Input.imeCompositionMode = IMECompositionMode.Auto;
        caretTween?.Kill();
        placeholderTween?.Kill();
        if(Field != null) Field.caretColor = UIColors.ObjectActive;
        if(placeholder == null) return;
        Color c = placeholder.color;
        c.a = FaintAlpha;
        placeholder.color = c;
    }
    internal void Dispose() {
        Hidden();
        caretTween?.Kill();
        placeholderTween?.Kill();
    }
}
