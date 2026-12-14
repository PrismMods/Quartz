using System.Reflection;
using HarmonyLib;
using Quartz.Core;
using UnityEngine;
namespace Quartz.Features.Optimizer;
public static class TransparentFloorPatches {
    private const string FloorShaderName = "ADOFAI/FloorMesh";
    private sealed class Hidden {
        public scrFloor Floor;
        public FloorRenderer Owner;
        public Renderer Renderer;
        public Material Material;
    }
    private static readonly AccessTools.FieldRef<scrFloor, float> LastOpacityRef = BindLastOpacity();
    private static readonly Action<scrFloor> RunUpdate = BindCall("Update");
    private static readonly Action<scrFloor> RunLateUpdate = BindCall("LateUpdate");
    private static readonly bool Ready = LastOpacityRef != null && RunUpdate != null && RunLateUpdate != null;
    private static readonly List<Hidden> hidden = [];
    private static int alphaId = -1;
    private static Shader floorShader;
    private static Shader otherShader;
    private static int lastPassFrame = -1;
    private static bool hooked;
    private static AccessTools.FieldRef<scrFloor, float> BindLastOpacity() {
        try {
            return AccessTools.Field(typeof(scrFloor), "opacityLastFrame") == null
                ? null
                : AccessTools.FieldRefAccess<scrFloor, float>("opacityLastFrame");
        } catch(Exception e) {
            Diag.Ignore(e);
            return null;
        }
    }
    private static Action<scrFloor> BindCall(string name) {
        try {
            MethodInfo m = AccessTools.Method(typeof(scrFloor), name, Type.EmptyTypes);
            return m == null ? null : (Action<scrFloor>)Delegate.CreateDelegate(typeof(Action<scrFloor>), m);
        } catch(Exception e) {
            Diag.Ignore(e);
            return null;
        }
    }
    internal static void Apply() {
        bool want = Optimizer.CullTransparentTilesActive && Ready;
        if(want == hooked) {
            if(!want) RestoreAll();
            return;
        }
        hooked = want;
        if(want) {
            Camera.onPreCull += OnPreCull;
            return;
        }
        Camera.onPreCull -= OnPreCull;
        RestoreAll();
    }
    internal static void Tick() {
        if(hidden.Count != 0) Pass(false);
    }
    private static void OnPreCull(Camera cam) {
        int frame = Time.frameCount;
        if(frame == lastPassFrame || hidden.Count == 0) return;
        lastPassFrame = frame;
        Pass(false);
    }
    internal static void RestoreAll() {
        if(hidden.Count != 0) Pass(true);
    }
    private static void Pass(bool all) {
        for(int i = hidden.Count - 1; i >= 0; i--) {
            Hidden h = hidden[i];
            scrFloor floor = h.Floor;
            if(floor == null || h.Renderer == null) {
                RemoveAt(i);
                continue;
            }
            if(!all
            && floor.opacity == 0f
            && ReferenceEquals(floor.floorRenderer, h.Owner)
            && ReferenceEquals(h.Owner.material, h.Material))
                continue;
            RemoveAt(i);
            Show(floor, h.Renderer);
        }
    }
    private static void RemoveAt(int i) {
        int last = hidden.Count - 1;
        hidden[i] = hidden[last];
        hidden.RemoveAt(last);
    }
    private static void Show(scrFloor floor, Renderer renderer) {
        try {
            renderer.forceRenderingOff = false;
            if(floor.enabled) return;
            floor.enabled = true;
            RunUpdate(floor);
            RunLateUpdate(floor);
        } catch(Exception e) { Diag.Ignore(e); }
    }
    private static bool IsFloorShader(Shader shader) {
        if(shader == null) return false;
        if(ReferenceEquals(shader, floorShader)) return true;
        if(ReferenceEquals(shader, otherShader)) return false;
        if(shader.name == FloorShaderName) {
            floorShader = shader;
            return true;
        }
        otherShader = shader;
        return false;
    }
    private static void TryHide(scrFloor floor) {
        if(LastOpacityRef(floor) != 0f) return;
        FloorRenderer owner = floor.floorRenderer;
        if(owner == null) return;
        Renderer renderer = owner.renderer;
        Material material = owner.material;
        if(renderer == null || material == null || renderer.forceRenderingOff) return;
        if(!IsFloorShader(material.shader)) return;
        Material[] shared = renderer.sharedMaterials;
        if(shared.Length != 1 || !ReferenceEquals(shared[0], material)) return;
        if(alphaId < 0) alphaId = Shader.PropertyToID("_Alpha");
        if(material.GetFloat(alphaId) != 0f) return;
        renderer.forceRenderingOff = true;
        hidden.Add(new Hidden { Floor = floor, Owner = owner, Renderer = renderer, Material = material });
    }
    [HarmonyPatch(typeof(scrFloor), "LateUpdate")]
    private static class LateUpdatePatch {
        private static bool Prepare() => AccessTools.Method(typeof(scrFloor), "LateUpdate") != null && Ready;
        private static void Postfix(scrFloor __instance) {
            if(!Optimizer.CullTransparentTilesActive || __instance.opacity != 0f) return;
            try { TryHide(__instance); } catch(Exception e) { Diag.Ignore(e); }
        }
    }
}
