using System.Runtime.CompilerServices;
using HarmonyLib;
using Quartz.Core;
using UnityEngine;
namespace Quartz.Features.Optimizer;
public static class HoldRendererPatches {
    private static readonly ConditionalWeakTable<scrHoldRenderer, HoldRenderState> States = [];
    private static readonly AccessTools.FieldRef<scrHoldRenderer, scrFloor> HeadRef = Bind("headFloor");
    private static readonly AccessTools.FieldRef<scrHoldRenderer, scrFloor> TailRef = Bind("tailFloor");
    private static int epoch;
    private static AccessTools.FieldRef<scrHoldRenderer, scrFloor> Bind(string name) {
        try {
            return AccessTools.FieldRefAccess<scrHoldRenderer, scrFloor>(name);
        } catch(Exception e) {
            Diag.Ignore(e);
            return null;
        }
    }
    internal static void Reset() => epoch++;
    private static void Invalidate(scrHoldRenderer hold) {
        if(hold != null && States.TryGetValue(hold, out HoldRenderState state)) state.Invalidate();
    }
    private static float ScaleX(scrFloor floor) {
        FloorRenderer r = floor.floorRenderer;
        return r == null ? float.NaN : r.transform.localScale.x;
    }
    private static bool TryRead(scrHoldRenderer hold, out HoldRenderInputs inputs) {
        inputs = default;
        if(hold.unfilling || hold.hit) return false;
        scrFloor start = hold.startFloor;
        if(start == null || hold.m_mesh == null || hold.m_meshRenderer == null) return false;
        scrFloor head = HeadRef(hold);
        scrFloor tail = TailRef(hold);
        if(head == null || tail == null) return false;
        scrController controller = scrController.instance;
        if(controller == null) return false;
        scrFloor next = start.nextfloor;
        Vector3 startPos = start.transform.position;
        Vector3 headPos = head.transform.position;
        Vector3 tailPos = tail.transform.position;
        Color touch = hold.touchColor;
        float tailOpacity;
        if(!tail.freeroam) tailOpacity = tail.opacity;
        else if(tail.freeroamFloors != null && tail.freeroamFloors.Count > 0 && tail.freeroamFloors[0] != null) tailOpacity = tail.freeroamFloors[0].opacity;
        else return false;
        inputs.Head = head;
        inputs.Tail = tail;
        inputs.Next = next;
        inputs.StartExtend = start.extendAnim;
        inputs.NextExtend = next != null ? next.extendAnim : float.NegativeInfinity;
        inputs.TileSize = controller.tileSize;
        inputs.StartX = startPos.x;
        inputs.StartY = startPos.y;
        inputs.StartZ = startPos.z;
        inputs.HeadX = headPos.x;
        inputs.HeadY = headPos.y;
        inputs.HeadZ = headPos.z;
        inputs.TailX = tailPos.x;
        inputs.TailY = tailPos.y;
        inputs.TailZ = tailPos.z;
        inputs.StartRadius = start.radiusScale;
        inputs.TailRadius = tail.radiusScale;
        inputs.HeadScale = ScaleX(head);
        inputs.TailScale = ScaleX(tail);
        inputs.ExitAngle = start.exitangle;
        inputs.TouchR = touch.r;
        inputs.TouchG = touch.g;
        inputs.TouchB = touch.b;
        inputs.TouchA = touch.a;
        inputs.CompletionEased = start.holdCompletionEased;
        inputs.Completion = start.holdCompletion;
        inputs.HeadOpacity = head.opacity;
        inputs.TailOpacity = tailOpacity;
        inputs.HoldOpacity = start.holdOpacity;
        inputs.ShowTiming = start.showHoldTiming;
        inputs.RendererEnabled = hold.m_meshRenderer.enabled;
        return true;
    }
    private static bool Ready() =>
        HeadRef != null
        && TailRef != null
        && AccessTools.Method(typeof(scrHoldRenderer), "Update") != null
        && AccessTools.Method(typeof(scrHoldRenderer), nameof(scrHoldRenderer.UpdateMesh)) != null
        && AccessTools.Method(typeof(scrHoldRenderer), nameof(scrHoldRenderer.UpdateColor), [typeof(Color), typeof(float)]) != null
        && AccessTools.Field(typeof(scrHoldRenderer), nameof(scrHoldRenderer.unfilling)) != null
        && AccessTools.Field(typeof(scrHoldRenderer), nameof(scrHoldRenderer.hit)) != null
        && AccessTools.Field(typeof(scrHoldRenderer), nameof(scrHoldRenderer.touchColor)) != null
        && AccessTools.Field(typeof(scrFloor), nameof(scrFloor.extendAnim)) != null
        && AccessTools.Field(typeof(scrFloor), nameof(scrFloor.holdOpacity)) != null
        && AccessTools.Field(typeof(scrFloor), nameof(scrFloor.holdCompletion)) != null
        && AccessTools.Field(typeof(scrFloor), nameof(scrFloor.holdCompletionEased)) != null
        && AccessTools.Field(typeof(scrFloor), nameof(scrFloor.showHoldTiming)) != null
        && AccessTools.Field(typeof(scrFloor), nameof(scrFloor.freeroamFloors)) != null
        && AccessTools.Field(typeof(scrFloor), nameof(scrFloor.radiusScale)) != null;
    [HarmonyPatch(typeof(scrHoldRenderer), "Update")]
    private static class UpdatePatch {
        private static bool Prepare() => Ready();
        private static bool Prefix(scrHoldRenderer __instance, out HoldRenderState __state) {
            __state = null;
            if(!Optimizer.SkipIdleHoldRenderersActive || __instance == null) return true;
            bool editing;
            try { editing = ADOBase.isEditingLevel; } catch(Exception e) { Diag.Ignore(e); return true; }
            HoldRenderState state = States.GetValue(__instance, static _ => new HoldRenderState());
            __state = state;
            if(editing || !TryRead(__instance, out HoldRenderInputs inputs)) {
                state.Invalidate();
                return true;
            }
            return !state.Matches(inputs, epoch);
        }
        private static void Postfix(scrHoldRenderer __instance, bool __runOriginal, HoldRenderState __state) {
            if(!__runOriginal || __state == null) return;
            if(TryRead(__instance, out HoldRenderInputs inputs)) __state.Record(inputs, epoch);
            else __state.Invalidate();
        }
    }
    [HarmonyPatch(typeof(scrHoldRenderer), nameof(scrHoldRenderer.UpdateMesh))]
    private static class UpdateMeshPatch {
        private static bool Prepare() => Ready();
        private static void Prefix(scrHoldRenderer __instance) => Invalidate(__instance);
    }
    [HarmonyPatch(typeof(scrHoldRenderer), nameof(scrHoldRenderer.UpdateColor), new[] { typeof(Color), typeof(float) })]
    private static class UpdateColorPatch {
        private static bool Prepare() => Ready();
        private static void Prefix(scrHoldRenderer __instance) => Invalidate(__instance);
    }
}
