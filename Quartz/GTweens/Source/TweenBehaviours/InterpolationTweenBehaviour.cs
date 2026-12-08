#nullable enable
﻿using GTweens.Easings;
using GTweens.Enums;
using GTweens.Tweeners;
namespace GTweens.TweenBehaviours;
public sealed class InterpolationTweenBehaviour : TweenBehaviour {
    ITweener? _single;
    bool _singlePlaying;
    List<ITweener>? _tweeners;
    List<ITweener>? _playingTweeners;
    bool _durationCalculated;
    float _cachedCalculatedDuration;
    public override void Start(bool isCompletingInstantly) => StartTweeners();
    public override void Tick(float deltaTime) {
        if(_tweeners == null) {
            if(_singlePlaying && _single != null) {
                _single.Tick(deltaTime);
                if(!_single.IsPlaying) _singlePlaying = false;
            }
            if(!_singlePlaying) MarkFinished();
            return;
        }
        List<ITweener> playing = _playingTweeners!;
        for(int i = playing.Count - 1; i >= 0; --i) {
            ITweener tweener = playing[i];
            tweener.Tick(deltaTime);
            if(!tweener.IsPlaying) playing.RemoveAt(i);
        }
        if(playing.Count == 0) MarkFinished();
    }
    public override void Kill() {
        if(_tweeners == null) {
            if(_singlePlaying && _single != null) _single.Kill();
            _singlePlaying = false;
            MarkFinished();
            return;
        }
        List<ITweener> playing = _playingTweeners!;
        foreach(ITweener tweener in playing) tweener.Kill();
        playing.Clear();
        MarkFinished();
    }
    public override void Complete() {
        if(_tweeners == null) {
            if(_singlePlaying && _single != null && _single.IsPlaying) _single.Complete();
            _singlePlaying = false;
            MarkFinished();
            return;
        }
        List<ITweener> playing = _playingTweeners!;
        foreach(ITweener tweener in playing) {
            if(!tweener.IsPlaying) continue;
            tweener.Complete();
        }
        playing.Clear();
        MarkFinished();
    }
    public override void Reset(bool kill, ResetMode resetMode) {
        if(_tweeners == null) {
            _single?.Reset(resetMode);
            MarkUnfinished();
            return;
        }
        for(int i = _tweeners.Count - 1; i >= 0; --i) {
            ITweener tweener = _tweeners[i];
            tweener.Reset(resetMode);
        }
        MarkUnfinished();
    }
    public override void SetEasing(EasingDelegate easingFunction) {
        if(_tweeners == null) {
            _single?.SetEasing(easingFunction);
            return;
        }
        foreach(ITweener tweener in _tweeners) tweener.SetEasing(easingFunction);
    }
    public override float GetDuration() {
        if(_durationCalculated) return _cachedCalculatedDuration;
        _durationCalculated = true;
        if(_tweeners == null) {
            _cachedCalculatedDuration = _single != null ? _single.Duration : 0.0f;
            return _cachedCalculatedDuration;
        }
        _cachedCalculatedDuration = 0.0f;
        foreach(ITweener tweener in _tweeners) _cachedCalculatedDuration += tweener.Duration;
        return _cachedCalculatedDuration;
    }
    public override float GetElapsed() {
        if(_tweeners == null) return _single != null ? _single.Elapsed : 0.0f;
        float totalElapsed = 0.0f;
        foreach(ITweener tweener in _tweeners) totalElapsed += tweener.Elapsed;
        return totalElapsed;
    }
    public void Add(ITweener tweener) {
        if(tweener == null) {
            throw new ArgumentNullException(
                $"Tried to {nameof(Add)} a null {nameof(ITweener)} on {nameof(InterpolationTweenBehaviour)}"
            );
        }
        if(tweener.IsPlaying) {
            throw new ArgumentNullException(
                $"Tried to {nameof(Add)} a {nameof(ITweener)} on {nameof(InterpolationTweenBehaviour)} but it was already playing"
            );
        }
        if(_tweeners == null) {
            if(_single == null) {
                _single = tweener;
            } else {
                if(ReferenceEquals(_single, tweener) || _single.Equals(tweener)) {
                    throw new ArgumentNullException(
                        $"Tried to {nameof(Add)} a {nameof(ITweener)} on {nameof(InterpolationTweenBehaviour)} but it was already added"
                    );
                }
                _tweeners = [_single, tweener];
                _playingTweeners = [];
                if(_singlePlaying) _playingTweeners.Add(_single);
                _single = null;
                _singlePlaying = false;
            }
        } else {
            if(_tweeners.Contains(tweener)) {
                throw new ArgumentNullException(
                    $"Tried to {nameof(Add)} a {nameof(ITweener)} on {nameof(InterpolationTweenBehaviour)} but it was already added"
                );
            }
            _tweeners.Add(tweener);
        }
        _durationCalculated = false;
    }
    void StartTweeners() {
        if(_tweeners == null) {
            if(_single == null) {
                MarkFinished();
                return;
            }
            _single.Start();
            _singlePlaying = _single.IsPlaying;
            if(!_singlePlaying) MarkFinished();
            return;
        }
        List<ITweener> playing = _playingTweeners!;
        playing.Clear();
        playing.AddRange(_tweeners);
        for(int i = playing.Count - 1; i >= 0; --i) {
            ITweener tweener = playing[i];
            tweener.Start();
            if(!tweener.IsPlaying) playing.RemoveAt(i);
        }
        if(playing.Count == 0) MarkFinished();
    }
}
