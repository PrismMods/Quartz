using ADOFAI;
using ADOFAI.Editor.Actions;
using HarmonyLib;
namespace Quartz.Features.Interop;
// Core patches so stripped-level save blocking and clean-decode button recovery outlive
// Quartz or Effect Remover being turned off.
internal static class StrippedLevelSaveGuard {
    [HarmonyPatch(typeof(LevelData), "Decode")]
    private static class DecodePatch {
        private static void Prefix() => EffectRemover.EffectRemover.OnLevelDecodeStart();
        private static void Postfix() => EffectRemover.EffectRemover.RefreshEditorSaveButtons();
    }
    [HarmonyPatch(typeof(SaveLevelEditorAction), "Execute")]
    private static class SavePatch {
        private static bool Prefix() => EffectRemover.EffectRemover.EditorSaveEnabled;
    }
    [HarmonyPatch(typeof(scnEditor), "LoadGameScene")]
    private static class EditorLoadGameScenePatch {
        private static void Postfix(scnEditor __instance) => EffectRemover.EffectRemover.OnEditorLoadGameScene(__instance);
    }
}
