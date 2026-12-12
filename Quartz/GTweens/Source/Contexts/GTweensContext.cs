using GTweens.Tweens;
namespace GTweens.Contexts;
public sealed class GTweensContext {
    public float TimeScale { get; set; } = 1f;
    public float TickDurationMs => 0f;
    readonly List<GTween> _aliveTweens = [];
    readonly List<GTween> _tweensToAdd = [];
    readonly List<GTween> _tweensToRemove = [];
    public void Play(GTween gTween) {
        if(gTween.IsNested) return;
        if(gTween.IsAlive) {
            TryStartTween(gTween);
            return;
        }
        gTween.IsAlive = true;
        _tweensToAdd.Add(gTween);
        TryStartTween(gTween);
    }
    public void Tick(float deltaTime) {
        if(_aliveTweens.Count == 0 && _tweensToAdd.Count == 0) return;
        float scaledDeltaTime = deltaTime * TimeScale;
        foreach(GTween tween in _tweensToAdd) _aliveTweens.Add(tween);
        _tweensToAdd.Clear();
        foreach(GTween tween in _aliveTweens) {
            if(tween.IsPlaying) {
                try {
                    tween.Tick(scaledDeltaTime);
                } catch(System.Exception e) {
                    Quartz.Core.MainCore.Log.Err($"[GTween] tween threw, dropping it: {e}");
                    _tweensToRemove.Add(tween);
                }
            } else {
                _tweensToRemove.Add(tween);
            }
        }
        if(_tweensToRemove.Count > 0) {
            foreach(GTween tween in _tweensToRemove) {
                tween.IsAlive = false;
                _tweensToAdd.Remove(tween);
            }
            _aliveTweens.RemoveAll(static tween => !tween.IsAlive);
            _tweensToRemove.Clear();
        }
    }
    public void Clear() {
        foreach(GTween tween in _aliveTweens) tween.IsAlive = false;
        foreach(GTween tween in _tweensToAdd) tween.IsAlive = false;
        _aliveTweens.Clear();
        _tweensToAdd.Clear();
        _tweensToRemove.Clear();
    }
    void TryStartTween(GTween gTween) {
        if(!gTween.IsPlaying) gTween.Start();
    }
}
