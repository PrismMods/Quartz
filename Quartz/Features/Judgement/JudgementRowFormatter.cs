using System.Runtime.CompilerServices;
namespace Quartz.Features.Judgement;
internal static class JudgementRowFormatter {
    internal static int DigitCount(int n) {
        if(n < 0) n = n == int.MinValue ? int.MaxValue : -n;
        if(n < 10) return 1;
        if(n < 100) return 2;
        if(n < 1000) return 3;
        if(n < 10000) return 4;
        if(n < 100000) return 5;
        if(n < 1000000) return 6;
        if(n < 10000000) return 7;
        if(n < 100000000) return 8;
        return n < 1000000000 ? 9 : 10;
    }
    internal static int WriteInt(char[] buffer, int value) {
        int pos = buffer.Length;
        if(value == 0) {
            buffer[--pos] = '0';
            return pos;
        }
        long v = value;
        bool neg = v < 0;
        if(neg) v = -v;
        while(v > 0) {
            buffer[--pos] = (char)('0' + (int)(v % 10));
            v /= 10;
        }
        if(neg) buffer[--pos] = '-';
        return pos;
    }
    internal static void BuildCompactRow(
        ref char[] rowBuf,
        out int rowLen,
        ref char[] borderBuf,
        out int borderLen,
        bool writeBorder,
        string[] slotPrefix,
        string plusMinusPrefix,
        string xPrefix,
        string gapTag,
        int[] counts,
        bool xpMode,
        int xpPlus,
        int xpMinus,
        int perfectSlot
    ) {
        int slots = counts.Length + (xpMode ? 2 : 0);
        int needRow = slots * 38 + (slots - 1) * gapTag.Length;
        if(rowBuf == null || rowBuf.Length < needRow) rowBuf = new char[needRow];
        char[] rb = rowBuf;
        int r = 0;
        char[] bb = null;
        int b = 0;
        if(writeBorder) {
            int needBorder = slots * 24 + (slots - 1) * gapTag.Length;
            if(borderBuf == null || borderBuf.Length < needBorder) borderBuf = new char[needBorder];
            bb = borderBuf;
        }
        for(int i = 0; i < counts.Length; i++) {
            if(i > 0) {
                r = WriteStr(rb, r, gapTag);
                if(writeBorder) b = WriteStr(bb, b, gapTag);
            }
            if(i == perfectSlot && xpMode) {
                r = WriteRowCount(rb, r, plusMinusPrefix, xpPlus);
                if(writeBorder) b = WriteBorderCount(bb, b, false, xpPlus);
                r = WriteStr(rb, r, gapTag);
                if(writeBorder) b = WriteStr(bb, b, gapTag);
                r = WriteRowCount(rb, r, xPrefix, counts[i]);
                if(writeBorder) b = WriteBorderCount(bb, b, true, counts[i]);
                r = WriteStr(rb, r, gapTag);
                if(writeBorder) b = WriteStr(bb, b, gapTag);
                r = WriteRowCount(rb, r, plusMinusPrefix, xpMinus);
                if(writeBorder) b = WriteBorderCount(bb, b, false, xpMinus);
            } else {
                r = WriteRowCount(rb, r, slotPrefix[i], counts[i]);
                if(writeBorder) b = WriteBorderCount(bb, b, false, counts[i]);
            }
        }
        rowLen = r;
        borderLen = b;
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int WriteStr(char[] buf, int pos, string s) {
        int n = s.Length;
        s.CopyTo(0, buf, pos, n);
        return pos + n;
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int WriteIntInline(char[] buf, int pos, int value) {
        if((uint)value < 10u) {
            buf[pos] = (char)('0' + value);
            return pos + 1;
        }
        long v = value;
        if(v < 0) {
            buf[pos++] = '-';
            v = -v;
        }
        int start = pos;
        while(v > 0) {
            long q = v / 10;
            buf[pos++] = (char)('0' + (int)(v - q * 10));
            v = q;
        }
        int lo = start, hi = pos - 1;
        while(lo < hi) {
            char tmp = buf[lo];
            buf[lo++] = buf[hi];
            buf[hi--] = tmp;
        }
        return pos;
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int WriteRowCount(char[] buf, int pos, string prefix, int count) {
        pos = WriteStr(buf, pos, prefix);
        pos = WriteIntInline(buf, pos, count);
        return WriteStr(buf, pos, "</color>");
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int WriteBorderCount(char[] buf, int pos, bool visible, int count) {
        pos = WriteStr(buf, pos, visible ? "<alpha=#FF>" : "<alpha=#00>");
        return WriteIntInline(buf, pos, count);
    }
}
