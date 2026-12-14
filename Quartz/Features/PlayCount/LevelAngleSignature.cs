using System.Buffers;
using System.Globalization;
namespace Quartz.Features.PlayCount;
public static class LevelAngleSignature {
    public static string Extract(string text) {
        if(string.IsNullOrEmpty(text)) return null;
        int i = text.IndexOf("\"angleData\"", StringComparison.Ordinal);
        if(i >= 0) {
            int open = text.IndexOf('[', i);
            int close = open >= 0 ? text.IndexOf(']', open) : -1;
            if(close > open) {
                string angles = Normalize(text.AsSpan(open + 1, close - open - 1));
                if(angles != null) return angles;
            }
        }
        i = text.IndexOf("\"pathData\"", StringComparison.Ordinal);
        if(i >= 0) {
            int open = text.IndexOf('"', i + 10);
            int close = open >= 0 ? text.IndexOf('"', open + 1) : -1;
            if(close > open) {
                int len = close - open - 1;
                return string.Create(5 + len, (text, open + 1, len), static (dst, state) => {
                    "path:".AsSpan().CopyTo(dst);
                    state.text.AsSpan(state.Item2, state.len).CopyTo(dst.Slice(5));
                });
            }
        }
        return null;
    }
    private static string Normalize(ReadOnlySpan<char> raw) {
        int count = 1;
        for(int i = 0; i < raw.Length; i++) if(raw[i] == ',') count++;
        int cap = 16 + (count * 6);
        char[] buf = ArrayPool<char>.Shared.Rent(cap);
        try {
            int pos = 0;
            "angles:".AsSpan().CopyTo(buf);
            pos += 7;
            count.TryFormat(buf.AsSpan(pos), out int countLen, default, CultureInfo.InvariantCulture);
            pos += countLen;
            int start = 0;
            while(true) {
                int comma = raw.Slice(start).IndexOf(',');
                ReadOnlySpan<char> slice = (comma < 0 ? raw.Slice(start) : raw.Slice(start, comma)).Trim();
                if(!float.TryParse(slice, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) return null;
                if(pos + 64 > buf.Length) {
                    char[] bigger = ArrayPool<char>.Shared.Rent(buf.Length * 2);
                    buf.AsSpan(0, pos).CopyTo(bigger);
                    ArrayPool<char>.Shared.Return(buf);
                    buf = bigger;
                }
                buf[pos++] = ':';
                int iv = (int)v;
                int written;
                if(iv == v && iv is > -1_000_000 and < 1_000_000 && (iv != 0 || BitConverter.SingleToInt32Bits(v) == 0)) {
                    iv.TryFormat(buf.AsSpan(pos), out written, default, CultureInfo.InvariantCulture);
                } else if(!v.TryFormat(buf.AsSpan(pos), out written, "0.###", CultureInfo.InvariantCulture)) {
                    return null;
                }
                pos += written;
                if(comma < 0) break;
                start += comma + 1;
            }
            return new string(buf, 0, pos);
        } finally {
            ArrayPool<char>.Shared.Return(buf);
        }
    }
}
