using Quartz.Core;
namespace Quartz.UI.Tour;
public sealed class TourSequence {
    private readonly Func<int, bool> available;
    private readonly bool[] missing;
    private int direction = 1;
    public int Count { get; }
    public int Index { get; private set; } = -1;
    public bool Started => Index >= 0;
    public TourSequence(int count, Func<int, bool> available) {
        Count = Math.Max(0, count);
        this.available = available ?? (static _ => true);
        missing = new bool[Count];
    }
    public bool Usable(int index) {
        if(index < 0 || index >= Count || missing[index]) return false;
        try {
            return available(index);
        } catch(Exception e) {
            Diag.Ignore(e);
            return false;
        }
    }
    public bool Start() {
        direction = 1;
        Index = Find(0, 1);
        return Index >= 0;
    }
    public bool Next() {
        direction = 1;
        int next = Find(Index + 1, 1);
        if(next < 0) return false;
        Index = next;
        return true;
    }
    public bool Back() {
        int previous = Find(Index - 1, -1);
        if(previous < 0) return false;
        direction = -1;
        Index = previous;
        return true;
    }
    public bool MarkMissing() {
        if(Index < 0 || Index >= Count) return false;
        missing[Index] = true;
        int next = Find(Index + direction, direction);
        if(next < 0 && direction < 0) {
            direction = 1;
            next = Find(Index + 1, 1);
        }
        if(next < 0) return false;
        Index = next;
        return true;
    }
    public bool IsFirst => Started && Find(Index - 1, -1) < 0;
    public bool IsLast => Started && Find(Index + 1, 1) < 0;
    public int Position {
        get {
            if(Index < 0) return 0;
            int position = 0;
            for(int i = 0; i <= Index; i++)
                if(Usable(i)) position++;
            return Math.Max(position, 1);
        }
    }
    public int Total {
        get {
            int total = 0;
            for(int i = 0; i < Count; i++)
                if(Usable(i)) total++;
            return Math.Max(total, Started ? Position : 0);
        }
    }
    private int Find(int from, int step) {
        for(int i = from; i >= 0 && i < Count; i += step)
            if(Usable(i)) return i;
        return -1;
    }
}
