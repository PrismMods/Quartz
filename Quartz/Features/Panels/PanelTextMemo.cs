using System.Globalization;
using System.Text;
namespace Quartz.Features.Panels;
internal sealed class PanelTextMemo {
    private static readonly string[] PctFormats = ["0", "0.0", "0.00", "0.000", "0.0000", "0.00000", "0.000000"];
    private static readonly string[] TrimmedPctFormats = ["0", "0.#", "0.##", "0.###", "0.####", "0.#####", "0.######"];
    private const int TrimZerosFlag = 10;
    private double a = double.NaN, b;
    private int d;
    private string text;
    private static float Clean(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;
    private static int EncodeDecimals(int decimals, bool trimZeros) {
        int c = decimals < 0 ? 0 : decimals > 6 ? 6 : decimals;
        return c + (trimZeros ? TrimZerosFlag : 0);
    }
    private static bool EqualsSpan(string existing, ReadOnlySpan<char> span) {
        if(existing == null || existing.Length != span.Length) return false;
        for(int i = 0; i < span.Length; i++)
            if(existing[i] != span[i]) return false;
        return true;
    }
    private string Commit(double na, double nb, int nd, ReadOnlySpan<char> formatted) {
        a = na;
        b = nb;
        d = nd;
        if(EqualsSpan(text, formatted)) return text;
        return text = new string(formatted);
    }
    private static string FormatFor(int encoded) =>
        (encoded >= TrimZerosFlag ? TrimmedPctFormats : PctFormats)[encoded % TrimZerosFlag];
    public string Int(int value) {
        if(text != null && a == value && b == 0.0 && d == 0) return text;
        Span<char> buf = stackalloc char[16];
        if(value.TryFormat(buf, out int len, default, CultureInfo.InvariantCulture))
            return Commit(value, 0.0, 0, buf[..len]);
        a = value;
        b = 0.0;
        d = 0;
        return text = value.ToString(CultureInfo.InvariantCulture);
    }
    public string Num(float value, bool percent = false) {
        int nd = percent ? 1 : 0;
        if(text != null && a == value && b == 0.0 && d == nd) return text;
        Span<char> buf = stackalloc char[48];
        if(value.TryFormat(buf, out int len, "0.##", CultureInfo.InvariantCulture)) {
            if(percent && len < buf.Length) buf[len++] = '%';
            return Commit(value, 0.0, nd, buf[..len]);
        }
        a = value;
        b = 0.0;
        d = nd;
        string s = value.ToString("0.##", CultureInfo.InvariantCulture);
        return text = percent ? s + "%" : s;
    }
    public string Pct(float ratio, int decimals, bool trimZeros) {
        float clean = Clean(ratio);
        int nd = EncodeDecimals(decimals, trimZeros);
        if(text != null && a == clean && b == -1.0 && d == nd) return text;
        Span<char> buf = stackalloc char[48];
        string fmt = FormatFor(nd);
        if((clean * 100f).TryFormat(buf, out int len, fmt, CultureInfo.InvariantCulture) && len < buf.Length) {
            buf[len++] = '%';
            return Commit(clean, -1.0, nd, buf[..len]);
        }
        a = clean;
        b = -1.0;
        d = nd;
        return text = (clean * 100f).ToString(fmt, CultureInfo.InvariantCulture) + "%";
    }
    public string PctRange(float start, float end, int decimals, bool trimZeros) {
        float cs = Clean(start);
        float ce = Clean(end);
        int nd = EncodeDecimals(decimals, trimZeros);
        if(text != null && a == cs && b == ce && d == nd) return text;
        Span<char> buf = stackalloc char[96];
        string fmt = FormatFor(nd);
        if((cs * 100f).TryFormat(buf, out int len1, fmt, CultureInfo.InvariantCulture)
            && len1 + 4 < buf.Length) {
            buf[len1++] = '%';
            buf[len1++] = ' ';
            buf[len1++] = '-';
            buf[len1++] = ' ';
            if((ce * 100f).TryFormat(buf[len1..], out int len2, fmt, CultureInfo.InvariantCulture)
                && len1 + len2 < buf.Length) {
                int total = len1 + len2;
                buf[total++] = '%';
                return Commit(cs, ce, nd, buf[..total]);
            }
        }
        a = cs;
        b = ce;
        d = nd;
        return text = (cs * 100f).ToString(fmt, CultureInfo.InvariantCulture) + "% - "
            + (ce * 100f).ToString(fmt, CultureInfo.InvariantCulture) + "%";
    }
}
internal sealed class PanelTemplate {
    private readonly struct Segment {
        public readonly string Text;
        public readonly string Raw;
        public readonly bool IsToken;
        public Segment(string text, string raw, bool isToken) {
            Text = text;
            Raw = raw;
            IsToken = isToken;
        }
    }
    private string source;
    private Segment[] segments;
    private bool hasBraces;
    public void Append(StringBuilder dst, string template, Func<string, string> resolve) {
        if(string.IsNullOrEmpty(template)) return;
        if(!ReferenceEquals(source, template)) Compile(template);
        if(!hasBraces) {
            dst.Append(template);
            return;
        }
        Segment[] segs = segments;
        for(int i = 0; i < segs.Length; i++) {
            Segment seg = segs[i];
            if(!seg.IsToken) {
                dst.Append(seg.Text);
                continue;
            }
            string resolved = resolve != null ? resolve(seg.Text) : null;
            dst.Append(resolved ?? seg.Raw);
        }
    }
    private void Compile(string template) {
        source = template;
        hasBraces = template.IndexOf('{') >= 0;
        if(!hasBraces) {
            segments = null;
            return;
        }
        List<Segment> list = [];
        StringBuilder literal = new();
        int i = 0, n = template.Length;
        while(i < n) {
            char c = template[i];
            if(c == '{') {
                if(i + 1 < n && template[i + 1] == '{') {
                    literal.Append('{');
                    i += 2;
                    continue;
                }
                int close = template.IndexOf('}', i + 1);
                if(close < 0) {
                    literal.Append(template, i, n - i);
                    break;
                }
                string name = template.Substring(i + 1, close - i - 1).Trim();
                if(name.Length == 0) {
                    literal.Append(template, i, close - i + 1);
                } else {
                    if(literal.Length > 0) {
                        list.Add(new Segment(literal.ToString(), null, false));
                        literal.Clear();
                    }
                    list.Add(new Segment(name, template.Substring(i, close - i + 1), true));
                }
                i = close + 1;
                continue;
            }
            if(c == '}' && i + 1 < n && template[i + 1] == '}') {
                literal.Append('}');
                i += 2;
                continue;
            }
            literal.Append(c);
            i++;
        }
        if(literal.Length > 0) list.Add(new Segment(literal.ToString(), null, false));
        segments = [.. list];
    }
}
