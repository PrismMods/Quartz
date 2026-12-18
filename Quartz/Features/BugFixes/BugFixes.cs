using HarmonyLib;
using Quartz.Core;
using Quartz.Game;
using Quartz.IO;
namespace Quartz.Features.BugFixes;
public static class BugFixes {
    public static SettingsFile<BugFixesSettings> ConfMgr { get; private set; }
    public static BugFixesSettings Conf => ConfMgr?.Data;
    public static void EnsureConf() => ConfMgr ??= SettingsFile<BugFixesSettings>.Loaded("BugFixes.json");
    public static void Save() => ConfMgr?.RequestSave();
    internal static string FixSeparators(string path, bool windows) =>
        windows || string.IsNullOrEmpty(path) || path.IndexOf('\\') < 0 ? path : path.Replace('\\', '/');
    [HarmonyPatch(typeof(scnEditor), nameof(scnEditor.SwitchToEditMode))]
    private static class EditorPitchPatch {
        private static void Postfix(scnEditor __instance) {
            if(!MainCore.IsModEnabled || Conf == null || !Conf.EditorPitch) return;
            if(__instance.levelData == null || ADOBase.conductor == null || ADOBase.conductor.song == null) return;
            ADOBase.conductor.song.pitch = __instance.levelData.pitch * 0.01f;
        }
    }
    [HarmonyPatch(typeof(TextureManager), nameof(TextureManager.LoadTexture))]
    private static class LoadTexturePatch {
        // Priority.First (800): literal avoids referencing a compile-time const missing from IL-derived stubs.
        [HarmonyPriority(800)]
        private static void Prefix(ref string filePath) {
            if(!MainCore.IsModEnabled || Conf == null || !Conf.WindowsPaths) return;
            filePath = FixSeparators(filePath, HookInput.IsWindowsRuntime);
        }
    }
}
