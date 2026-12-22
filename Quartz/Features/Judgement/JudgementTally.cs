using Quartz.Compat.Game;
namespace Quartz.Features.Judgement;
internal sealed class JudgementTally {
    private readonly int[] counts = new int[16];
    internal void Reset() => System.Array.Clear(counts, 0, counts.Length);
    internal void Record(HitMargin hit) {
        // Since 3.4.0 the game reports a midspin as its own judgement on top of the perfect for the tile it spins from.
        // HitKinds files it under Auto, which the Perfect slot adds, so each midspin showed as two perfects. Skip it, as
        // the combo does. (Older games have no Midspin margin and report only the perfect.)
        if(HitKinds.IsMidspin(hit)) return;
        int idx = (int)HitKinds.Of(hit);
        if(idx >= 0 && idx < counts.Length) counts[idx]++;
    }
    internal int SlotCount(int slot) => slot switch {
        0 => Count(HitKind.FailOverload),
        1 => Count(HitKind.TooEarly),
        2 => Count(HitKind.VeryEarly),
        3 => Count(HitKind.EarlyPerfect),
        4 => Count(HitKind.Perfect) + Count(HitKind.Auto),
        5 => Count(HitKind.LatePerfect),
        6 => Count(HitKind.VeryLate),
        7 => Count(HitKind.TooLate),
        8 => Count(HitKind.FailMiss),
        _ => 0,
    };
    private int Count(HitKind hit) {
        int idx = (int)hit;
        return idx >= 0 && idx < counts.Length ? counts[idx] : 0;
    }
}
