using GTweens.Tweens;
namespace GTweens.Contexts;
public sealed class GTweensContext {
    public float TimeScale { get; set; } = 1f;
    public float TickDurationMs => 0f;
    readonly List<GTween> _aliveTweens = [];
    readonly List<GTween> _tweensToAdd = [];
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
        int addCount = _tweensToAdd.Count;
        if(_aliveTweens.Count == 0 && addCount == 0) return;
        float scaledDeltaTime = deltaTime * TimeScale;
        if(addCount > 0) {
            for(int i = 0; i < addCount; i++) _aliveTweens.Add(_tweensToAdd[i]);
            _tweensToAdd.Clear();
        }
        bool anyRemoved = false;
        int aliveCount = _aliveTweens.Count;
        for(int i = 0; i < aliveCount; i++) {
            GTween tween = _aliveTweens[i];
            if(tween.IsPlaying) {
                try {
                    tween.Tick(scaledDeltaTime);
                } catch(System.Exception e) {
                    Quartz.Core.MainCore.Log.Err($"[GTween] tween threw, dropping it: {e}");
                    tween.IsAlive = false;
                    anyRemoved = true;
                }
            } else {
                tween.IsAlive = false;
                anyRemoved = true;
            }
        }
        if(anyRemoved) {
            int write = 0;
            for(int i = 0; i < _aliveTweens.Count; i++) {
                GTween tween = _aliveTweens[i];
                if(tween.IsAlive) {
                    _aliveTweens[write++] = tween;
                } else if(_tweensToAdd.Count > 0) {
                    _tweensToAdd.Remove(tween);
                }
            }
            if(write < _aliveTweens.Count) _aliveTweens.RemoveRange(write, _aliveTweens.Count - write);
        }
    }
    public void Clear() {
        for(int i = 0; i < _aliveTweens.Count; i++) _aliveTweens[i].IsAlive = false;
        for(int i = 0; i < _tweensToAdd.Count; i++) _tweensToAdd[i].IsAlive = false;
        _aliveTweens.Clear();
        _tweensToAdd.Clear();
    }
    void TryStartTween(GTween gTween) {
        if(!gTween.IsPlaying) gTween.Start();
    }
}
