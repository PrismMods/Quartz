using Quartz.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.Features.KeyViewer;
public static partial class KeyViewerOverlay {
    private const float GraphUpdateMs = 100f;
    private const float GraphAnimMs = 150f;
    private static void AddDmNoteGraph(int index, DmNoteSpec spec) {
        (Image fill, Image border) = NewBoxVisual(
            "DmNoteGraph_" + index, buildRoot, spec.X, spec.Y, spec.W, spec.H,
            spec.GraphBorderRadius, spec.GraphBorderWidth);
        fill.color = spec.GraphBg;
        border.color = spec.GraphBorderWidth <= 0.01f
            ? new Color(spec.GraphBorder.r, spec.GraphBorder.g, spec.GraphBorder.b, 0f)
            : spec.GraphBorder;
        Mask mask = fill.GetComponent<Mask>() ?? fill.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = spec.FillGradient == null && spec.GraphBg.a > 0.002f;
        if(!mask.showMaskGraphic) fill.color = Color.white;
        if(spec.FillGradient != null) {
            GameObject gradObj = new("GraphFillGrad");
            gradObj.transform.SetParent(fill.transform, false);
            gradObj.AddComponent<RectTransform>();
            RawImage ri = gradObj.AddComponent<RawImage>();
            ri.raycastTarget = false;
            gradObj.transform.SetAsFirstSibling();
            ApplySurfaceGradient(ri, spec.FillGradient, spec.W, spec.H);
        }
        GameObject obj = new("GraphPlot");
        obj.transform.SetParent(fill.transform, false);
        RectTransform rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        float inset = spec.GraphBorderWidth;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
        obj.AddComponent<Canvas>().overrideSorting = false;
        KpsGraphGraphic plot = obj.AddComponent<KpsGraphGraphic>();
        plot.raycastTarget = false;
        plot.Init(spec);
        BuildGraphImage(fill.rectTransform, spec);
        if(spec.GraphBorderWidth > 0.01f && spec.BorderGradient != null) {
            border.enabled = false;
            GameObject maskObj = new("GraphBorderGradientMask");
            maskObj.transform.SetParent(fill.transform, false);
            RectTransform maskRt = maskObj.AddComponent<RectTransform>();
            maskRt.anchorMin = Vector2.zero;
            maskRt.anchorMax = Vector2.one;
            maskRt.offsetMin = Vector2.zero;
            maskRt.offsetMax = Vector2.zero;
            Image maskImg = maskObj.AddComponent<Image>();
            maskImg.sprite = MainCore.Spr.GetRing(
                Mathf.Max(0.5f, spec.GraphBorderRadius), Mathf.Max(0.1f, spec.GraphBorderWidth));
            maskImg.type = Image.Type.Sliced;
            maskImg.raycastTarget = false;
            maskObj.AddComponent<Mask>().showMaskGraphic = false;
            GameObject gradObj = new("GraphBorderGradient");
            gradObj.transform.SetParent(maskObj.transform, false);
            gradObj.AddComponent<RectTransform>();
            RawImage ri = gradObj.AddComponent<RawImage>();
            ri.raycastTarget = false;
            ApplySurfaceGradient(ri, spec.BorderGradient, spec.W, spec.H);
        }
    }
    private static void ApplyGraphCss(DmNoteSpec spec, CssGraphStyle g) {
        if(g.Bg.Has) spec.GraphBg = ToColor(g.Bg);
        if(g.BorderColor.Has) spec.GraphBorder = ToColor(g.BorderColor);
        if(g.BorderWidth.HasValue) spec.GraphBorderWidth = Mathf.Clamp(g.BorderWidth.Value, 0f, 20f);
        if(g.Radius.HasValue) spec.GraphBorderRadius = Mathf.Clamp(g.Radius.Value, 0f, 100f);
        if(g.Color.Has) spec.GraphColor = ToColor(g.Color);
    }
    private sealed class KpsGraphGraphic : MaskableGraphic {
        private byte _statKind;
        private bool _bar;
        private float _speedMs = 1000f;
        private bool _showAvg = true;
        private bool _anim = true;
        private Color _color = Color.white;
        private Color32 _color32 = new(255, 255, 255, 255);
        private float[] _history = new float[10];
        private float[] _animFrom = new float[10];
        private float[] _animTo = new float[10];
        private float _max = 1f;
        private long _sum;
        private int _samples;
        private int _avg;
        private float _nextSample;
        private float _lastSample = -1f;
        private float _animStart = -1f;
        public void Init(DmNoteSpec spec) {
            _statKind = ParseGraphStatKind(spec.GraphStat);
            _bar = string.Equals(spec.GraphType, "bar", StringComparison.OrdinalIgnoreCase);
            _speedMs = Mathf.Clamp(spec.GraphSpeed, 500f, 5000f);
            _showAvg = spec.GraphShowAvg;
            _anim = spec.GraphAnim;
            _color = spec.GraphColor;
            _color32 = spec.GraphColor;
            color = Color.white;
            int size = Mathf.Max(1, Mathf.CeilToInt(_speedMs / GraphUpdateMs));
            _history = new float[size];
            _animFrom = new float[size];
            _animTo = new float[size];
            ResetHistory();
        }
        public void ResetHistory() {
            Array.Clear(_history, 0, _history.Length);
            Array.Clear(_animFrom, 0, _animFrom.Length);
            Array.Clear(_animTo, 0, _animTo.Length);
            _max = 1f;
            _sum = 0;
            _samples = 0;
            _avg = 0;
            _nextSample = 0f;
            _lastSample = -1f;
            _animStart = -1f;
            SetVerticesDirty();
        }
        private void Update() {
            float now = KvClock.Now;
            if(now >= _nextSample) {
                float step = GraphUpdateMs / 1000f;
                int shift = 1;
                if(_lastSample >= 0f) {
                    shift = Mathf.Clamp(Mathf.FloorToInt((now - _lastSample) / step), 1, _animTo.Length);
                }
                _lastSample = now;
                Sample(shift, now);
                _nextSample = now + step;
            }
            if(_anim && _animStart >= 0f) {
                float t = Mathf.Clamp01((now - _animStart) / (GraphAnimMs / 1000f));
                float e = 1f - (1f - t) * (1f - t) * (1f - t);
                bool moved = false;
                for(int i = 0; i < _history.Length; i++) {
                    float v = Mathf.Lerp(_animFrom[i], _animTo[i], e);
                    if(!moved && Mathf.Abs(v - _history[i]) > 0.0005f) moved = true;
                    _history[i] = v;
                }
                if(moved) SetVerticesDirty();
                if(t >= 1f) _animStart = -1f;
            }
        }
        private void Sample(int shift, float now) {
            int value = Mathf.Max(0, GraphStatValue(_statKind));
            if(value > _max) _max = value;
            if(value > 0) {
                _sum += value;
                _samples++;
            }
            _avg = _samples > 0 ? Mathf.RoundToInt(_sum / (float)_samples) : 0;
            int len = _animTo.Length;
            int keep = len - shift;
            if(keep > 0) Array.Copy(_animTo, shift, _animTo, 0, keep);
            for(int i = Mathf.Max(0, keep); i < len; i++) _animTo[i] = value;
            if(Equal(_history, _animTo)) {
                _animStart = -1f;
                return;
            }
            if(_anim) {
                Array.Copy(_history, _animFrom, _history.Length);
                _animStart = now;
            } else {
                Array.Copy(_animTo, _history, _history.Length);
                SetVerticesDirty();
            }
        }
        private static bool Equal(float[] a, float[] b) {
            for(int i = 0; i < a.Length; i++)
                if(Mathf.Abs(a[i] - b[i]) > 0.001f) return false;
            return true;
        }
        protected override void OnPopulateMesh(VertexHelper vh) {
            vh.Clear();
            float[] h = _history;
            if(h == null || h.Length == 0) return;
            Rect r = rectTransform.rect;
            float w = r.width, ht = r.height;
            if(w <= 1f || ht <= 1f) return;
            float ox = r.xMin, oy = r.yMin;
            float safeMax = Mathf.Max(_max, 1f);
            if(_bar) BuildBars(vh, h, w, ht, ox, oy, safeMax);
            else BuildLine(vh, h, w, ht, ox, oy, safeMax);
        }
        private void BuildLine(VertexHelper vh, float[] h, float w, float ht, float ox, float oy, float safeMax) {
            int n = h.Length;
            float denom = Mathf.Max(n - 1, 1);
            Span<float> px = n <= 256 ? stackalloc float[n] : new float[n];
            Span<float> py = n <= 256 ? stackalloc float[n] : new float[n];
            float invDenom = 1f / denom;
            float invSafeMax = 1f / safeMax;
            for(int i = 0; i < n; i++) {
                px[i] = ox + (i * invDenom) * w;
                float v = h[i];
                py[i] = v <= 0f ? oy : oy + Mathf.Min(v * invSafeMax, 1f) * ht;
            }
            for(int i = 0; i < n - 1; i++) {
                if(py[i] <= oy && py[i + 1] <= oy) continue;
                float a0 = Mathf.Lerp(0.05f, 0.15f, i * invDenom);
                float a1 = Mathf.Lerp(0.05f, 0.15f, (i + 1) * invDenom);
                Color32 cb0 = Fade32(a0), cb1 = Fade32(a1);
                AddQuad(vh,
                    new Vector2(px[i], oy), new Vector2(px[i + 1], oy),
                    new Vector2(px[i + 1], py[i + 1]), new Vector2(px[i], py[i]),
                    cb0, cb1, cb1, cb0);
            }
            if(_showAvg) {
                float ay = oy + Mathf.Min(_avg * invSafeMax, 1f) * ht;
                Color32 ac = Fade32(0.5f);
                float dash = 4f, gap = 4f, x = ox, endX = ox + w;
                while(x < endX) {
                    float x2 = Mathf.Min(x + dash, endX);
                    AddQuad(vh,
                        new Vector2(x, ay - 0.5f), new Vector2(x2, ay - 0.5f),
                        new Vector2(x2, ay + 0.5f), new Vector2(x, ay + 0.5f),
                        ac, ac, ac, ac);
                    x += dash + gap;
                }
            }
            for(int i = 0; i < n - 1; i++) {
                Vector2 a = new(px[i], py[i]);
                Vector2 b = new(px[i + 1], py[i + 1]);
                Vector2 dir = b - a;
                float len = dir.magnitude;
                if(len < 0.0001f) continue;
                Vector2 nrm = new Vector2(-dir.y, dir.x) / len;
                Color32 ca = Fade32(Mathf.Lerp(0.3f, 1f, i * invDenom));
                Color32 cb = Fade32(Mathf.Lerp(0.3f, 1f, (i + 1) * invDenom));
                AddQuad(vh, a - nrm, b - nrm, b + nrm, a + nrm, ca, cb, cb, ca);
            }
        }
        private void BuildBars(VertexHelper vh, float[] h, float w, float ht, float ox, float oy, float safeMax) {
            int n = h.Length;
            float invDenom = 1f / Mathf.Max(n - 1, 1);
            float invSafeMax = 1f / safeMax;
            float gap = 1f;
            float barW = Mathf.Max((w - gap * (n - 1)) / n, 0f);
            for(int i = 0; i < n; i++) {
                float v = h[i];
                float norm = Mathf.Min(v * invSafeMax, 1f);
                if(norm <= 0f) continue;
                float barH = norm * ht;
                float x = ox + i * (barW + gap);
                Color32 c = Fade32(Mathf.Lerp(0.3f, 1f, i * invDenom));
                AddQuad(vh,
                    new Vector2(x, oy), new Vector2(x + barW, oy),
                    new Vector2(x + barW, oy + barH), new Vector2(x, oy + barH),
                    c, c, c, c);
            }
        }
        private Color32 Fade32(float a) =>
            new(_color32.r, _color32.g, _color32.b, (byte)Mathf.Clamp(Mathf.RoundToInt(_color.a * a * 255f), 0, 255));
        private static void AddQuad(VertexHelper vh, Vector2 bl, Vector2 br, Vector2 tr, Vector2 tl,
            Color32 cbl, Color32 cbr, Color32 ctr, Color32 ctl) {
            int i = vh.currentVertCount;
            vh.AddVert(bl, cbl, Vector2.zero);
            vh.AddVert(br, cbr, Vector2.zero);
            vh.AddVert(tr, ctr, Vector2.zero);
            vh.AddVert(tl, ctl, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
