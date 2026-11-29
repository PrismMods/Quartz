using UnityEngine;
namespace Quartz.UI.Utility;
// Ported from O5Kit's O5Palette (LGPLv3, see THIRD-PARTY-NOTICES.md). L and H are 0..1.
internal static class Oklch {
    // Overlayer's palette lifts a button by these OKLCH steps on hover and press, whatever its colour.
    internal static Color Hover(Color rest) => Shift(rest, 0.10f, 0.128f / 0.140f);
    internal static Color Pressed(Color rest) => Shift(rest, 0.21f, 0.088f / 0.140f);
    private static Color Shift(Color color, float lightness, float chroma) {
        FromRgb(color, out float l, out float c, out float h);
        return ToRgb(l + lightness, c * chroma, h, color.a);
    }
    internal static void FromRgb(Color color, out float l, out float c, out float h) {
        float r = ToLinear(Mathf.Clamp01(color.r));
        float g = ToLinear(Mathf.Clamp01(color.g));
        float b = ToLinear(Mathf.Clamp01(color.b));
        float lc = Cbrt((0.4122214708f * r) + (0.5363325363f * g) + (0.0514459929f * b));
        float mc = Cbrt((0.2119034982f * r) + (0.6806995451f * g) + (0.1073969566f * b));
        float sc = Cbrt((0.0883024619f * r) + (0.2817188376f * g) + (0.6299787005f * b));
        l = Mathf.Clamp01((0.2104542553f * lc) + (0.7936177850f * mc) - (0.0040720468f * sc));
        float labA = (1.9779984951f * lc) - (2.4285922050f * mc) + (0.4505937099f * sc);
        float labB = (0.0259040371f * lc) + (0.7827717662f * mc) - (0.8086757660f * sc);
        c = (float)Math.Sqrt((labA * labA) + (labB * labB));
        if(c < 1e-5f) {
            c = 0f;
            h = 0f;
            return;
        }
        h = (float)(Math.Atan2(labB, labA) / (2.0 * Math.PI));
        if(h < 0f) h += 1f;
    }
    // Out-of-gamut chroma is clipped.
    internal static Color ToRgb(float l, float c, float h, float a = 1f) {
        l = Mathf.Clamp01(l);
        if(l <= 0f) return new Color(0f, 0f, 0f, a);
        if(l >= 1f) return new Color(1f, 1f, 1f, a);
        c = Math.Max(0f, c);
        Direction(h, out float cos, out float sin);
        if(!TryLinear(l, c, cos, sin, out float r, out float g, out float b)) {
            float lo = 0f;
            float hi = c;
            for(int i = 0; i < 12; i++) {
                float mid = (lo + hi) * 0.5f;
                if(TryLinear(l, mid, cos, sin, out _, out _, out _)) lo = mid;
                else hi = mid;
            }
            TryLinear(l, lo, cos, sin, out r, out g, out b);
        }
        return new Color(Mathf.Clamp01(ToSrgb(r)), Mathf.Clamp01(ToSrgb(g)), Mathf.Clamp01(ToSrgb(b)), a);
    }
    internal static void Direction(float h, out float cos, out float sin) {
        double rad = h * 2.0 * Math.PI;
        cos = (float)Math.Cos(rad);
        sin = (float)Math.Sin(rad);
    }
    internal static float MaxChroma(float l, float cos, float sin) {
        if(l is <= 0f or >= 1f) return 0f;
        float lo = 0f;
        float hi = 0.4f;
        for(int i = 0; i < 14; i++) {
            float mid = (lo + hi) * 0.5f;
            if(TryLinear(l, mid, cos, sin, out _, out _, out _)) lo = mid;
            else hi = mid;
        }
        return lo;
    }
    internal static bool TryLinear(float l, float c, float cos, float sin, out float r, out float g, out float b) {
        float labA = c * cos;
        float labB = c * sin;
        float lc = l + (0.3963377774f * labA) + (0.2158037573f * labB);
        float mc = l - (0.1055613458f * labA) - (0.0638541728f * labB);
        float sc = l - (0.0894841775f * labA) - (1.2914855480f * labB);
        lc = lc * lc * lc;
        mc = mc * mc * mc;
        sc = sc * sc * sc;
        r = (4.0767416621f * lc) - (3.3077115913f * mc) + (0.2309699292f * sc);
        g = (-1.2684380046f * lc) + (2.6097574011f * mc) - (0.3413193965f * sc);
        b = (-0.0041960863f * lc) - (0.7034186147f * mc) + (1.7076147010f * sc);
        return InGamut(r) && InGamut(g) && InGamut(b);
    }
    private static bool InGamut(float v) => v is >= -1e-5f and <= 1f + 1e-5f;
    internal static float ToSrgb(float c) =>
        c <= 0.0031308f ? 12.92f * c : (float)((1.055 * Math.Pow(c, 1.0 / 2.4)) - 0.055);
    private static float ToLinear(float c) =>
        c <= 0.04045f ? c / 12.92f : (float)Math.Pow((c + 0.055) / 1.055, 2.4);
    private static float Cbrt(float x) =>
        x >= 0f ? (float)Math.Pow(x, 1.0 / 3.0) : -(float)Math.Pow(-x, 1.0 / 3.0);
}
