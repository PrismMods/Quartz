using HarmonyLib;
using Quartz.Core;
using UnityEngine;
namespace Quartz.Features.Optimizer;
public static class PauseCameraPatches {
    private const string RenderMethod = "UpdatePausePlanetRender";
    private static readonly AccessTools.FieldRef<scrCamera, Camera> PauseCamRef = BindCamera();
    private static Camera seen;
    private static Camera parked;
    private static int lastUsedFrame = int.MinValue;
    private static AccessTools.FieldRef<scrCamera, Camera> BindCamera() {
        try {
            return AccessTools.Field(typeof(scrCamera), "PausePlanetsCam") == null
                ? null
                : AccessTools.FieldRefAccess<scrCamera, Camera>("PausePlanetsCam");
        } catch(Exception e) {
            Diag.Ignore(e);
            return null;
        }
    }
    internal static void Tick() {
        if(parked != null) return;
        if(!Optimizer.IdlePauseCameraActive || PauseCamRef == null) return;
        if(Time.frameCount - lastUsedFrame <= 1) return;
        Camera cam = seen;
        if(cam == null || !cam.enabled || !cam.gameObject.activeInHierarchy) return;
        cam.enabled = false;
        parked = cam;
    }
    internal static void Release() {
        Camera cam = parked;
        parked = null;
        if(cam == null) return;
        try { cam.enabled = true; } catch(Exception e) { Diag.Ignore(e); }
    }
    private static Camera CurrentCamera() {
        try {
            scrCamera host = scrCamera.instance;
            return host == null ? null : PauseCamRef(host);
        } catch(Exception e) {
            Diag.Ignore(e);
            return null;
        }
    }
    [HarmonyPatch(typeof(PauseMenu), RenderMethod)]
    private static class UpdatePausePlanetRenderPatch {
        private static bool Prepare() => AccessTools.Method(typeof(PauseMenu), RenderMethod) != null && PauseCamRef != null;
        private static void Prefix() {
            lastUsedFrame = Time.frameCount;
            Release();
            seen = CurrentCamera();
        }
    }
}
