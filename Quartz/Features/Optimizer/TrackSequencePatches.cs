using System.Reflection;
using DG.Tweening;
using HarmonyLib;
namespace Quartz.Features.Optimizer;
public static class TrackSequencePatches {
    private static readonly MethodInfo Factory = AccessTools.Method(typeof(DOTween), nameof(DOTween.Sequence), Type.EmptyTypes);
    private static Sequence SequenceFor(scrFloor floor) =>
        !Optimizer.SkipEmptyTrackSequencesActive || floor == null || floor.specialColorPulse != TrackColorPulse.None
            ? DOTween.Sequence()
            : null;
    [HarmonyPatch(typeof(scrFloor), "Update")]
    private static class UpdatePatch {
        private static bool Prepare() =>
            Factory != null
            && AccessTools.Method(typeof(scrFloor), "Update") != null
            && AccessTools.Field(typeof(scrFloor), nameof(scrFloor.specialColorPulse)) != null
            && Enum.IsDefined(typeof(TrackColorPulse), nameof(TrackColorPulse.None));
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
            List<CodeInstruction> code = [.. instructions];
            int site = -1;
            for(int i = 0; i < code.Count; i++) {
                if(!code[i].Calls(Factory)) continue;
                if(site >= 0) return code;
                site = i;
            }
            if(site < 0) return code;
            CodeInstruction call = code[site];
            CodeInstruction self = new(System.Reflection.Emit.OpCodes.Ldarg_0);
            self.MoveLabelsFrom(call);
            self.MoveBlocksFrom(call);
            call.operand = AccessTools.Method(typeof(TrackSequencePatches), nameof(SequenceFor));
            code.Insert(site, self);
            return code;
        }
    }
}
