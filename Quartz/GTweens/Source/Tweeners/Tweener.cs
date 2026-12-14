using GTweens.Delegates;
using GTweens.Easings;
using GTweens.Enums;
using GTweens.Extensions;
using GTweens.Interpolators;
using GTweens.TweenBehaviours;
namespace GTweens.Tweeners;
public abstract class Tweener<T> : ITweener, ITweenBehaviour {
    public delegate void Setter(T currentValue);
    public delegate T Getter();
    public bool IsPlaying { get; private set; }
    public bool IsCompleted { get; private set; }
    public bool IsKilled { get; private set; }
    public bool IsCompletedOrKilled => IsCompleted || IsKilled;
    public float Duration { get; }
    public float Elapsed { get; private set; }
    public float Remaining => Math.Max(Duration - Elapsed, 0f);
    readonly Getter _getter;
    readonly Setter _setter;
    readonly Getter _to;
    readonly ValidationDelegates.Validation _validation;
    readonly IInterpolator<T> _interpolator;
    readonly T _constFrom = default!;
    readonly T _constTo = default!;
    bool _finished;
    bool _hasFirstTimeValues;
    T _firstTimeInitialValue = default!;
    T _firstTimeFinalValue = default!;
    T _initialValue = default!;
    T _finalValue = default!;
    T _currentValue = default!;
    EasingDelegate _easingFunction = PresetEasingDelegateFactory.GetEaseDelegate(Easing.Linear);
    public Tweener(
        Getter getter,
        Setter setter,
        Getter to,
        float duration,
        IInterpolator<T> interpolator,
        ValidationDelegates.Validation validation
    ) {
        _getter = getter;
        _setter = setter;
        _to = to;
        _interpolator = interpolator;
        _validation = ReferenceEquals(validation, ValidationExtensions.AlwaysValid) ? null : validation;
        Duration = Math.Max(duration, 0.0f);
    }
    public Tweener(
        Getter getter,
        Setter setter,
        T to,
        float duration,
        IInterpolator<T> interpolator,
        ValidationDelegates.Validation validation
    ) {
        _getter = getter;
        _setter = setter;
        _constTo = to;
        _interpolator = interpolator;
        _validation = ReferenceEquals(validation, ValidationExtensions.AlwaysValid) ? null : validation;
        Duration = Math.Max(duration, 0.0f);
    }
    public Tweener(
        T from,
        T to,
        Setter setter,
        float duration,
        IInterpolator<T> interpolator,
        ValidationDelegates.Validation validation
    ) {
        _constFrom = from;
        _constTo = to;
        _setter = setter;
        _interpolator = interpolator;
        _validation = ReferenceEquals(validation, ValidationExtensions.AlwaysValid) ? null : validation;
        Duration = Math.Max(duration, 0.0f);
    }
    public void Start() {
        if(IsPlaying) return;
        IsPlaying = true;
        IsCompleted = false;
        IsKilled = false;
        _finished = false;
        Elapsed = 0.0f;
        if(!Validate()) { Kill(); return; }
        _initialValue = _getter != null ? _getter.Invoke() : _constFrom;
        GetFirstTimeValues();
        CompleteIfInstant();
    }
    public void Reset(ResetMode mode) {
        if(!Validate()) { Kill(); return; }
        GetFirstTimeValues();
        IsCompleted = false;
        IsKilled = false;
        _finished = false;
        Elapsed = 0.0f;
        switch(mode) {
            default:
            case ResetMode.InitialValues: {
                _setter(_firstTimeInitialValue);
                _finalValue = _firstTimeFinalValue;
            }
            break;
            case ResetMode.IncrementalValues: {
                T difference = _interpolator.Subtract(_firstTimeInitialValue, _firstTimeFinalValue);
                _finalValue = _interpolator.Add(_currentValue, difference);
            }
            break;
            case ResetMode.PingPong: {
                _finalValue = _initialValue;
            }
            break;
        }
    }
    public void Tick(float deltaTime) {
        if(!IsPlaying) return;
        if(!Validate()) { Kill(); return; }
        Elapsed = Math.Min(Duration, Elapsed + deltaTime);
        if(Elapsed < Duration) {
            float timeNormalized = MathExtensions.SafeDivide(Elapsed, Duration);
            _currentValue = _interpolator.Evaluate(_initialValue, _finalValue, timeNormalized, _easingFunction);
            _setter(_currentValue);
        } else {
            Complete();
        }
    }
    public void Complete() {
        if(!Validate()) return;
        GetFirstTimeValues();
        _setter(_interpolator.Evaluate(_initialValue, _finalValue, 1.0f, _easingFunction));
        IsPlaying = false;
        IsCompleted = true;
        _finished = true;
    }
    public void Kill() {
        IsKilled = true;
        IsPlaying = false;
        _finished = true;
    }
    public void SetEasing(EasingDelegate easingFunction) => _easingFunction = easingFunction;
    float ITweenBehaviour.GetDuration() => Duration;
    float ITweenBehaviour.GetElapsed() => Elapsed;
    float ITweenBehaviour.GetRemaining() => Remaining;
    bool ITweenBehaviour.GetLoopable() => true;
    void ITweenBehaviour.Start(bool isCompletingInstantly) => Start();
    void ITweenBehaviour.Reset(bool kill, ResetMode loopResetMode) => Reset(loopResetMode);
    void ITweenBehaviour.Complete() {
        if(IsPlaying) Complete();
    }
    bool ITweenBehaviour.GetFinished() => _finished;
    void CompleteIfInstant() {
        if(!IsPlaying) return;
        if(Duration == 0.0f) Complete();
    }
    bool Validate() => _validation == null || _validation.Invoke();
    void GetFirstTimeValues() {
        if(_hasFirstTimeValues) return;
        _hasFirstTimeValues = true;
        _finalValue = _to != null ? _to.Invoke() : _constTo;
        _firstTimeInitialValue = _initialValue;
        _firstTimeFinalValue = _finalValue;
    }
}
