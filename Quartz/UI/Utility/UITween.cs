using GTweens.Easings;
using GTweens.Extensions;
using GTweens.Tweeners;
using GTweens.Tweens;
using Quartz.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Utility;
// O5Kit's tween surface on GTweens: starts at once, OutSine unless told otherwise.
internal static class UITween {
    internal static GTween Float(
        Tweener<float>.Getter getter, Tweener<float>.Setter setter, float to, float duration,
        Easing ease = Easing.OutSine, Action onComplete = null
    ) {
        GTween tween = GTweenExtensions.Tween(getter, setter, to, duration).SetEasing(ease);
        if(onComplete != null) tween.OnComplete(onComplete);
        MainCore.TC.Play(tween);
        return tween;
    }
    // 0..1 progress; the caller interpolates.
    internal static GTween Progress(Action<float> apply, float duration, Easing ease = Easing.OutSine, Action onComplete = null) {
        float progress = 0f;
        return Float(() => progress, t => {
            progress = t;
            apply(t);
        }, 1f, duration, ease, onComplete);
    }
    internal static GTween Color(Graphic graphic, Color to, float duration, Easing ease = Easing.OutSine, Action onComplete = null) {
        Color from = graphic.color;
        return Progress(t => {
            if(graphic != null) graphic.color = UnityEngine.Color.LerpUnclamped(from, to, t);
        }, duration, ease, onComplete);
    }
    internal static GTween Alpha(Graphic graphic, float to, float duration, Easing ease = Easing.OutSine) =>
        Float(() => graphic == null ? to : graphic.color.a, v => {
            if(graphic == null) return;
            Color c = graphic.color;
            c.a = v;
            graphic.color = c;
        }, to, duration, ease);
}
