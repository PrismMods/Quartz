using HarmonyLib;
using Quartz.Compat;
using Quartz.Core;
namespace Quartz.Features.Replay;

// The recorded fraction affects the run even if Calibration is disabled or this
// is the Key Viewer build. Read the preset after the renderer supplies its offset.
internal static class ReplayCalibration {
    private static HarmonyLib.Harmony harmony;

    internal static void Apply() {
        if(harmony != null) return;
        try {
            var owner = new HarmonyLib.Harmony("quartz.replay.calibration");
            owner.Patch(AccessTools.Method(typeof(scrConductor), "get_calibration_i"),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(ReplayCalibration), nameof(Postfix))));
            harmony = owner;
        } catch(Exception e) { Diag.Warn(e, "applying replay calibration"); }
    }

    internal static void Remove() {
        if(harmony == null) return;
        try {
            harmony.UnpatchOwn();
            harmony = null;
        } catch(Exception e) { Diag.Warn(e, "removing replay calibration"); }
    }

    private static void Postfix(ref float __result) {
        if(ReplaySession.Active) __result = ReplaySession.CalibrationSeconds(__result);
    }
}
