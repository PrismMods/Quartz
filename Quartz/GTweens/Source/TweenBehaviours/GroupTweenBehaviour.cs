using GTweens.Easings;
using GTweens.Enums;
using GTweens.Extensions;
using GTweens.Tweens;
namespace GTweens.TweenBehaviours;
public sealed class GroupTweenBehaviour : TweenBehaviour {
    public IReadOnlyList<GTween> Tweens => _tweens;
    readonly List<GTween> _tweens = [];
    bool _durationCalculated;
    float _cachedCalculatedDuration;
    public override void Start(bool isCompletingInstantly) => StartTweens(isCompletingInstantly);
    public override void Tick(float deltaTime) {
        int playing = 0;
        for(int i = _tweens.Count - 1; i >= 0; --i) {
            GTween gTween = _tweens[i];
            if(!gTween.IsPlaying) continue;
            gTween.Tick(deltaTime);
            if(gTween.IsPlaying) playing++;
        }
        if(playing == 0) MarkFinished();
    }
    public override void Kill() {
        for(int i = 0; i < _tweens.Count; i++) {
            GTween tween = _tweens[i];
            if(tween.IsPlaying) tween.Kill();
        }
        MarkFinished();
    }
    public override void Complete() {
        for(int i = 0; i < _tweens.Count; i++) {
            GTween tween = _tweens[i];
            if(tween.IsCompleted) continue;
            if(!tween.IsPlaying) tween.Start(isCompletingInstantly: true);
            tween.Complete();
        }
        MarkFinished();
    }
    public override void Reset(bool kill, ResetMode resetMode) {
        for(int i = _tweens.Count - 1; i >= 0; --i) {
            GTween gTween = _tweens[i];
            gTween.Reset(kill, resetMode);
        }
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
    void StartTweens(bool isCompletingInstantly) {
        int playing = 0;
        for(int i = _tweens.Count - 1; i >= 0; --i) {
            GTween gTween = _tweens[i];
            gTween.Start(isCompletingInstantly);
            if(gTween.IsPlaying) playing++;
        }
        if(playing == 0) MarkFinished();
    }
}
