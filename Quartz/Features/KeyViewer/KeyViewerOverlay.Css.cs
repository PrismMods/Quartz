using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Quartz.Core;
using Quartz.Resource;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace Quartz.Features.KeyViewer;
public static partial class KeyViewerOverlay {
    private static readonly List<Box> cssFx = [];
    private static readonly List<Box> cssPendingFx = [];
    private static string cssCacheKey;
    private static KeyViewerStylesheet cssCache;
    private static Sprite glowSprite;
    private static RectTransform cssGlowLayer;
    private static readonly Dictionary<string, Texture2D> gradTex = [];
    private static readonly List<CssAnimGradient> cachedGradOwners = [];
    private static readonly Dictionary<string, TMP_FontAsset> cssFonts = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> cssFontPending = new(StringComparer.OrdinalIgnoreCase);
    private static volatile bool cssDownloadArrived;
    private static KeyViewerStylesheet GetStylesheet(string text) {
        if(cssCache == null || !string.Equals(cssCacheKey, text, StringComparison.Ordinal)) {
            cssCache = KeyViewerStylesheet.Parse(text);
            cssCacheKey = text;
        }
        return cssCache;
    }
    private static void ApplyCssToSpecs(List<DmNoteSpec> specs) {
        if(specs.Count == 0 || Conf == null || !Conf.DmCssEnabled
            || string.IsNullOrWhiteSpace(Conf.DmCssText)) {
            return;
        }
        try {
            KeyViewerStylesheet sheet = GetStylesheet(Conf.DmCssText);
            if(sheet.IsEmpty) return;
            EnsureFontFaces(sheet);
            foreach(DmNoteSpec spec in specs) {
                if(spec.IsImage) continue;
                if(spec.IsGraph) {
                    if(!spec.GraphInlineStyles) ApplyGraphCss(spec, sheet.ResolveGraph(spec.ClassName));
                    continue;
                }
                InlineStyleSnapshot inline = new(spec);
                sheet.ResolveKeyAndCounter(spec.ClassName, out CssKeyStyleSet keyStyle, out CssCounterStyleSet counterStyle);
                ApplyKeyStyle(spec, keyStyle);
                ApplyCounterStyle(spec, counterStyle);
                if(spec.KeyInlineStyles) inline.Restore(spec);
            }
        } catch(Exception ex) {
            MainCore.Log.Msg("[KeyViewer] CSS apply failed: " + ex.Message);
        }
    }
    private static Color SampleGradient(Color[] stops, float p) {
        int n = stops.Length;
        if(n == 1) return stops[0];
        p -= Mathf.Floor(p);
        float scaled = p * n;
        int idx = (int)scaled % n;
        int next = (idx + 1) % n;
        return Color.Lerp(stops[idx], stops[next], scaled - Mathf.Floor(scaled));
    }
    private static Color SampleGradient(CssAnimGradient gradient, float p) {
        if(gradient?.Stops == null || gradient.Stops.Length == 0) return Color.white;
        Color[] stops = gradient.Stops;
        if(stops.Length == 1) return stops[0];
        bool repeat = gradient.Period > 0.01f;
        p = repeat ? p - Mathf.Floor(p) : Mathf.Clamp01(p);
        float[] positions = gradient.Positions;
        if(positions == null || positions.Length != stops.Length) {
            float scaled = p * (stops.Length - 1);
            int index = Mathf.Min(Mathf.FloorToInt(scaled), stops.Length - 2);
            return Color.Lerp(stops[index], stops[index + 1], scaled - index);
        }
        if(p <= positions[0]) return stops[0];
        for(int i = 0; i < stops.Length - 1; i++) {
            if(p > positions[i + 1]) continue;
            float span = positions[i + 1] - positions[i];
            float t = span <= 0.00001f ? 1f : (p - positions[i]) / span;
            return Color.Lerp(stops[i], stops[i + 1], Mathf.Clamp01(t));
        }
        return stops[^1];
    }
    internal static Color SampleDmGradient(CssAnimGradient gradient, float p) =>
        SampleGradient(gradient, p);
    private static Texture2D GradientTexture(CssAnimGradient gradient, float blur) {
        if(blur == 0f && gradient.CachedTex != null) return gradient.CachedTex;
        string key = GradKey(gradient, blur);
        if(gradTex.TryGetValue(key, out Texture2D cached) && cached != null) {
            if(blur == 0f) CacheGradientOwner(gradient, cached);
            return cached;
        }
        const int w = 256, h = 1;
        Color[] row = new Color[w];
        for(int x = 0; x < w; x++) row[x] = SampleGradient(gradient, (float)x / (w - 1));
        if(blur > 0.5f) row = BoxBlur(row, Mathf.Clamp(Mathf.RoundToInt(blur * 2f), 1, 32));
        Texture2D tex = new(w, h, TextureFormat.RGBA32, false) {
            wrapMode = gradient.Period > 0.01f ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };
        tex.SetPixels(row);
        tex.Apply(false, false);
        gradTex[key] = tex;
        if(blur == 0f) CacheGradientOwner(gradient, tex);
        return tex;
    }
    private static void CacheGradientOwner(CssAnimGradient gradient, Texture2D tex) {
        if(gradient.CachedTex == null) cachedGradOwners.Add(gradient);
        gradient.CachedTex = tex;
    }
    private static Texture2D GradientTexture(Color[] stops, float blur) {
        string key = GradKey(stops, blur);
        if(gradTex.TryGetValue(key, out Texture2D cached) && cached != null) return cached;
        const int w = 256, h = 1;
        Color[] row = new Color[w];
        int n = stops.Length;
        for(int x = 0; x < w; x++) {
            float p = (float)x / w * n;
            int idx = (int)p % n;
            int next = (idx + 1) % n;
            row[x] = Color.Lerp(stops[idx], stops[next], p - Mathf.Floor(p));
        }
        if(blur > 0.5f) row = BoxBlur(row, Mathf.Clamp(Mathf.RoundToInt(blur * 2f), 1, 32));
        Texture2D tex = new(w, h, TextureFormat.RGBA32, false) {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
        };
        tex.SetPixels(row);
        tex.Apply(false, false);
        gradTex[key] = tex;
        return tex;
    }
    private static Color[] BoxBlur(Color[] src, int radius) {
        int n = src.Length;
        Color[] dst = new Color[n];
        for(int i = 0; i < n; i++) {
            float r = 0f, g = 0f, b = 0f, a = 0f;
            int cnt = 0;
            for(int k = -radius; k <= radius; k++) {
                int j = ((i + k) % n + n) % n;
                r += src[j].r; g += src[j].g; b += src[j].b; a += src[j].a;
                cnt++;
            }
            dst[i] = new Color(r / cnt, g / cnt, b / cnt, a / cnt);
        }
        return dst;
    }
    private static string GradKey(Color[] stops, float blur) {
        var sb = new StringBuilder(stops.Length * 8 + 4);
        foreach(Color c in stops) sb.Append(ColorUtility.ToHtmlStringRGBA(c));
        sb.Append('|').Append(Mathf.RoundToInt(blur));
        return sb.ToString();
    }
    private static string GradKey(CssAnimGradient gradient, float blur) {
        var sb = new StringBuilder(gradient.Stops.Length * 16 + 16);
        for(int i = 0; i < gradient.Stops.Length; i++) {
            sb.Append(ColorUtility.ToHtmlStringRGBA(gradient.Stops[i]));
            if(gradient.Positions is { Length: > 0 } positions && i < positions.Length)
                sb.Append('@').Append(Mathf.RoundToInt(positions[i] * 10000f));
        }
        sb.Append('|').Append(Mathf.RoundToInt(blur));
        sb.Append('|').Append(gradient.Period > 0.01f ? 'R' : 'C');
        return sb.ToString();
    }
    private static Sprite GlowSprite() {
        if(glowSprite != null) return glowSprite;
        const int size = 64, margin = 22;
        Texture2D tex = new(size, size, TextureFormat.RGBA32, false) {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };
        Color[] px = new Color[size * size];
        for(int y = 0; y < size; y++) {
            float ay = EdgeAlpha(y, size, margin);
            for(int x = 0; x < size; x++) {
                px[y * size + x] = new Color(1f, 1f, 1f, ay * EdgeAlpha(x, size, margin));
            }
        }
        tex.SetPixels(px);
        tex.Apply(false, false);
        glowSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, new Vector4(margin, margin, margin, margin));
        return glowSprite;
    }
    private static float EdgeAlpha(int i, int size, int margin) {
        float t = Mathf.Clamp01(Mathf.Min(i, size - 1 - i) / (float)margin);
        return t * t * (3f - 2f * t);
    }
    private static void DisposeCssRenderCaches() {
        for(int i = 0; i < cachedGradOwners.Count; i++) cachedGradOwners[i].CachedTex = null;
        cachedGradOwners.Clear();
        foreach(Texture2D tex in gradTex.Values)
            if(tex != null) UnityEngine.Object.Destroy(tex);
        gradTex.Clear();
        if(glowSprite != null) {
            UnityEngine.Object.Destroy(glowSprite.texture);
            UnityEngine.Object.Destroy(glowSprite);
            glowSprite = null;
        }
        cssFx.Clear();
        cssPendingFx.Clear();
        cssCache = null;
        cssCacheKey = null;
    }
}
