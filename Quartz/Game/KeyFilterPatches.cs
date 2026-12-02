using System.Reflection;
using HarmonyLib;
using Quartz.Compat.Game;
using Quartz.Features.KeyLimiter;
namespace Quartz.Game;
// Key Limiter and the chatter blocker are separate features filtering the same count, so the patch belongs to neither.
internal static class KeyFilterPatches {
    [HarmonyPatch]
    private static class SimulatedPlayerControlUpdatePatch {
        // The standalone Key Viewer has neither feature, so it leaves the game's count alone.
        private static bool Prepare() => !Core.Info.KeyViewerOnly;
        private static MethodBase TargetMethod() => GameApi.PlayerControlUpdateTarget;
        private static void Prefix() => ChatterBlocker.NotePlayerBatch(true);
        private static void Postfix() => ChatterBlocker.NotePlayerBatch(false);
    }
    [HarmonyPatch]
    private static class CountValidKeysPressedPatch {
        private static bool Prepare() => !Core.Info.KeyViewerOnly;
        private static MethodBase TargetMethod() => GameApi.CountValidKeysPressedTarget;
        private static bool Prefix(ref int __result) {
            if(!ChatterBlocker.ShouldFilter()) return true;
            __result = ChatterBlocker.CountValidKeysPressed();
            return false;
        }
    }
}
