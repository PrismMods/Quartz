using UnityEngine;
using UnityEngine.UI;
using GTweens.Tweens;
using GTweens.Easings;
using TMPro;
using Quartz.UI.Utility;
namespace Quartz.UI.Objects.Impl;
// Hover, press and scale behaviour ported from O5Kit's O5Button (LGPLv3, see THIRD-PARTY-NOTICES.md).
public class UIButton : UIObject {
    private const float PressedScale = 0.968f;
    private const float ScaleDuration = 0.3f;
    public Action OnClick { get; set; }
    public TextMeshProUGUI Label { get; }
    public Image Background { get; }
    public Func<Color> RestColor { get; set; } = static () => UIColors.ObjectButton;
    public Func<Color> HoverColor { get; set; }
    private Color PressedColor => Oklch.Pressed(RestColor());
    private GTween hoverTween, scaleTween;
    private float scale = 1f;
    private Vector2 scaleOffset;
    private bool hovered, holding;
    public UIButton(
        string id,
        RectTransform rect,
        TextMeshProUGUI label,
        Image background,
        Action onClick
    ) : base(id, rect) {
        Label = label;
        Background = background;
        OnClick = onClick;
        HoverColor = () => Oklch.Hover(RestColor());
        UpdateVisual(true);
    }
    public UIButton SetSecondary() => SetRest(static () => UIColors.ObjectBG);
    public UIButton SetNeutral() => SetRest(static () => Color.Lerp(UIColors.ObjectBG, UIColors.ObjectButton, 0.55f));
    public UIButton SetDanger() => SetRest(static () => Color.Lerp(UIColors.SoftRed, UIColors.PanelBG, 0.12f));
    private UIButton SetRest(Func<Color> rest) {
        RestColor = rest;
        UpdateVisual(true);
        return this;
    }
    public void OnHoverEnter() {
        if(IsDisposed) return;
        hovered = true;
        Tint(holding ? PressedColor : HoverColor(), holding ? 0.08f : 0.12f);
    }
    public void OnHoverExit() {
        if(IsDisposed) return;
        hovered = false;
        Tint(RestColor(), 0.12f);
    }
    internal void OnPressEnter() {
        if(IsDisposed) return;
        hovered = true;
        holding = true;
        Tint(PressedColor, 0.08f);
        TweenScale(PressedScale, Easing.OutQuad);
    }
    internal void OnPressExit(bool click) {
        if(IsDisposed || !holding) return;
        holding = false;
        // The click may repaint or rebuild the button, so the settling tint reads its colours afterwards.
        if(click && hovered) OnClick?.Invoke();
        if(IsDisposed || Rect == null) return;
        Tint(hovered ? HoverColor() : RestColor(), 0.12f);
        TweenScale(1f, Easing.OutBack);
    }
    // Hidden or disabled mid-press.
    internal void ResetScale() {
        holding = false;
        hovered = false;
        scaleTween?.Kill();
        ApplyScale(1f);
        UpdateVisual(true);
    }
    private void TweenScale(float to, Easing ease) {
        scaleTween?.Kill();
        scaleTween = UITween.Float(() => scale, ApplyScale, to, ScaleDuration, ease);
    }
    // Scales around the centre whatever the pivot.
    private void ApplyScale(float value) {
        scale = value;
        if(Rect == null) return;
        Vector2 center = Rect.rect.center;
        Rect.localScale = new Vector3(value, value, 1f);
        if(scaleOffset.sqrMagnitude <= 1e-8f && center.sqrMagnitude <= 1e-6f) return;
        Vector2 rest = Rect.anchoredPosition - scaleOffset;
        scaleOffset = Rect.localRotation * new Vector3((1f - value) * center.x, (1f - value) * center.y, 0f);
        Rect.anchoredPosition = rest + scaleOffset;
    }
    public override void SetBlocked(bool blocked, bool noAnimate = false) {
        base.SetBlocked(blocked, noAnimate);
        if(!blocked || IsDisposed || Rect == null) return;
        OnPressExit(false);
        hovered = false;
        UpdateVisual(noAnimate);
    }
    // For callers without the press wiring: invokes and flashes the pressed tint.
    public void Click(bool invoke = true) {
        if(IsDisposed) return;
        if(invoke) OnClick?.Invoke();
        if(IsDisposed || Background == null) return;
        hoverTween?.Kill();
        hoverTween = UITween.Color(Background, PressedColor, 0.06f, onComplete: () => {
            if(!IsDisposed && Background != null) Tint(hovered ? HoverColor() : RestColor(), 0.12f);
        });
    }
    public void UpdateVisual(bool noAnimate = false) {
        if(IsDisposed || Background == null) return;
        if(noAnimate) {
            hoverTween?.Kill();
            Background.color = RestColor();
            return;
        }
        Tint(RestColor(), 0.2f);
    }
    private void Tint(Color target, float duration) {
        hoverTween?.Kill();
        hoverTween = UITween.Color(Background, target, duration);
    }
    public override void Dispose() {
        if(IsDisposed) return;
        hoverTween?.Kill();
        scaleTween?.Kill();
        ApplyScale(1f);
        OnClick = null;
        base.Dispose();
    }
}
