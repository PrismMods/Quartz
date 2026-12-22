using GTweens.Delegates;
using GTweens.Interpolators;
namespace GTweens.Tweeners;
public sealed class IntTweener : Tweener<int> {
    internal IntTweener(
        Getter currValueGetter,
        Setter setter,
        Getter to,
        float duration,
        ValidationDelegates.Validation validation
    ) : base(currValueGetter, setter, to, duration, IntInterpolator.Instance, validation) { }
    internal IntTweener(
        Getter currValueGetter,
        Setter setter,
        int to,
        float duration,
        ValidationDelegates.Validation validation
    ) : base(currValueGetter, setter, to, duration, IntInterpolator.Instance, validation) { }
    internal IntTweener(
        int from,
        int to,
        Setter setter,
        float duration,
        ValidationDelegates.Validation validation
    ) : base(from, to, setter, duration, IntInterpolator.Instance, validation) { }
}
