using GTweens.Easings;
using GTweens.Tweens;
using Quartz.UI.Utility;
using UnityEngine;
namespace Quartz.UI.Objects.Impl;
// Damped horizontal shake for an invalid expression. Ported from O5Kit's O5Slider (LGPLv3).
public partial class UISlider {
    private const float ShakeDuration = 0.55f;
    private const float ShakeAmplitude = 16f;
    private const float ShakeFrequency = 6.5f;
    private const float ShakeDecay = 3f;
    private const float ShakeBlend = 0.06f;
    private GTween shakeTween;
    private float shakeOffset, shakeApplied;
    private float shakeAppliedX = float.NaN;
    private bool shakeHooked;
    private void PlayErrorShake() {
        if(IsDisposed || Rect == null || !Rect.gameObject.activeInHierarchy) return;
        shakeTween?.Kill();
        float start = shakeOffset;
        HookRender(true);
        shakeTween = UITween.Progress(
            p => SetShake(EvaluateShake(start, p * ShakeDuration)), ShakeDuration, Easing.Linear, ResetShake);
    }
    internal void ResetShake() {
        shakeTween?.Kill();
        shakeTween = null;
        SetShake(0f);
        HookRender(false);
    }
    private static float EvaluateShake(float start, float time) {
        if(time <= 0f) return start;
        float u = Mathf.Clamp01(time / ShakeDuration);
        if(u >= 1f) return 0f;
        float envelope = Mathf.Exp(-ShakeDecay * u) * (1f - u);
        float wave = -Mathf.Sin(2f * Mathf.PI * ShakeFrequency * time);
        float blend = 1f - Mathf.Clamp01(time / ShakeBlend);
        return (ShakeAmplitude * envelope * wave) + (start * blend * blend);
    }
    private void SetShake(float offset) {
        shakeOffset = offset;
        ApplyShake();
    }
    // Rebased on the live x whenever a layout rebuild moved the rect, so it always settles where the layout wants it.
    private void ApplyShake() {
        if(Rect == null) {
            shakeAppliedX = float.NaN;
            shakeApplied = 0f;
            return;
        }
        if(shakeOffset == 0f && shakeApplied == 0f) {
            shakeAppliedX = float.NaN;
            return;
        }
        Vector2 pos = Rect.anchoredPosition;
        bool untouched = !float.IsNaN(shakeAppliedX) && Mathf.Abs(pos.x - shakeAppliedX) < 0.001f;
        pos.x = (untouched ? pos.x - shakeApplied : pos.x) + shakeOffset;
        Rect.anchoredPosition = pos;
        shakeApplied = shakeOffset;
        shakeAppliedX = shakeOffset == 0f ? float.NaN : pos.x;
    }
    // Layout groups rebuild inside willRenderCanvases; applying after them keeps the offset visible.
    private void HookRender(bool on) {
        if(on == shakeHooked) return;
        shakeHooked = on;
        if(on) Canvas.willRenderCanvases += ApplyShake;
        else Canvas.willRenderCanvases -= ApplyShake;
    }
}
