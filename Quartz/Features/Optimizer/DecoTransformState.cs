namespace Quartz.Features.Optimizer;
public sealed class DecoTransformState {
    public bool Primed;
    public float PivotX;
    public float PivotY;
    public float ParallaxOffX;
    public float ParallaxOffY;
    public float MultX;
    public float MultY;
    public float StartRot;
    public float RotAngle;
    public float ScaleX;
    public float ScaleY;
    public float ScaleMult;
    public float TexScaleX;
    public float TexScaleY;
    public bool LockRot;
    public bool LockScale;
    public float CamX;
    public float CamY;
    public float CamRotZ;
    public float CamOrtho;
    public float CamZoom;
    public bool Matches(
        float pivotX, float pivotY,
        float parallaxOffX, float parallaxOffY,
        float multX, float multY,
        float startRot, float rotAngle,
        float scaleX, float scaleY, float scaleMult, float texScaleX, float texScaleY,
        bool lockRot, bool lockScale,
        float camX, float camY, float camRotZ, float camOrtho, float camZoom) =>
        Primed
        && PivotX == pivotX
        && PivotY == pivotY
        && ParallaxOffX == parallaxOffX
        && ParallaxOffY == parallaxOffY
        && MultX == multX
        && MultY == multY
        && StartRot == startRot
        && RotAngle == rotAngle
        && ScaleX == scaleX
        && ScaleY == scaleY
        && ScaleMult == scaleMult
        && TexScaleX == texScaleX
        && TexScaleY == texScaleY
        && LockRot == lockRot
        && LockScale == lockScale
        && CamX == camX
        && CamY == camY
        && CamRotZ == camRotZ
        && CamOrtho == camOrtho
        && CamZoom == camZoom;
    public void Record(
        float pivotX, float pivotY,
        float parallaxOffX, float parallaxOffY,
        float multX, float multY,
        float startRot, float rotAngle,
        float scaleX, float scaleY, float scaleMult, float texScaleX, float texScaleY,
        bool lockRot, bool lockScale,
        float camX, float camY, float camRotZ, float camOrtho, float camZoom) {
        Primed = true;
        PivotX = pivotX;
        PivotY = pivotY;
        ParallaxOffX = parallaxOffX;
        ParallaxOffY = parallaxOffY;
        MultX = multX;
        MultY = multY;
        StartRot = startRot;
        RotAngle = rotAngle;
        ScaleX = scaleX;
        ScaleY = scaleY;
        ScaleMult = scaleMult;
        TexScaleX = texScaleX;
        TexScaleY = texScaleY;
        LockRot = lockRot;
        LockScale = lockScale;
        CamX = camX;
        CamY = camY;
        CamRotZ = camRotZ;
        CamOrtho = camOrtho;
        CamZoom = camZoom;
    }
    public void Invalidate() => Primed = false;
}
