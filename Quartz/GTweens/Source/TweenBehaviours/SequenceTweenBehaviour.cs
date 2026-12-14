using GTweens.Easings;
using GTweens.Enums;
using GTweens.Extensions;
using GTweens.Tweens;
namespace GTweens.TweenBehaviours;
public sealed class SequenceTweenBehaviour : TweenBehaviour {
    public IReadOnlyList<GTween> Tweens => _tweens;
    readonly List<GTween> _tweens = [];
    int _currentIndex;
    bool _durationCalculated;
    float _cachedCalculatedDuration;
    public override void Start(bool isCompletingInstantly) => StartTweens(isCompletingInstantly);
    public override void Tick(float deltaTime) {
        if(_currentIndex >= _tweens.Count) {
            MarkFinished();
            return;
        }
        GTween gTween = _tweens[_currentIndex];
        gTween.Tick(deltaTime);
        if(gTween.IsPlaying) return;
        _currentIndex++;
        if(_currentIndex < _tweens.Count) {
            _tweens[_currentIndex].Start();
        } else {
            MarkFinished();
        }
    }
    public override void Kill() {
        for(int i = _currentIndex; i < _tweens.Count; i++) _tweens[i].Kill();
        _currentIndex = _tweens.Count;
        MarkFinished();
    }
    public override void Complete() {
        for(int i = 0; i < _tweens.Count; i++) {
            GTween tween = _tweens[i];
            if(tween.IsCompleted) continue;
            if(!tween.IsPlaying) tween.Start(isCompletingInstantly: true);
            tween.Complete();
        }
        _currentIndex = _tweens.Count;
        MarkFinished();
    }
    public override void Reset(bool kill, ResetMode resetMode) {
        for(int i = _tweens.Count - 1; i >= 0; --i) _tweens[i].Reset(kill, resetMode);
        _currentIndex = 0;
        MarkUnfinished();
    }
    public override void SetEasing(EasingDelegate easingFunction) {
        for(int i = 0; i < _tweens.Count; i++) _tweens[i].SetEasing(easingFunction);
    }
    public override float GetDuration() {
        if(_durationCalculated) return _cachedCalculatedDuration;
        _durationCalculated = true;
        _cachedCalculatedDuration = 0.0f;
        for(int i = 0; i < _tweens.Count; i++) _cachedCalculatedDuration += _tweens[i].GetDuration();
        return _cachedCalculatedDuration;
    }
    public override float GetElapsed() {
        float totalDuration = 0.0f;
        for(int i = 0; i < _tweens.Count; i++) totalDuration += _tweens[i].GetElapsed();
        return totalDuration;
    }
    public void Add(GTween gTween) {
        if(gTween.IsPlayingOrCompletedOrNested()) return;
        gTween.IsNested = true;
        _tweens.Add(gTween);
        _durationCalculated = false;
    }
    public void Remove(GTween gTween) {
        if(gTween.IsPlayingOrCompleted()) return;
        bool found = _tweens.Remove(gTween);
        if(!found) return;
        gTween.IsNested = false;
        _durationCalculated = false;
    }
    void StartTweens(bool isCompletingInstantly) {
        _currentIndex = 0;
        if(_tweens.Count > 0) {
            _tweens[0].Start(isCompletingInstantly);
        } else {
            MarkFinished();
        }
    }
}
