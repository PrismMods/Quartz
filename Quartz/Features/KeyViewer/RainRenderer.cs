using UnityEngine;
using UnityEngine.UI;
namespace Quartz.Features.KeyViewer;
internal sealed class RawRain {
    public int Group;
    public float Order;
    public float StartTime;
    public float EndTime = -1f;
    public float AnchorX;
    public float Width;
    public float BaseY;
    public float TrackHeight;
    public float Speed;
    public float FadePx;
    public bool Reverse;
    public Color Color;
    public Color ColorTop;
    public Color ColorBottom;
    public KeyViewerOverlay.CssAnimGradient BodyGradient;
    public float GlowSize;
    public Color GlowTop;
    public Color GlowBottom;
    public KeyViewerOverlay.CssAnimGradient GlowGradient;
    public Color ShadowColor;
    public float ShadowX, ShadowY;
    public Color BorderColor;
    public float BorderWidth;
    public int BorderSide;
    public float CornerRadius;
    public bool Dotted;
    public float DotLength;
    public float GapLength;
    public float InvTrackHeight, FadeStartD, InvFadePx;
    public bool HasFade;
    public float BodyGradSin, BodyGradCos, BodyGradInvLine;
    public float GlowGradSin, GlowGradCos, GlowGradInvLine;
    public void Prepare() {
        InvTrackHeight = TrackHeight > 0.0001f ? 1f / TrackHeight : 0f;
        HasFade = FadePx > 0.5f && TrackHeight > 0.5f;
        FadeStartD = TrackHeight - FadePx;
        InvFadePx = HasFade ? 1f / FadePx : 0f;
        PrepareGrad(BodyGradient, Width, TrackHeight, out BodyGradSin, out BodyGradCos, out BodyGradInvLine);
        PrepareGrad(GlowGradient, Width, TrackHeight, out GlowGradSin, out GlowGradCos, out GlowGradInvLine);
    }
    private static void PrepareGrad(KeyViewerOverlay.CssAnimGradient grad, float w, float h,
        out float sin, out float cos, out float invLine) {
        if(grad == null) { sin = cos = invLine = 0f; return; }
        float angle = grad.AngleDeg * Mathf.Deg2Rad;
        sin = Mathf.Sin(angle);
        cos = Mathf.Cos(angle);
        invLine = 1f / Mathf.Max(Mathf.Abs(w * sin) + Mathf.Abs(h * cos), 0.0001f);
    }
    public void Reset() {
        Group = 0; Order = 0f; StartTime = 0f; EndTime = -1f;
        AnchorX = 0f; Width = 0f; BaseY = 0f; TrackHeight = 0f; Speed = 0f; FadePx = 0f;
        Reverse = false;
        Color = default; ColorTop = default; ColorBottom = default; BodyGradient = null;
        GlowSize = 0f; GlowTop = default; GlowBottom = default; GlowGradient = null;
        ShadowColor = default; ShadowX = 0f; ShadowY = 0f;
        BorderColor = default; BorderWidth = 0f; BorderSide = 0; CornerRadius = 0f;
        Dotted = false; DotLength = 0f; GapLength = 0f;
        InvTrackHeight = 0f; FadeStartD = 0f; InvFadePx = 0f; HasFade = false;
        BodyGradSin = BodyGradCos = BodyGradInvLine = 0f;
        GlowGradSin = GlowGradCos = GlowGradInvLine = 0f;
    }
}
internal sealed class RainGraphic : MaskableGraphic {
    private List<RawRain>[] groups;
    private float now;
    private static Texture2D roundTex;
    private static readonly Vector2 SolidUV = new(0.5f, 0.5f);
    private static readonly UIVertex BaseVert = MakeBaseVert();
    private static UIVertex MakeBaseVert() {
        UIVertex v = UIVertex.simpleVert;
        v.uv0 = SolidUV;
        return v;
    }
    public override Texture mainTexture {
        get {
            if(roundTex == null) roundTex = Resource.ProceduralTexture.Circle(48);
            return roundTex;
        }
    }
    public void SetSource(List<RawRain>[] source) {
        groups = source;
        SetVerticesDirty();
    }
    public void SetFrame(float frameTime) {
        now = frameTime;
        SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper vh) {
        vh.Clear();
        if(groups == null) return;
        Rect layer = rectTransform.rect;
        for(int g = 0; g < groups.Length; g++) {
            List<RawRain> active = groups[g];
            for(int i = 0; i < active.Count; i++) AddDrop(vh, layer, active[i]);
        }
    }
    private void AddDrop(VertexHelper vh, Rect layer, RawRain raw) {
        float lead = (now - raw.StartTime) * raw.Speed;
        float trail = raw.EndTime < 0f ? 0f : Mathf.Max(0f, (now - raw.EndTime) * raw.Speed);
        float dNear = trail;
        float dFar = Mathf.Min(lead, raw.TrackHeight);
        float height = dFar - dNear;
        if(height <= 0.5f || raw.Width <= 0.5f) return;
        float dropY = raw.Reverse ? raw.BaseY + raw.TrackHeight - dFar : raw.BaseY + dNear;
        float xMin = layer.xMin + raw.AnchorX - (raw.Width * 0.5f);
        float xMax = xMin + raw.Width;
        float yMin = layer.yMax + dropY;
        float yMax = yMin + height;
        if(raw.Dotted && raw.DotLength > 0.5f) {
            AddDottedDrop(vh, raw, dNear, dFar, xMin, xMax, yMin, height);
            return;
        }
        if(raw.ShadowColor.a > 0.001f) {
            EmitBody(vh, raw, dNear, dFar,
                xMin + raw.ShadowX, xMax + raw.ShadowX, yMin + raw.ShadowY, yMax + raw.ShadowY,
                yMin + raw.ShadowY, height, raw.ShadowColor, true);
        }
        EmitBody(vh, raw, dNear, dFar, xMin, xMax, yMin, yMax, yMin, height, default, false);
        EmitBorder(vh, raw, dNear, dFar, xMin, xMax, yMin, yMax, height);
        if(raw.GlowSize <= 0.5f) return;
        float dMin = raw.Reverse ? dFar : dNear;
        float dMax = raw.Reverse ? dNear : dFar;
        AddGlow(vh, raw, dNear, dFar, xMin, yMin, xMax, yMax,
            BodyAlphaAtD(raw, dMin), BodyAlphaAtD(raw, dMax));
    }
    private static void EmitBody(VertexHelper vh, RawRain raw, float dNear, float dFar,
        float xMin, float xMax, float yMin, float yMax, float yOrigin, float height,
        Color tint, bool tinted) {
        float r = Mathf.Min(raw.CornerRadius, Mathf.Min((xMax - xMin) * 0.5f, (yMax - yMin) * 0.5f));
        if(r <= 0.5f) {
            EmitSpan(vh, raw, dNear, dFar, xMin, xMax, yMin, yMax, yOrigin, height, tint, tinted);
            return;
        }
        float yBot = yMin + r;
        float yTop = yMax - r;
        float centerX = (xMin + xMax) * 0.5f;
        Color c0 = BodyColor(raw, dNear, dFar, centerX, yMin, yOrigin, height, tint, tinted);
        Color c1 = BodyColor(raw, dNear, dFar, centerX, yBot, yOrigin, height, tint, tinted);
        Color c2 = BodyColor(raw, dNear, dFar, centerX, yTop, yOrigin, height, tint, tinted);
        Color c3 = BodyColor(raw, dNear, dFar, centerX, yMax, yOrigin, height, tint, tinted);
        AddQuadUV(vh, xMin, yMin, xMin + r, yBot, c0, c1, 0f, 0f, 0.5f, 0.5f);
        if(xMax - xMin > 2f * r) AddQuad(vh, xMin + r, yMin, xMax - r, yBot, c0, c1);
        AddQuadUV(vh, xMax - r, yMin, xMax, yBot, c0, c1, 0.5f, 0f, 1f, 0.5f);
        if(yTop > yBot)
            EmitSpan(vh, raw, dNear, dFar, xMin, xMax, yBot, yTop, yOrigin, height, tint, tinted);
        AddQuadUV(vh, xMin, yTop, xMin + r, yMax, c2, c3, 0f, 0.5f, 0.5f, 1f);
        if(xMax - xMin > 2f * r) AddQuad(vh, xMin + r, yTop, xMax - r, yMax, c2, c3);
        AddQuadUV(vh, xMax - r, yTop, xMax, yMax, c2, c3, 0.5f, 0.5f, 1f, 1f);
    }
    private static void EmitSpan(VertexHelper vh, RawRain raw, float dNear, float dFar,
        float xMin, float xMax, float yMin, float yMax, float yOrigin, float height,
        Color tint, bool tinted) {
        if(raw.BodyGradient != null && !tinted) {
            KeyViewerOverlay.CssAnimGradient gradient = raw.BodyGradient;
            int slices = Mathf.Clamp(gradient.Stops.Length * 2, 4, 16);
            float sin = raw.BodyGradSin;
            float cos = raw.BodyGradCos;
            float invTrackH = raw.InvTrackHeight;
            float invLine = raw.BodyGradInvLine;
            float localXMin = xMin - raw.AnchorX;
            float localXMax = xMax - raw.AnchorX;
            float invSlices = 1f / slices;
            float invHeight = height > 0.0001f ? 1f / height : 0f;
            float d0 = DistanceForY(raw, dNear, dFar, yMin, yOrigin, invHeight);
            float a0 = FadeAtD(raw, d0);
            Color32 prevL = GradientAtPrecomp(gradient, localXMin, d0, a0, raw.TrackHeight, invTrackH, sin, cos, invLine);
            Color32 prevR = GradientAtPrecomp(gradient, localXMax, d0, a0, raw.TrackHeight, invTrackH, sin, cos, invLine);
            int baseIdx = vh.currentVertCount;
            UIVertex v = BaseVert;
            v.position = new Vector3(xMin, yMin, 0f); v.color = prevL; vh.AddVert(v);
            v.position = new Vector3(xMax, yMin, 0f); v.color = prevR; vh.AddVert(v);
            for(int i = 1; i <= slices; i++) {
                float nextY = Mathf.Lerp(yMin, yMax, i * invSlices);
                float d1 = DistanceForY(raw, dNear, dFar, nextY, yOrigin, invHeight);
                float a1 = FadeAtD(raw, d1);
                Color32 nextL = GradientAtPrecomp(gradient, localXMin, d1, a1, raw.TrackHeight, invTrackH, sin, cos, invLine);
                Color32 nextR = GradientAtPrecomp(gradient, localXMax, d1, a1, raw.TrackHeight, invTrackH, sin, cos, invLine);
                int cur = baseIdx + i * 2;
                int prev = cur - 2;
                v.position = new Vector3(xMin, nextY, 0f); v.color = nextL; vh.AddVert(v);
                v.position = new Vector3(xMax, nextY, 0f); v.color = nextR; vh.AddVert(v);
                vh.AddTriangle(prev, prev + 1, cur + 1);
                vh.AddTriangle(cur + 1, cur, prev);
            }
            return;
        }
        float midX = (xMin + xMax) * 0.5f;
        Color cMin = BodyColor(raw, dNear, dFar, midX, yMin, yOrigin, height, tint, tinted);
        Color cMax = BodyColor(raw, dNear, dFar, midX, yMax, yOrigin, height, tint, tinted);
        if(raw.HasFade) {
            float fadeStartD = raw.FadeStartD;
            float span = dFar - dNear;
            if(span > 0.0001f) {
                float tB = raw.Reverse
                    ? (fadeStartD - dFar) / (dNear - dFar)
                    : (fadeStartD - dNear) / span;
                float yMid = yOrigin + (tB * height);
                if(yMid > yMin + 0.01f && yMid < yMax - 0.01f) {
                    Color cMid = BodyColor(raw, dNear, dFar, midX, yMid, yOrigin, height, tint, tinted);
                    AddQuad(vh, xMin, yMin, xMax, yMid, cMin, cMid);
                    AddQuad(vh, xMin, yMid, xMax, yMax, cMid, cMax);
                    return;
                }
            }
        }
        AddQuad(vh, xMin, yMin, xMax, yMax, cMin, cMax);
    }
    private static void EmitBorder(VertexHelper vh, RawRain raw, float dNear, float dFar,
        float xMin, float xMax, float yMin, float yMax, float height) {
        float bw = raw.BorderWidth;
        if(bw <= 0.01f || raw.BorderColor.a <= 0.001f) return;
        bw = Mathf.Min(bw, Mathf.Min((xMax - xMin) * 0.5f, (yMax - yMin) * 0.5f));
        float r = Mathf.Min(raw.CornerRadius, Mathf.Min((xMax - xMin) * 0.5f, (yMax - yMin) * 0.5f));
        float inset = Mathf.Max(r, 0f);
        Color bottom = BorderColor(raw, dNear, dFar, yMin, yMin, height);
        Color top = BorderColor(raw, dNear, dFar, yMax, yMin, height);
        bool vertical = raw.BorderSide != 2;
        bool horizontal = raw.BorderSide != 1;
        if(vertical) {
            float y0 = yMin + inset, y1 = yMax - inset;
            if(y1 > y0) {
                Color c0 = BorderColor(raw, dNear, dFar, y0, yMin, height);
                Color c1 = BorderColor(raw, dNear, dFar, y1, yMin, height);
                AddQuad(vh, xMin, y0, xMin + bw, y1, c0, c1);
                AddQuad(vh, xMax - bw, y0, xMax, y1, c0, c1);
            }
        }
        if(horizontal) {
            float x0 = xMin + inset, x1 = xMax - inset;
            if(x1 > x0) {
                Color bottomTopEdge = BorderColor(raw, dNear, dFar, yMin + bw, yMin, height);
                Color topBottomEdge = BorderColor(raw, dNear, dFar, yMax - bw, yMin, height);
                AddQuad(vh, x0, yMin, x1, yMin + bw, bottom, bottomTopEdge);
                AddQuad(vh, x0, yMax - bw, x1, yMax, topBottomEdge, top);
            }
        }
        if(r <= 0.5f || !vertical || !horizontal) return;
        float rIn = Mathf.Max(0f, r - bw);
        AddArcBand(vh, raw, dNear, dFar, xMin + r, yMin + r, r, rIn, 2, yMin, height);
        AddArcBand(vh, raw, dNear, dFar, xMax - r, yMin + r, r, rIn, 3, yMin, height);
        AddArcBand(vh, raw, dNear, dFar, xMax - r, yMax - r, r, rIn, 0, yMin, height);
        AddArcBand(vh, raw, dNear, dFar, xMin + r, yMax - r, r, rIn, 1, yMin, height);
    }
    private const int MaxArcSteps = 12;
    private static readonly float[][] ArcCos = BuildArcTable(true);
    private static readonly float[][] ArcSin = BuildArcTable(false);
    private static float[][] BuildArcTable(bool cosine) {
        float[][] table = new float[MaxArcSteps + 1][];
        for(int steps = 3; steps <= MaxArcSteps; steps++) {
            float[] row = new float[steps + 1];
            for(int i = 0; i <= steps; i++) {
                float a = Mathf.PI * 0.5f * i / steps;
                row[i] = cosine ? Mathf.Cos(a) : Mathf.Sin(a);
            }
            table[steps] = row;
        }
        return table;
    }
    private static void Rotate(int quadrant, float c, float s, out float x, out float y) {
        switch(quadrant) {
            case 1: x = -s; y = c; break;
            case 2: x = -c; y = -s; break;
            case 3: x = s; y = -c; break;
            default: x = c; y = s; break;
        }
    }
    private static void AddArcBand(VertexHelper vh, RawRain raw, float dNear, float dFar,
        float cx, float cy, float rOuter, float rInner, int quadrant, float yMin, float height) {
        int steps = Mathf.Clamp(Mathf.CeilToInt(rOuter * 0.5f), 3, MaxArcSteps);
        float[] cosRow = ArcCos[steps];
        float[] sinRow = ArcSin[steps];
        float invHeight = height > 0.0001f ? 1f / height : 0f;
        Rotate(quadrant, cosRow[0], sinRow[0], out float c, out float s);
        Color32 col = BorderColorFast(raw, dNear, dFar, cy + s * rOuter, yMin, invHeight);
        int baseIdx = vh.currentVertCount;
        UIVertex v = BaseVert;
        v.color = col;
        v.position = new Vector3(cx + c * rInner, cy + s * rInner, 0f); vh.AddVert(v);
        v.position = new Vector3(cx + c * rOuter, cy + s * rOuter, 0f); vh.AddVert(v);
        for(int i = 1; i <= steps; i++) {
            Rotate(quadrant, cosRow[i], sinRow[i], out c, out s);
            v.color = BorderColorFast(raw, dNear, dFar, cy + s * rOuter, yMin, invHeight);
            int cur = baseIdx + i * 2;
            int prev = cur - 2;
            v.position = new Vector3(cx + c * rInner, cy + s * rInner, 0f); vh.AddVert(v);
            v.position = new Vector3(cx + c * rOuter, cy + s * rOuter, 0f); vh.AddVert(v);
            vh.AddTriangle(prev, prev + 1, cur + 1);
            vh.AddTriangle(cur + 1, cur, prev);
        }
    }
    private static Color BodyColor(RawRain raw, float dNear, float dFar, float x, float y, float yMin,
        float height, Color tint, bool tinted) {
        float invHeight = height > 0.0001f ? 1f / height : 0f;
        float d = DistanceForY(raw, dNear, dFar, y, yMin, invHeight);
        float fade = FadeAtD(raw, d);
        Color c = raw.BodyGradient == null
            ? ColorAtD(raw, d, fade)
            : GradientAtPrecomp(raw.BodyGradient, x - raw.AnchorX, d, fade,
                raw.TrackHeight, raw.InvTrackHeight, raw.BodyGradSin, raw.BodyGradCos, raw.BodyGradInvLine);
        if(!tinted) return c;
        return new Color(tint.r, tint.g, tint.b, tint.a * c.a);
    }
    private static float DistanceForY(RawRain raw, float dNear, float dFar, float y, float yMin, float invHeight) {
        float t = (y - yMin) * invHeight;
        return raw.Reverse ? Mathf.Lerp(dFar, dNear, t) : Mathf.Lerp(dNear, dFar, t);
    }
    private static float FadeAtD(RawRain raw, float d) =>
        raw.HasFade ? AlphaAtD(d, raw.FadeStartD, raw.TrackHeight, raw.InvFadePx) : 1f;
    private static Color GradientAtPrecomp(KeyViewerOverlay.CssAnimGradient gradient,
        float localX, float d, float alpha, float trackHeight, float invTrackH,
        float sin, float cos, float invLine) {
        float py = (0.5f - d * invTrackH) * trackHeight;
        float t = Mathf.Clamp01(0.5f + (localX * sin - py * cos) * invLine);
        Color color = KeyViewerOverlay.SampleDmGradient(gradient, t);
        color.a *= alpha;
        return color;
    }
    private static Color BorderColor(RawRain raw, float dNear, float dFar, float y, float yMin, float height) {
        float invHeight = height > 0.0001f ? 1f / height : 0f;
        return BorderColorFast(raw, dNear, dFar, y, yMin, invHeight);
    }
    private static Color BorderColorFast(RawRain raw, float dNear, float dFar, float y, float yMin, float invHeight) {
        float d = DistanceForY(raw, dNear, dFar, y, yMin, invHeight);
        float alpha = FadeAtD(raw, d);
        return new Color(raw.BorderColor.r, raw.BorderColor.g, raw.BorderColor.b, raw.BorderColor.a * alpha);
    }
    private static void AddDottedDrop(VertexHelper vh, RawRain raw, float dNear, float dFar, float xMin, float xMax, float yMin, float height) {
        float span = dFar - dNear;
        if(span <= 0.0001f) return;
        float invSpan = 1f / span;
        float period = Mathf.Max(1f, raw.DotLength + raw.GapLength);
        float dotLength = raw.DotLength;
        int kStart = Mathf.FloorToInt(dNear / period);
        int kEnd = Mathf.CeilToInt(dFar / period);
        const int MaxSegments = 256;
        if(kEnd - kStart > MaxSegments) {
            float scale = (kEnd - kStart) / (float)MaxSegments;
            period *= scale;
            dotLength *= scale;
            kStart = Mathf.FloorToInt(dNear / period);
            kEnd = Mathf.CeilToInt(dFar / period);
        }
        bool hasShadow = raw.ShadowColor.a > 0.001f;
        bool hasGlow = raw.GlowSize > 0.5f;
        for(int k = kStart; k <= kEnd; k++) {
            float segStart = Mathf.Max(dNear, k * period);
            float segEnd = Mathf.Min(dFar, k * period + dotLength);
            if(segEnd <= segStart) continue;
            float tA = raw.Reverse ? (dFar - segStart) * invSpan : (segStart - dNear) * invSpan;
            float tB = raw.Reverse ? (dFar - segEnd) * invSpan : (segEnd - dNear) * invSpan;
            float yA = yMin + tA * height;
            float yB = yMin + tB * height;
            float ySegMin = Mathf.Min(yA, yB);
            float ySegMax = Mathf.Max(yA, yB);
            float dA = raw.Reverse ? segEnd : segStart;
            float dB = raw.Reverse ? segStart : segEnd;
            Color cA = ColorAtD(raw, dA, FadeAtD(raw, dA));
            Color cB = ColorAtD(raw, dB, FadeAtD(raw, dB));
            if(hasShadow) {
                AddQuad(vh, xMin + raw.ShadowX, ySegMin + raw.ShadowY, xMax + raw.ShadowX, ySegMax + raw.ShadowY,
                    Tint(raw.ShadowColor, cA.a), Tint(raw.ShadowColor, cB.a));
            }
            AddQuad(vh, xMin, ySegMin, xMax, ySegMax, cA, cB);
            if(hasGlow) AddGlow(vh, raw, segStart, segEnd, xMin, ySegMin, xMax, ySegMax, cA.a, cB.a);
        }
    }
    private static void AddQuad(VertexHelper vh, float xMin, float yMin, float xMax, float yMax, Color bottom, Color top) {
        int idx = vh.currentVertCount;
        UIVertex v = BaseVert;
        Color32 cBot = bottom;
        Color32 cTop = top;
        v.color = cBot;
        v.position = new Vector3(xMin, yMin, 0f); vh.AddVert(v);
        v.position = new Vector3(xMax, yMin, 0f); vh.AddVert(v);
        v.color = cTop;
        v.position = new Vector3(xMax, yMax, 0f); vh.AddVert(v);
        v.position = new Vector3(xMin, yMax, 0f); vh.AddVert(v);
        vh.AddTriangle(idx, idx + 1, idx + 2);
        vh.AddTriangle(idx + 2, idx + 3, idx);
    }
    private static void AddQuadUV(VertexHelper vh, float xMin, float yMin, float xMax, float yMax,
        Color bottom, Color top, float u0, float v0, float u1, float v1) {
        int idx = vh.currentVertCount;
        UIVertex v = BaseVert;
        Color32 cBot = bottom;
        Color32 cTop = top;
        v.color = cBot;
        v.position = new Vector3(xMin, yMin, 0f); v.uv0 = new Vector2(u0, v0); vh.AddVert(v);
        v.position = new Vector3(xMax, yMin, 0f); v.uv0 = new Vector2(u1, v0); vh.AddVert(v);
        v.color = cTop;
        v.position = new Vector3(xMax, yMax, 0f); v.uv0 = new Vector2(u1, v1); vh.AddVert(v);
        v.position = new Vector3(xMin, yMax, 0f); v.uv0 = new Vector2(u0, v1); vh.AddVert(v);
        vh.AddTriangle(idx, idx + 1, idx + 2);
        vh.AddTriangle(idx + 2, idx + 3, idx);
    }
    private static void AddGlow(VertexHelper vh, RawRain raw, float dNear, float dFar,
        float xMin, float yMin, float xMax, float yMax, float minAlpha, float maxAlpha) {
        float g = raw.GlowSize;
        if(g <= 0.5f) return;
        Color glowBL = GlowColor(raw, xMin, dNear, minAlpha);
        Color glowBR = GlowColor(raw, xMax, dNear, minAlpha);
        Color glowTR = GlowColor(raw, xMax, dFar, maxAlpha);
        Color glowTL = GlowColor(raw, xMin, dFar, maxAlpha);
        if(glowBL.a <= 0.002f && glowBR.a <= 0.002f && glowTR.a <= 0.002f && glowTL.a <= 0.002f) return;
        Color32 cBL = glowBL, cBR = glowBR, cTR = glowTR, cTL = glowTL;
        Color32 zBL = new(cBL.r, cBL.g, cBL.b, 0), zBR = new(cBR.r, cBR.g, cBR.b, 0);
        Color32 zTR = new(cTR.r, cTR.g, cTR.b, 0), zTL = new(cTL.r, cTL.g, cTL.b, 0);
        int i = vh.currentVertCount;
        UIVertex v = BaseVert;
        v.position = new Vector3(xMin, yMin, 0f); v.color = cBL; vh.AddVert(v);
        v.position = new Vector3(xMax, yMin, 0f); v.color = cBR; vh.AddVert(v);
        v.position = new Vector3(xMax, yMax, 0f); v.color = cTR; vh.AddVert(v);
        v.position = new Vector3(xMin, yMax, 0f); v.color = cTL; vh.AddVert(v);
        v.position = new Vector3(xMin - g, yMin, 0f); v.color = zBL; vh.AddVert(v);
        v.position = new Vector3(xMin - g, yMax, 0f); v.color = zTL; vh.AddVert(v);
        v.position = new Vector3(xMin, yMax + g, 0f); v.color = zTL; vh.AddVert(v);
        v.position = new Vector3(xMax, yMax + g, 0f); v.color = zTR; vh.AddVert(v);
        v.position = new Vector3(xMax + g, yMax, 0f); v.color = zTR; vh.AddVert(v);
        v.position = new Vector3(xMax + g, yMin, 0f); v.color = zBR; vh.AddVert(v);
        v.position = new Vector3(xMax, yMin - g, 0f); v.color = zBR; vh.AddVert(v);
        v.position = new Vector3(xMin, yMin - g, 0f); v.color = zBL; vh.AddVert(v);
        v.position = new Vector3(xMin - g, yMin - g, 0f); v.color = zBL; vh.AddVert(v);
        v.position = new Vector3(xMax + g, yMin - g, 0f); v.color = zBR; vh.AddVert(v);
        v.position = new Vector3(xMax + g, yMax + g, 0f); v.color = zTR; vh.AddVert(v);
        v.position = new Vector3(xMin - g, yMax + g, 0f); v.color = zTL; vh.AddVert(v);
        vh.AddTriangle(i + 4, i + 0, i + 3); vh.AddTriangle(i + 3, i + 5, i + 4);
        vh.AddTriangle(i + 1, i + 9, i + 8); vh.AddTriangle(i + 8, i + 2, i + 1);
        vh.AddTriangle(i + 3, i + 2, i + 7); vh.AddTriangle(i + 7, i + 6, i + 3);
        vh.AddTriangle(i + 11, i + 10, i + 1); vh.AddTriangle(i + 1, i + 0, i + 11);
        vh.AddTriangle(i + 12, i + 11, i + 0); vh.AddTriangle(i + 0, i + 4, i + 12);
        vh.AddTriangle(i + 10, i + 13, i + 9); vh.AddTriangle(i + 9, i + 1, i + 10);
        vh.AddTriangle(i + 5, i + 3, i + 6); vh.AddTriangle(i + 6, i + 15, i + 5);
        vh.AddTriangle(i + 2, i + 8, i + 14); vh.AddTriangle(i + 14, i + 7, i + 2);
    }
    private static Color GlowColor(RawRain raw, float x, float d, float bodyAlpha) {
        if(raw.GlowGradient != null) {
            return GradientAtPrecomp(raw.GlowGradient, x - raw.AnchorX, d, FadeAtD(raw, d),
                raw.TrackHeight, raw.InvTrackHeight, raw.GlowGradSin, raw.GlowGradCos, raw.GlowGradInvLine);
        }
        float t = Mathf.Clamp01(d * raw.InvTrackHeight);
        Color color = Color.Lerp(raw.GlowBottom, raw.GlowTop, t);
        color.a *= bodyAlpha;
        return color;
    }
    private static float BodyAlphaAtD(RawRain raw, float d) {
        float t = Mathf.Clamp01(d * raw.InvTrackHeight);
        return Mathf.Lerp(raw.ColorBottom.a, raw.ColorTop.a, t) * FadeAtD(raw, d);
    }
    private static Color ColorAtD(RawRain raw, float d, float alphaMul) {
        float t = Mathf.Clamp01(d * raw.InvTrackHeight);
        Color c = Color.Lerp(raw.ColorBottom, raw.ColorTop, t);
        c.a *= alphaMul;
        return c;
    }
    private static float AlphaAtD(float d, float fadeStartD, float trackH, float invFade) {
        if(d <= fadeStartD) return 1f;
        if(d >= trackH) return 0f;
        return (trackH - d) * invFade;
    }
    private static Color Tint(Color tint, float alpha) =>
        new(tint.r, tint.g, tint.b, tint.a * alpha);
}
