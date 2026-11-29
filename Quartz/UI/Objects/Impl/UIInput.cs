using UnityEngine;
using UnityEngine.UI;
using GTweens.Tweens;
using GTweens.Easings;
using Quartz.UI.Utility;
using TMPro;
namespace Quartz.UI.Objects.Impl;
// Ported from O5Kit's O5InputField (LGPLv3, see THIRD-PARTY-NOTICES.md).
public sealed class UIInput : UIObject {
    private const float FaintAlpha = 0.2f;
    public string DefaultValue { get; }
    public string Value => core.Value;
    public Action<string> OnChanged { get; }
    public Action<string> OnComplete { get; set; }
    public TMP_InputField InputField => core.Field;
    public TextMeshProUGUI Placeholder { get; }
    public Image IconImage { get; }
    public Image ChangedImage { get; }
    private readonly UIInputCore core;
    private GTween changeTween, iconTween;
    private bool iconFocused;
    public UIInput(
        string id,
        RectTransform rect,
        TMP_InputField inputField,
        TextMeshProUGUI placeholder,
        Image iconImage,
        Image changedImage,
        string defaultValue,
        string value,
        Action<string> onChanged
    ) : base(id, rect) {
        Placeholder = placeholder;
        IconImage = iconImage;
        ChangedImage = changedImage;
        DefaultValue = defaultValue;
        OnChanged = onChanged;
        core = new UIInputCore(inputField, placeholder, value, v => {
            if(IsDisposed) return;
            UpdateVisual();
            OnChanged?.Invoke(v);
        }, v => {
            if(!IsDisposed) OnComplete?.Invoke(v);
        });
        RegisterTick();
        UpdateVisual(true);
    }
    public void Set(string value, bool invoke = true) {
        if(IsDisposed) return;
        value ??= string.Empty;
        bool changed = !string.Equals(core.Value, value, StringComparison.Ordinal);
        core.SetValue(value);
        if(invoke) OnChanged?.Invoke(value);
        UpdateVisual();
        FlashIfExternal(changed, invoke);
    }
    public void Reset() {
        if(DefaultValue == null) return;
        Set(DefaultValue);
        OnComplete?.Invoke(Value);
    }
    public void UpdateVisual(bool noAnimate = false) {
        if(IsDisposed) return;
        changeTween?.Kill();
        float target = DefaultValue != null && DefaultValue != Value ? 1f : 0f;
        if(noAnimate) {
            Color c = ChangedImage.color;
            c.a = target;
            ChangedImage.color = c;
            return;
        }
        changeTween = UITween.Alpha(ChangedImage, target, 0.2f);
    }
    public override void Tick() {
        if(IsDisposed) return;
        core.Tick();
        bool focused = InputField.isFocused;
        if(focused == iconFocused) return;
        iconFocused = focused;
        iconTween?.Kill();
        if(IconImage != null)
            iconTween = UITween.Alpha(IconImage, focused ? 0f : FaintAlpha, focused ? 0.2f : 0.3f, Easing.OutQuad);
    }
    public override void OnHidden() {
        if(IsDisposed) return;
        core.Hidden();
        if(!iconFocused) return;
        iconFocused = false;
        iconTween?.Kill();
        if(IconImage == null) return;
        Color icon = IconImage.color;
        icon.a = FaintAlpha;
        IconImage.color = icon;
    }
    public override void Dispose() {
        if(IsDisposed) return;
        core.Dispose();
        changeTween?.Kill();
        iconTween?.Kill();
        base.Dispose();
    }
}
