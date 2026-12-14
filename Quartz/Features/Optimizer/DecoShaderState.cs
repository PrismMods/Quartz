namespace Quartz.Features.Optimizer;
public sealed class DecoShaderState {
    public bool Primed;
    public bool Visible;
    public bool HadShader;
    public object Sprite;
    public object Material;
    public float R;
    public float G;
    public float B;
    public float A;
    public float Opacity;
    public float RepeatX;
    public float RepeatY;
    public bool MatchesInvisible() => Primed && !Visible && !HadShader;
    public bool MatchesVisible(object sprite, object material, float r, float g, float b, float a, float opacity, float repeatX, float repeatY) =>
        Primed
        && Visible
        && !HadShader
        && ReferenceEquals(Sprite, sprite)
        && ReferenceEquals(Material, material)
        && R == r
        && G == g
        && B == b
        && A == a
        && Opacity == opacity
        && RepeatX == repeatX
        && RepeatY == repeatY;
    public void RecordInvisible() {
        Primed = true;
        Visible = false;
        HadShader = false;
        Sprite = null;
        Material = null;
    }
    public void RecordVisible(object sprite, object material, float r, float g, float b, float a, float opacity, float repeatX, float repeatY) {
        Primed = true;
        Visible = true;
        HadShader = false;
        Sprite = sprite;
        Material = material;
        R = r;
        G = g;
        B = b;
        A = a;
        Opacity = opacity;
        RepeatX = repeatX;
        RepeatY = repeatY;
    }
    public void MarkShaderActive() {
        HadShader = true;
        Primed = false;
    }
    public void Invalidate() => Primed = false;
}
