using Quartz.Compat.Game;
using Quartz.Features.Judgement;
using static Asserts;
static class JudgementTallyTests {
    private const int PerfectSlot = 4;
    public static void TestMidspinIsNotCountedAsASecondPerfect() {
        JudgementTally tally = new();
        // A midspin: the game reports the perfect for the tile it spins from, then a Midspin judgement on top.
        tally.Record(HitMargin.XPerfect);
        tally.Record(HitMargin.Midspin);
        Assert(tally.SlotCount(PerfectSlot) == 1, "a midspin counts once in the Perfect slot, matching the combo");
        for(int slot = 0; slot < 9; slot++)
            if(slot != PerfectSlot) Assert(tally.SlotCount(slot) == 0, $"a midspin lands in no other slot ({slot})");
    }
    public static void TestAutoAndPerfectGradesStillFillThePerfectSlot() {
        JudgementTally tally = new();
        tally.Record(HitMargin.PerfectMinus);
        tally.Record(HitMargin.XPerfect);
        tally.Record(HitMargin.PerfectPlus);
        tally.Record(HitMargin.Auto);
        tally.Record(HitMargin.TooLate);
        Assert(tally.SlotCount(PerfectSlot) == 4, "every perfect grade and Auto still count as perfects");
        Assert(tally.SlotCount(7) == 1, "TooLate lands in its own slot");
        tally.Reset();
        Assert(tally.SlotCount(PerfectSlot) == 0, "Reset clears the tally");
    }
}
