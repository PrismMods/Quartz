using GTweens.Delegates;
using GTweens.Interpolators;
namespace GTweens.Tweeners;
public sealed class FloatTweener : Tweener<float> {
    public FloatTweener(
        Getter currentValueGetter,
        Setter setter,
        Getter to,
        float duration,
        ValidationDelegates.Validation validation
    ) : base(currentValueGetter, setter, to, duration, FloatInterpolator.Instance, validation) { }
    public FloatTweener(
        Getter currentValueGetter,
        Setter setter,
        float to,
        float duration,
        ValidationDelegates.Validation validation
    ) : base(currentValueGetter, setter, to, duration, FloatInterpolator.Instance, validation) { }
    public FloatTweener(
        float from,
        float to,
        Setter setter,
        float duration,
        ValidationDelegates.Validation validation
    ) : base(from, to, setter, duration, FloatInterpolator.Instance, validation) { }
}
