#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
namespace Quartz.Features.KeyViewer;
public sealed partial class KeyViewerStylesheet {
    private static readonly char[] Space = { ' ', '\t', '\n', '\r' };
    private static string? FirstFamily(string v) {
        foreach(string part in SplitTopLevel(v, ',')) {
            string fam = part.Trim().Trim('"', '\'').Trim();
            if(fam.Length > 0
                && !fam.Equals("sans-serif", StringComparison.OrdinalIgnoreCase)
                && !fam.Equals("serif", StringComparison.OrdinalIgnoreCase)
                && !fam.Equals("monospace", StringComparison.OrdinalIgnoreCase)) {
                return fam;
            }
        }
        return null;
    }
    private static bool IsBold(string v) {
        ReadOnlySpan<char> t = v.AsSpan().Trim();
        if(t.Equals("bold".AsSpan(), StringComparison.OrdinalIgnoreCase)
            || t.Equals("bolder".AsSpan(), StringComparison.OrdinalIgnoreCase)) { return true; }
        return int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out int w) && w >= 600;
    }
    private static bool TryLen(string v, out float px) => TryLen(v.AsSpan(), out px);
    private static bool TryLen(ReadOnlySpan<char> v, out float px) {
        px = 0f;
        ReadOnlySpan<char> t = v.Trim();
        int i = 0;
        int signStart = 0;
        if(i < t.Length && (t[i] == '+' || t[i] == '-')) {
            if(t[i] == '+') signStart = 1;
            i++;
        }
        int start = i;
        bool dot = false;
        while(i < t.Length && (char.IsDigit(t[i]) || (t[i] == '.' && !dot))) {
            if(t[i] == '.') { dot = true; }
            i++;
        }
        if(i == start) { return false; }
        return float.TryParse(t.Slice(signStart, i - signStart), NumberStyles.Float, CultureInfo.InvariantCulture, out px);
    }
    private static bool TryDuration(string v, out float seconds) {
        seconds = 0f;
        ReadOnlySpan<char> s = v.AsSpan();
        int i = 0, n = s.Length;
        while(i < n) {
            while(i < n && char.IsWhiteSpace(s[i])) i++;
            if(i >= n) break;
            int start = i;
            while(i < n && !char.IsWhiteSpace(s[i])) i++;
            ReadOnlySpan<char> t = s.Slice(start, i - start);
            if(t.EndsWith("ms".AsSpan(), StringComparison.OrdinalIgnoreCase)) {
                if(float.TryParse(t.Slice(0, t.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out float ms)) {
                    seconds = ms / 1000f;
                    return true;
                }
            } else if(t.EndsWith("s".AsSpan(), StringComparison.OrdinalIgnoreCase)) {
                if(float.TryParse(t.Slice(0, t.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float sec)) {
                    seconds = sec;
                    return true;
                }
            }
        }
        return false;
    }
    private static void ParseBorder(string v, CssKeyStyle s) => ParseBorderCore(v, ref s.BorderWidth, ref s.BorderColor);
    private static void ParseBorderCore(string v, ref float? width, ref CssColor color) {
        string t = v.Trim();
        if(t.Equals("none", StringComparison.OrdinalIgnoreCase) || t.Length == 0) {
            width = 0f;
            return;
        }
        bool gotWidth = false;
        foreach(string tok in SplitTopLevel(t, ' ')) {
            string p = tok.Trim();
            if(p.Length == 0 || p.Equals("solid", StringComparison.OrdinalIgnoreCase)
                || p.Equals("dashed", StringComparison.OrdinalIgnoreCase)
                || p.Equals("dotted", StringComparison.OrdinalIgnoreCase)) {
                continue;
            }
            if(!gotWidth && TryLen(p, out float w) && !LooksLikeColor(p)) {
                width = w;
                gotWidth = true;
            } else if(TryParseColor(p, out CssColor c)) { color = c; }
        }
    }
    private static void ParseInset(string v, CssLayer layer) {
        ReadOnlySpan<char> s = v.AsSpan();
        float v0 = 0f, v1 = 0f, v2 = 0f, v3 = 0f;
        int count = 0;
        int i = 0, n = s.Length;
        while(i < n && count < 4) {
            while(i < n && char.IsWhiteSpace(s[i])) i++;
            if(i >= n) break;
            int start = i;
            while(i < n && !char.IsWhiteSpace(s[i])) i++;
            if(TryLen(s.Slice(start, i - start), out float val)) {
                switch(count) {
                    case 0: v0 = val; break;
                    case 1: v1 = val; break;
                    case 2: v2 = val; break;
                    case 3: v3 = val; break;
                }
                count++;
            }
        }
        if(count == 0) { return; }
        layer.InsetT = v0;
        layer.InsetR = count >= 2 ? v1 : v0;
        layer.InsetB = count >= 3 ? v2 : v0;
        layer.InsetL = count >= 4 ? v3 : (count >= 2 ? v1 : v0);
        layer.Has = true;
    }
    private static CssShadow? ParseShadow(string v) {
        string t = v.Trim();
        if(t.Equals("none", StringComparison.OrdinalIgnoreCase) || t.Length == 0) { return null; }
        CssShadow? best = null;
        foreach(string layer in SplitTopLevel(t, ',')) {
            float x = 0f, y = 0f, blur = 0f;
            int lenIdx = 0;
            CssColor color = CssColor.Unset;
            foreach(string tok in SplitTopLevel(layer.Trim(), ' ')) {
                string p = tok.Trim();
                if(p.Length == 0 || p.Equals("inset", StringComparison.OrdinalIgnoreCase)) { continue; }
                if(LooksLikeColor(p)) {
                    if(TryParseColor(p, out CssColor c)) { color = c; }
                    continue;
                }
                if(TryLen(p, out float len)) {
                    switch(lenIdx) {
                        case 0: x = len; break;
                        case 1: y = len; break;
                        case 2: blur = len; break;
                    }
                    lenIdx++;
                }
            }
            if(lenIdx == 0) { continue; }
            var shadow = new CssShadow(x, y, blur, color.Has ? color : new CssColor(0f, 0f, 0f, 1f));
            if(best == null || blur > best.Value.Blur) { best = shadow; }
        }
        return best;
    }
    private static CssTransform? ParseTransform(string v) {
        var t = new CssTransform();
        foreach((string name, string args) in Functions(v)) {
            List<float> nums = Nums(args);
            switch(name.ToLowerInvariant()) {
                case "scale":
                    if(nums.Count >= 1) { t.ScaleX = nums[0]; t.ScaleY = nums.Count >= 2 ? nums[1] : nums[0]; t.Has = true; }
                    break;
                case "scalex": if(nums.Count >= 1) { t.ScaleX = nums[0]; t.Has = true; } break;
                case "scaley": if(nums.Count >= 1) { t.ScaleY = nums[0]; t.Has = true; } break;
                case "translate":
                    if(nums.Count >= 1) { t.TranslateX = nums[0]; t.TranslateY = nums.Count >= 2 ? nums[1] : 0f; t.Has = true; }
                    break;
                case "translatex": if(nums.Count >= 1) { t.TranslateX = nums[0]; t.Has = true; } break;
                case "translatey": if(nums.Count >= 1) { t.TranslateY = nums[0]; t.Has = true; } break;
                case "rotate": if(nums.Count >= 1) { t.RotateDeg = nums[0]; t.Has = true; } break;
            }
        }
        return t.Has ? t : null;
    }
    private static CssFilter? ParseFilter(string v) {
        var f = new CssFilter();
        foreach((string name, string args) in Functions(v)) {
            switch(name.ToLowerInvariant()) {
                case "brightness": if(TryAmount(args, out float br)) { f.Brightness = br; f.Has = true; } break;
                case "saturate": if(TryAmount(args, out float sa)) { f.Saturate = sa; f.Has = true; } break;
                case "contrast": if(TryAmount(args, out float co)) { f.Contrast = co; f.Has = true; } break;
                case "blur": if(TryLen(args, out float bl)) { f.Blur = bl; f.Has = true; } break;
                case "drop-shadow": if(ParseShadow(args) is { } ds) { f.DropShadow = ds; f.Has = true; } break;
            }
        }
        return f.Has ? f : null;
    }
    private static bool FilterBlur(string v, out float px) {
        px = 0f;
        foreach((string name, string args) in Functions(v)) {
            if(name.Equals("blur", StringComparison.OrdinalIgnoreCase) && TryLen(args, out px)) { return true; }
        }
        return false;
    }
    private static bool TryAmount(string v, out float amount) {
        ReadOnlySpan<char> t = v.AsSpan().Trim();
        if(t.Length > 0 && t[t.Length - 1] == '%') {
            ReadOnlySpan<char> num = t.Slice(0, t.Length - 1).Trim();
            if(float.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out float pct)) {
                amount = pct / 100f; return true;
            }
        }
        return float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out amount);
    }
    private static CssBlend ParseBlend(string v) {
        ReadOnlySpan<char> t = v.AsSpan().Trim();
        if(t.Equals("multiply".AsSpan(), StringComparison.OrdinalIgnoreCase)) return CssBlend.Multiply;
        if(t.Equals("screen".AsSpan(), StringComparison.OrdinalIgnoreCase)) return CssBlend.Screen;
        if(t.Equals("plus-lighter".AsSpan(), StringComparison.OrdinalIgnoreCase)
            || t.Equals("lighter".AsSpan(), StringComparison.OrdinalIgnoreCase)
            || t.Equals("add".AsSpan(), StringComparison.OrdinalIgnoreCase)
            || t.Equals("additive".AsSpan(), StringComparison.OrdinalIgnoreCase)) return CssBlend.Additive;
        if(t.Equals("darken".AsSpan(), StringComparison.OrdinalIgnoreCase)) return CssBlend.Darken;
        if(t.Equals("lighten".AsSpan(), StringComparison.OrdinalIgnoreCase)) return CssBlend.Lighten;
        return CssBlend.Normal;
    }
}
