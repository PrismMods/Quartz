using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
namespace Quartz.Features.SongTitle;
internal static class SongTitleFormatting {
    private const double MaxPixelSize = 400d;
    private const double MaxPercentSize = 1000d;
    private const double MaxEmSize = 10d;
    private static readonly Regex RichTagRegex = new(@"</?[a-zA-Z#][^<>]*>", RegexOptions.None);
    private static readonly Regex HexColorTagRegex = new(@"<color=#([0-9a-fA-F]+)>", RegexOptions.IgnoreCase);
    private static readonly Regex SizeTagRegex = new(@"<size=([^<>]*)>", RegexOptions.IgnoreCase);
    private static readonly Regex SizeValueRegex = new(
        @"^([+-]?)(\d+(?:\.\d*)?|\.\d+)(.*)$",
        RegexOptions.CultureInvariant
    );
    internal static string Render(string s, bool strip) =>
        strip ? StripFormatting(s) : NormalizeRichText(s);
    internal static string StripFormatting(string s) {
        if(string.IsNullOrEmpty(s)) return s;
        if(s.IndexOf('<') >= 0) s = RichTagRegex.Replace(s, string.Empty);
        s = s.Replace("\\n", " ").Replace("\\r", " ");
        StringBuilder sb = new(s.Length);
        bool pendingSpace = false;
        foreach(char c in s) {
            if(char.IsWhiteSpace(c)) {
                if(sb.Length > 0) pendingSpace = true;
                continue;
            }
            if(pendingSpace) {
                sb.Append(' ');
                pendingSpace = false;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }
    internal static string NormalizeRichText(string s) {
        if(string.IsNullOrEmpty(s) || s.IndexOf('<') < 0) return s;
        return NormalizeSizeTags(NormalizeColorTags(s));
    }
    internal static string NormalizeColorTags(string s) {
        if(string.IsNullOrEmpty(s) || s.IndexOf("<color=#", StringComparison.OrdinalIgnoreCase) < 0) return s;
        return HexColorTagRegex.Replace(s, m => {
            string hex = m.Groups[1].Value;
            int valid = hex.Length switch {
                >= 8 => 8,
                6 or 7 => 6,
                4 or 5 => 4,
                3 => 3,
                _ => 0,
            };
            if(valid == 0) return string.Empty;
            return valid == hex.Length ? m.Value : $"<color=#{hex.Substring(0, valid)}>";
        });
    }
    // Legacy UI.Text hides negative <size=-N> as 0, while TMP treats signed <size> as
    // relative (fontSize - N) without clamping below 0, inverting glyphs to |-N| px.
    internal static string NormalizeSizeTags(string s) {
        if(string.IsNullOrEmpty(s) || s.IndexOf("<size=", StringComparison.OrdinalIgnoreCase) < 0) return s;
        return SizeTagRegex.Replace(s, m => {
            string raw = m.Groups[1].Value.Trim().Trim('"', '\'').Trim();
            Match parsed = SizeValueRegex.Match(raw);
            if(!parsed.Success) return m.Value;
            string sign = parsed.Groups[1].Value;
            if(sign == "-") return "<size=0>";
            string unit = parsed.Groups[3].Value.TrimStart();
            bool isPercent = unit.Length > 0 && unit[0] == '%';
            bool isEm = !isPercent && unit.Length > 0 && (unit[0] == 'e' || unit[0] == 'E');
            double max = isPercent ? MaxPercentSize : isEm ? MaxEmSize : MaxPixelSize;
            bool parsedOk = double.TryParse(
                parsed.Groups[2].Value,
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out double value
            );
            if(parsedOk && !double.IsInfinity(value) && value <= max) return m.Value;
            string suffix = isPercent ? "%" : isEm ? "em" : string.Empty;
            string clamped = max.ToString(CultureInfo.InvariantCulture);
            return $"<size={sign}{clamped}{suffix}>";
        });
    }
}
