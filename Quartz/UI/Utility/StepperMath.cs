using System.Globalization;
namespace Quartz.UI.Utility;
internal static class StepperMath {
    internal const float ScrubRangePixels = 400f;
    internal static float Snap(float value, float min, float max, float step) {
        if(float.IsNaN(value)) return min;
        double v = step > 0f ? Math.Round(value / (double)step, MidpointRounding.AwayFromZero) * step : value;
        return (float)Math.Min(max, Math.Max(min, v));
    }
    internal static float Step(float value, int direction, float min, float max, float step) =>
        Snap(value + (Math.Sign(direction) * (step > 0f ? step : 1f)), min, max, step);
    internal static float Scrub(float start, float pixels, float min, float max, float step) {
        float perPixel = Math.Max(step > 0f ? step / 4f : 0f, (max - min) / ScrubRangePixels);
        return Snap(start + (pixels * perPixel), min, max, step);
    }
    internal static bool TryParse(string raw, out float value) {
        value = 0f;
        if(raw == null) return false;
        string s = raw.Trim().Replace(',', '.');
        int end = 0;
        if(end < s.Length && s[end] is '-' or '+') end++;
        bool dot = false;
        int digits = 0;
        while(end < s.Length) {
            char c = s[end];
            if(c is >= '0' and <= '9') digits++;
            else if(c == '.' && !dot) dot = true;
            else break;
            end++;
        }
        return digits > 0
            && float.TryParse(s[..end], NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && !float.IsInfinity(value);
    }
}
