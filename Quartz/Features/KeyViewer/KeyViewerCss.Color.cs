#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Quartz.Core;
namespace Quartz.Features.KeyViewer;
public sealed partial class KeyViewerStylesheet {
    public static bool TryParseColor(string v, out CssColor color) {
        if(string.IsNullOrEmpty(v)) {
            color = CssColor.Unset;
            return false;
        }
        return TryParseColor(v.AsSpan(), 1f, out color);
    }
    internal static bool TryParseColor(ReadOnlySpan<char> v, float defaultAlpha, out CssColor color) {
        color = CssColor.Unset;
        ReadOnlySpan<char> s = v.Trim();
        if(s.Length == 0) { return false; }
        if(s[0] == '#') {
            return TryParseHex(s, defaultAlpha, out color);
        }
        if(s.Equals("transparent".AsSpan(), StringComparison.OrdinalIgnoreCase)) {
            color = CssColor.Transparent;
            return true;
        }
        if(s.Length >= 4 && s.StartsWith("rgb".AsSpan(), StringComparison.OrdinalIgnoreCase)) {
            int lp = s.IndexOf('(');
            int rp = lp >= 0 ? s.Slice(lp).IndexOf(')') : -1;
            if(lp < 0 || rp < 0) { return false; }
            ReadOnlySpan<char> inner = s.Slice(lp + 1, rp - 1);
            if(!SplitRgb4(inner, out ReadOnlySpan<char> p0, out ReadOnlySpan<char> p1,
                out ReadOnlySpan<char> p2, out ReadOnlySpan<char> p3, out int count) || count < 3) {
                return false;
            }
            color = new CssColor(Comp(p0, 255f), Comp(p1, 255f), Comp(p2, 255f),
                count >= 4 ? Alpha(p3) : defaultAlpha);
            return true;
        }
        if(s.Length >= 4 && s.StartsWith("hsl".AsSpan(), StringComparison.OrdinalIgnoreCase)) {
            int lp = s.IndexOf('(');
            int rp = lp >= 0 ? s.Slice(lp).IndexOf(')') : -1;
            if(lp < 0 || rp < 0) { return false; }
            ReadOnlySpan<char> inner = s.Slice(lp + 1, rp - 1);
            if(!SplitRgb4(inner, out ReadOnlySpan<char> p0, out ReadOnlySpan<char> p1,
                out ReadOnlySpan<char> p2, out ReadOnlySpan<char> p3, out int count) || count < 3) {
                return false;
            }
            ReadOnlySpan<char> hueSpan = p0.Trim();
            if(hueSpan.EndsWith("deg".AsSpan(), StringComparison.OrdinalIgnoreCase)) {
                hueSpan = hueSpan.Slice(0, hueSpan.Length - 3).Trim();
            }
            float h = float.TryParse(hueSpan, NumberStyles.Float, CultureInfo.InvariantCulture, out float hv) ? hv : 0f;
            float sl = Pct(p1);
            float ll = Pct(p2);
            float a = count >= 4 ? Alpha(p3) : defaultAlpha;
            HslToRgb(h, sl, ll, out float r, out float g, out float b);
            color = new CssColor(r, g, b, a);
            return true;
        }
        if(NamedColor(s, out CssColor named)) {
            color = named;
            return true;
        }
        return TryParseHex(s, defaultAlpha, out color);
    }
    private static bool TryParseHex(ReadOnlySpan<char> s, float defaultAlpha, out CssColor color) {
        color = CssColor.Unset;
        int start = 0;
        while(start < s.Length && s[start] == '#') start++;
        int len = s.Length - start;
        if(len is 3 or 4) {
            if(!TryHexNibble(s[start], out int r)
                || !TryHexNibble(s[start + 1], out int g)
                || !TryHexNibble(s[start + 2], out int b)) { return false; }
            float a = defaultAlpha;
            if(len == 4) {
                if(!TryHexNibble(s[start + 3], out int an)) { return false; }
                a = an / 15f;
            }
            color = new CssColor(r / 15f, g / 15f, b / 15f, a);
            return true;
        }
        if(len is 6 or 8) {
            if(!TryHexByte(s, start, out int r)
                || !TryHexByte(s, start + 2, out int g)
                || !TryHexByte(s, start + 4, out int b)) { return false; }
            float a = defaultAlpha;
            if(len == 8) {
                if(!TryHexByte(s, start + 6, out int ab)) { return false; }
                a = ab / 255f;
            }
            color = new CssColor(r / 255f, g / 255f, b / 255f, a);
            return true;
        }
        return false;
    }
    private static bool SplitRgb4(ReadOnlySpan<char> inner,
        out ReadOnlySpan<char> p0, out ReadOnlySpan<char> p1,
        out ReadOnlySpan<char> p2, out ReadOnlySpan<char> p3, out int count) {
        p0 = p1 = p2 = p3 = default;
        count = 0;
        int i = 0, n = inner.Length;
        while(i < n) {
            while(i < n && (inner[i] == ',' || inner[i] == '/')) i++;
            if(i >= n) break;
            int start = i;
            while(i < n && inner[i] != ',' && inner[i] != '/') i++;
            ReadOnlySpan<char> part = inner.Slice(start, i - start);
            switch(count) {
                case 0: p0 = part; break;
                case 1: p1 = part; break;
                case 2: p2 = part; break;
                case 3: p3 = part; break;
            }
            count++;
            if(count == 4) break;
        }
        return count >= 3;
    }
    private static void HslToRgb(float h, float s, float l, out float r, out float g, out float b) {
        h = ((h % 360f) + 360f) % 360f / 360f;
        if(s <= 0f) {
            r = g = b = l;
            return;
        }
        float q = l < 0.5f ? l * (1f + s) : l + s - l * s;
        float p = 2f * l - q;
        r = HueToRgb(p, q, h + 1f / 3f);
        g = HueToRgb(p, q, h);
        b = HueToRgb(p, q, h - 1f / 3f);
    }
    private static float HueToRgb(float p, float q, float t) {
        if(t < 0f) { t += 1f; }
        if(t > 1f) { t -= 1f; }
        if(t < 1f / 6f) { return p + (q - p) * 6f * t; }
        if(t < 1f / 2f) { return q; }
        if(t < 2f / 3f) { return p + (q - p) * (2f / 3f - t) * 6f; }
        return p;
    }
    private static bool TryHexNibble(char c, out int nibble) {
        uint d = (uint)(c - '0');
        if(d <= 9u) { nibble = (int)d; return true; }
        uint l = (uint)((c | 0x20) - 'a');
        if(l <= 5u) { nibble = (int)l + 10; return true; }
        nibble = 0;
        return false;
    }
    private static bool TryHexByte(ReadOnlySpan<char> s, int index, out int value) {
        if(TryHexNibble(s[index], out int hi) && TryHexNibble(s[index + 1], out int lo)) {
            value = (hi << 4) | lo;
            return true;
        }
        value = 0;
        return false;
    }
    internal static float Comp(string s, float scale) => Comp(s.AsSpan(), scale);
    internal static float Comp(ReadOnlySpan<char> s, float scale) {
        ReadOnlySpan<char> t = s.Trim();
        if(t.Length > 0 && t[t.Length - 1] == '%') {
            ReadOnlySpan<char> num = t.Slice(0, t.Length - 1).Trim();
            return float.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out float pct) ? Clamp01(pct / 100f) : 1f;
        }
        return float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? Clamp01(v / scale) : 1f;
    }
    private static float Pct(ReadOnlySpan<char> s) {
        ReadOnlySpan<char> t = s.Trim();
        while(t.Length > 0 && t[t.Length - 1] == '%') t = t.Slice(0, t.Length - 1);
        t = t.Trim();
        return float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? Clamp01(v / 100f) : 0f;
    }
    internal static float Alpha(string s) => Alpha(s.AsSpan());
    internal static float Alpha(ReadOnlySpan<char> s) {
        ReadOnlySpan<char> t = s.Trim();
        if(t.Length > 0 && t[t.Length - 1] == '%') {
            ReadOnlySpan<char> num = t.Slice(0, t.Length - 1).Trim();
            return float.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out float pct) ? Clamp01(pct / 100f) : 1f;
        }
        return float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? Clamp01(v <= 1f ? v : v / 255f) : 1f;
    }
    private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    private static bool NamedColor(ReadOnlySpan<char> name, out CssColor color) {
        ReadOnlySpan<char> s = name.Trim();
        switch(s.Length) {
            case 3:
                if(s.Equals("red".AsSpan(), StringComparison.OrdinalIgnoreCase)) { color = new CssColor(1f, 0f, 0f, 1f); return true; }
                break;
            case 4:
                if(s.Equals("lime".AsSpan(), StringComparison.OrdinalIgnoreCase)) { color = new CssColor(0f, 1f, 0f, 1f); return true; }
                if(s.Equals("blue".AsSpan(), StringComparison.OrdinalIgnoreCase)) { color = new CssColor(0f, 0f, 1f, 1f); return true; }
                if(s.Equals("cyan".AsSpan(), StringComparison.OrdinalIgnoreCase) || s.Equals("aqua".AsSpan(), StringComparison.OrdinalIgnoreCase)) { color = new CssColor(0f, 1f, 1f, 1f); return true; }
                if(s.Equals("gray".AsSpan(), StringComparison.OrdinalIgnoreCase) || s.Equals("grey".AsSpan(), StringComparison.OrdinalIgnoreCase)) { color = new CssColor(0.5f, 0.5f, 0.5f, 1f); return true; }
                if(s.Equals("pink".AsSpan(), StringComparison.OrdinalIgnoreCase)) { color = new CssColor(1f, 0.753f, 0.796f, 1f); return true; }
                break;
            case 5:
                if(s.Equals("white".AsSpan(), StringComparison.OrdinalIgnoreCase)) { color = new CssColor(1f, 1f, 1f, 1f); return true; }
                if(s.Equals("black".AsSpan(), StringComparison.OrdinalIgnoreCase)) { color = new CssColor(0f, 0f, 0f, 1f); return true; }
                if(s.Equals("green".AsSpan(), StringComparison.OrdinalIgnoreCase)) { color = new CssColor(0f, 0.5f, 0f, 1f); return true; }
                break;
            case 6:
                if(s.Equals("yellow".AsSpan(), StringComparison.OrdinalIgnoreCase)) { color = new CssColor(1f, 1f, 0f, 1f); return true; }
                if(s.Equals("silver".AsSpan(), StringComparison.OrdinalIgnoreCase)) { color = new CssColor(0.75f, 0.75f, 0.75f, 1f); return true; }
                if(s.Equals("orange".AsSpan(), StringComparison.OrdinalIgnoreCase)) { color = new CssColor(1f, 0.647f, 0f, 1f); return true; }
                if(s.Equals("purple".AsSpan(), StringComparison.OrdinalIgnoreCase)) { color = new CssColor(0.5f, 0f, 0.5f, 1f); return true; }
                break;
            case 7:
                if(s.Equals("magenta".AsSpan(), StringComparison.OrdinalIgnoreCase) || s.Equals("fuchsia".AsSpan(), StringComparison.OrdinalIgnoreCase)) { color = new CssColor(1f, 0f, 1f, 1f); return true; }
                break;
        }
        color = CssColor.Unset;
        return false;
    }
}
