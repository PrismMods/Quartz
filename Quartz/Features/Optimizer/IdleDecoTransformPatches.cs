using System.Runtime.CompilerServices;
using HarmonyLib;
using Quartz.Core;
using UnityEngine;
namespace Quartz.Features.Optimizer;
public static class IdleDecoTransformPatches {
    private static readonly ConditionalWeakTable<scrDecoration, DecoTransformState> States = [];
    internal static void Invalidate(scrDecoration deco) {
        if(deco != null && States.TryGetValue(deco, out DecoTransformState state)) state.Invalidate();
    }
    private static bool TryReadCamInputs(
        scrDecoration deco,
        scrParallax parallax,
        out float camX,
        out float camY,
        out float camRotZ,
        out float camOrtho,
        out float camZoom) {
        camX = 0f;
        camY = 0f;
        camRotZ = 0f;
        camOrtho = 0f;
        camZoom = 0f;
        bool needCamPos = parallax.multiplier_x != 0f || parallax.multiplier_y != 0f;
        bool needCamRot = deco.lockRotation;
        bool needCamScale = deco.lockScale;
        if(!needCamPos && !needCamRot && !needCamScale) return true;
        scrController controller = ADOBase.controller;
        if(controller == null || controller.camy == null) return false;
        scrCamera cam = controller.camy;
        if(needCamPos) {
            Transform camTrans = parallax.cameraTransform != null ? parallax.cameraTransform : cam.transform;
            if(camTrans == null) return false;
            Vector3 pos = camTrans.position;
            if(parallax.multiplier_x != 0f) camX = pos.x;
            if(parallax.multiplier_y != 0f) camY = pos.y;
        }
        if(needCamRot) camRotZ = cam.transform.rotation.eulerAngles.z;
        if(needCamScale) {
            if(cam.camobj == null || ADOBase.customLevel == null || ADOBase.customLevel.levelData == null) return false;
            camOrtho = cam.camobj.orthographicSize;
            camZoom = ADOBase.customLevel.levelData.camZoom;
        }
        return true;
    }
    private static bool CanCache(scrDecoration deco, out scrParallax parallax) {
        parallax = null;
        if(deco == null || deco.stickToFloor || deco.followPlanet != null) return false;
        parallax = deco.parallax;
        if(parallax == null || parallax.clampToScreen || parallax.dontAlterX || parallax.dontAlterY) return false;
        return true;
    }
    [HarmonyPatch(typeof(scrDecoration), nameof(scrDecoration.UpdatePosition))]
    private static class UpdatePositionPatch {
        private static bool Prepare() =>
            AccessTools.Method(typeof(scrDecoration), nameof(scrDecoration.UpdatePosition)) != null
            && AccessTools.Field(typeof(scrDecoration), "pivotPosVec") != null
            && AccessTools.Field(typeof(scrDecoration), "parallaxOffset") != null
            && AccessTools.Field(typeof(scrDecoration), "startRot") != null
            && AccessTools.Field(typeof(scrDecoration), "rotAngle") != null
            && AccessTools.Field(typeof(scrDecoration), "scaleVec") != null
            && AccessTools.Field(typeof(scrDecoration), "scaleMultiplier") != null
            && AccessTools.Field(typeof(scrDecoration), "textureScaleMultiplier") != null
            && AccessTools.Field(typeof(scrDecoration), "lockRotation") != null
            && AccessTools.Field(typeof(scrDecoration), "lockScale") != null
            && AccessTools.Field(typeof(scrDecoration), "followPlanet") != null
            && AccessTools.Field(typeof(scrDecoration), "stickToFloor") != null
            && AccessTools.Field(typeof(scrDecoration), "parallax") != null;
        private static bool Prefix(scrDecoration __instance, out DecoTransformState __state) {
            __state = null;
            if(!Optimizer.SkipIdleDecoTransformsActive || !CanCache(__instance, out scrParallax parallax)) return true;
            bool editing;
            try { editing = ADOBase.isEditingLevel; } catch(Exception e) { Diag.Ignore(e); return true; }
            if(editing) return true;
            if(!TryReadCamInputs(__instance, parallax, out float camX, out float camY, out float camRotZ, out float camOrtho, out float camZoom))
                return true;
            DecoTransformState state = States.GetValue(__instance, static _ => new DecoTransformState());
            __state = state;
            Vector2 pivot = __instance.pivotPosVec;
            Vector2 pOff = __instance.parallaxOffset;
            Vector2 scale = __instance.scaleVec;
            Vector2 texScale = __instance.textureScaleMultiplier;
            if(state.Matches(
                pivot.x, pivot.y,
                pOff.x, pOff.y,
                parallax.multiplier_x, parallax.multiplier_y,
                __instance.startRot, __instance.rotAngle,
                scale.x, scale.y, __instance.scaleMultiplier, texScale.x, texScale.y,
                __instance.lockRotation, __instance.lockScale,
                camX, camY, camRotZ, camOrtho, camZoom))
                return false;
            return true;
        }
        private static void Postfix(scrDecoration __instance, bool __runOriginal, DecoTransformState __state) {
            if(!__runOriginal || __state == null || !CanCache(__instance, out scrParallax parallax)) return;
            if(!TryReadCamInputs(__instance, parallax, out float camX, out float camY, out float camRotZ, out float camOrtho, out float camZoom)) {
                __state.Invalidate();
                return;
            }
            Vector2 pivot = __instance.pivotPosVec;
            Vector2 pOff = __instance.parallaxOffset;
            Vector2 scale = __instance.scaleVec;
            Vector2 texScale = __instance.textureScaleMultiplier;
            __state.Record(
                pivot.x, pivot.y,
                pOff.x, pOff.y,
                parallax.multiplier_x, parallax.multiplier_y,
                __instance.startRot, __instance.rotAngle,
                scale.x, scale.y, __instance.scaleMultiplier, texScale.x, texScale.y,
                __instance.lockRotation, __instance.lockScale,
                camX, camY, camRotZ, camOrtho, camZoom);
        }
    }
    [HarmonyPatch(typeof(scrDecoration), nameof(scrDecoration.Setup))]
    private static class SetupInvalidatePatch {
        private static bool Prepare() => AccessTools.Method(typeof(scrDecoration), nameof(scrDecoration.Setup)) != null;
        private static void Postfix(scrDecoration __instance) => Invalidate(__instance);
    }
    [HarmonyPatch(typeof(scrDecoration), nameof(scrDecoration.SetPlacementType))]
    private static class PlacementInvalidatePatch {
        private static bool Prepare() => AccessTools.Method(typeof(scrDecoration), nameof(scrDecoration.SetPlacementType)) != null;
        private static void Postfix(scrDecoration __instance) => Invalidate(__instance);
    }
    [HarmonyPatch(typeof(scrObjectDecoration), nameof(scrObjectDecoration.SetFloorAngle))]
    private static class ObjectAngleInvalidatePatch {
        private static bool Prepare() => AccessTools.Method(typeof(scrObjectDecoration), nameof(scrObjectDecoration.SetFloorAngle)) != null;
        private static void Postfix(scrObjectDecoration __instance) => Invalidate(__instance);
    }
    [HarmonyPatch(typeof(scrObjectDecoration), nameof(scrObjectDecoration.SetType))]
    private static class ObjectTypeInvalidatePatch {
        private static bool Prepare() => AccessTools.Method(typeof(scrObjectDecoration), nameof(scrObjectDecoration.SetType)) != null;
        private static void Postfix(scrObjectDecoration __instance) => Invalidate(__instance);
    }
}
