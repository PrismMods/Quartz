using HarmonyLib;
namespace Quartz.Features.Replay;

// The recorded fraction affects the run even if Calibration is disabled or this
// is the Key Viewer build. Read the preset after the renderer supplies its offset.
[HarmonyPatch(typeof(scrConductor), "get_calibration_i")]
internal static class ReplayCalibration {
    private static void Postfix(ref float __result) {
        if(ReplaySession.Active) __result = ReplaySession.CalibrationSeconds(__result);
    }
}
