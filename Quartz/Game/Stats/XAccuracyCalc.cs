using System;
using System.Collections.Generic;
using UnityEngine;
using Quartz.Compat.Game;
using Quartz.Core;
namespace Quartz.Game.Stats
{
    internal static class XAccuracyCalc
    {
        private const double CheckpointPenalty = 0.9875;
        private static List<scrFloor> cachedFloors;
        private static int cachedFloorCount = -1;
        private static int[] prefixHittable;
        private static int cachedHittableTotal;
        private static void EnsurePrefix(List<scrFloor> floors)
        {
            int count = floors.Count;
            if (ReferenceEquals(floors, cachedFloors) && count == cachedFloorCount && prefixHittable != null) return;
            int[] prefix = prefixHittable != null && prefixHittable.Length >= count ? prefixHittable : new int[count];
            int running = 0;
            for (int i = 0; i < count; i++)
            {
                scrFloor f = floors[i];
                if (f != null && !f.auto && !f.midSpin) running++;
                prefix[i] = running;
            }
            cachedFloors = floors;
            cachedFloorCount = count;
            prefixHittable = prefix;
            cachedHittableTotal = running;
        }
        private static int RemainingHittable()
        {
            scrLevelMaker lm = scrLevelMaker.instance;
            scrController ctrl = scrController.instance;
            if (lm == null || lm.listFloors == null || ctrl == null) return 0;
            List<scrFloor> floors = lm.listFloors;
            int count = floors.Count;
            if (count == 0) return 0;
            EnsurePrefix(floors);
            int seq = ctrl.currentSeqID;
            if (seq < 0) seq = 0;
            if (seq > count - 1) seq = count - 1;
            int consumedHittable = prefixHittable[seq];
            int remaining = cachedHittableTotal - consumedHittable;
            return remaining < 0 ? 0 : remaining;
        }
        private static int Hits(int[] counts, HitKind k) => HitKinds.Count(counts, k);
        private static readonly Refl.Member EditorStartFloor = new(typeof(scnEditor), "selectedFloorCached");
        private static readonly Func<scnEditor, int> EditorStartFloorFast =
            EditorStartFloor.BindAnyGetter<scnEditor, int>();
        private static int cachedXScore = int.MinValue;
        private static int cachedXScoreLost = int.MinValue;
        private static string cachedXScoreText;
        private static int EditorSkippedXScore()
        {
            if (!ADOBase.isLevelEditor || scnEditor.instance == null) return 0;
            List<scrFloor> floors = scrLevelMaker.instance != null ? scrLevelMaker.instance.listFloors : null;
            if (floors == null || floors.Count == 0) return 0;
            int start = EditorStartFloorFast != null
                ? EditorStartFloorFast(scnEditor.instance)
                : EditorStartFloor.Get(scnEditor.instance, 0);
            if (start <= 0 || start >= floors.Count) return 0;
            EnsurePrefix(floors);
            scrFloor f0 = floors[0];
            int before = prefixHittable[start] - (f0 != null && !f0.auto && !f0.midSpin ? 1 : 0);
            scrFloor sf = floors[start];
            int idx = sf != null && !sf.auto && !sf.midSpin ? before - 1 : before;
            return idx <= 0 ? 0 : (idx + 1) * 2;
        }
        internal static string XScoreText()
        {
            if (!GameApi.ShowXScore) return null;
            object t = MistakesAccess.Tracker(0);
            if (t == null) return null;
            int x = GameApi.XScore(t);
            int lost = Math.Max(0, GameApi.MaxXScore(t) - x - 2 * RemainingHittable() - EditorSkippedXScore());
            if (cachedXScoreText == null || x != cachedXScore || lost != cachedXScoreLost)
            {
                cachedXScore = x;
                cachedXScoreLost = lost;
                cachedXScoreText = x.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + " (MAX-" + lost.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
            }
            return cachedXScoreText;
        }
        internal static float MaxRatio() => MaxRatio(0);
        internal static float MaxRatio(int playerID)
        {
            try
            {
                scrController ctrl = scrController.instance;
                if (ctrl == null) return 1f;
                object t = MistakesAccess.Tracker(playerID);
                if (t == null) return 1f;
                int judged = GameApi.HitMarginTotal(t);
                if (judged < 0) return 1f;
                double checkpointFactor = Math.Pow(CheckpointPenalty, scrController.checkpointsUsed);
                if (judged > 0 && GameApi.NativeMaxXAcc(t) is float native)
                    return Mathf.Clamp01((float)(checkpointFactor * native));
                int deadTiles = GameApi.DeadTiles(t);
                int[] counts = GameApi.HitMarginCounts(t);
                double weightedSum =
                      1.0  * (Hits(counts, HitKind.Perfect) + Hits(counts, HitKind.Auto))
                    + 0.75 * (Hits(counts, HitKind.EarlyPerfect) + Hits(counts, HitKind.LatePerfect))
                    + 0.4  * (Hits(counts, HitKind.VeryEarly) + Hits(counts, HitKind.VeryLate))
                    + 0.2  * (Hits(counts, HitKind.TooEarly) + Hits(counts, HitKind.TooLate))
                    + 0.2  * deadTiles;
                double denom = judged + deadTiles;
                int remaining = RemainingHittable();
                int playerCount = MistakesAccess.PlayerCount();
                if (playerCount > 1) remaining = remaining / playerCount;
                double finalNumerator = weightedSum + remaining;
                double finalDenominator = denom + remaining;
                if (finalDenominator <= 0.0) return Mathf.Clamp01((float)checkpointFactor);
                double max = checkpointFactor * (finalNumerator / finalDenominator);
                if (double.IsNaN(max) || double.IsInfinity(max)) return 1f;
                return Mathf.Clamp01((float)max);
            }
            catch(Exception e) { Diag.Ignore(e); return 1f; }
        }
    }
}
