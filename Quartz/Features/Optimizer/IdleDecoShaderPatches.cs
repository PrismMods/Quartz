using System.Runtime.CompilerServices;
using HarmonyLib;
using Quartz.Core;
using UnityEngine;
namespace Quartz.Features.Optimizer;
public static class IdleDecoShaderPatches {
    private static readonly ConditionalWeakTable<scrVisualDecoration, DecoShaderState> States = [];
    private static readonly AccessTools.FieldRef<scrVisualDecoration, MaskingType> MaskingTypeRef = BindValue<MaskingType>("maskingType");
    private static readonly AccessTools.FieldRef<scrVisualDecoration, bool> MeshEnabledRef = BindValue<bool>("meshRendererEnabled");
    private static readonly bool FieldsReady = MaskingTypeRef != null && MeshEnabledRef != null;
    private static AccessTools.FieldRef<scrVisualDecoration, T> BindValue<T>(string name) where T : struct {
        try {
            return AccessTools.FieldRefAccess<scrVisualDecoration, T>(name);
        } catch(Exception e) {
            Diag.Ignore(e);
            return null;
        }
    }
    private static bool HasActiveFilter(MonoBehaviour[] cfp) {
        if(cfp == null) return false;
        for(int i = 0; i < cfp.Length; i++) {
            MonoBehaviour filter = cfp[i];
            if(filter != null && filter.enabled) return true;
        }
        return false;
    }
    [HarmonyPatch(typeof(scrVisualDecoration), nameof(scrVisualDecoration.UpdateShader))]
    private static class UpdateShaderPatch {
        private static bool Prepare() =>
            AccessTools.Method(typeof(scrVisualDecoration), nameof(scrVisualDecoration.UpdateShader)) != null
            && AccessTools.Field(typeof(scrVisualDecoration), "spriteRenderer") != null
            && AccessTools.Field(typeof(scrVisualDecoration), "meshRenderer") != null
            && AccessTools.Field(typeof(scrDecoration), "cfpCache") != null
            && FieldsReady;
        private static bool Prefix(scrVisualDecoration __instance, bool disable, out DecoShaderState __state) {
            __state = null;
            if(!Optimizer.SkipIdleDecoShadersActive || __instance == null || !FieldsReady) return true;
            bool editing;
            try { editing = ADOBase.isEditingLevel; } catch(Exception e) { Diag.Ignore(e); return true; }
            if(editing) return true;
            DecoShaderState state = States.GetValue(__instance, static _ => new DecoShaderState());
            __state = state;
            MaskingType masking = MaskingTypeRef(__instance);
            bool meshEnabled = MeshEnabledRef(__instance);
            if(disable || masking == MaskingType.Mask) {
                if(!meshEnabled) return false;
                state.Invalidate();
                return true;
            }
            if(masking != MaskingType.None || HasActiveFilter(__instance.cfpCache)) {
                state.MarkShaderActive();
                return true;
            }
            if(state.HadShader) return true;
            SpriteRenderer sr = __instance.spriteRenderer;
            MeshRenderer mr = __instance.meshRenderer;
            if(sr == null || mr == null) return true;
            Sprite sprite = sr.sprite;
            if(sprite == null) {
                if(!meshEnabled) return false;
                state.Invalidate();
                return true;
            }
            if(!__instance.GetVisible()) {
                if(!meshEnabled && !sr.enabled && state.MatchesInvisible()) return false;
                return true;
            }
            if(state.Primed && meshEnabled && !mr.isVisible) return false;
            Color c = __instance.color;
            if(meshEnabled
            && !sr.enabled
            && state.MatchesVisible(sprite, mr.sharedMaterial, c.r, c.g, c.b, c.a, __instance.opacity, __instance.repeatX, __instance.repeatY))
                return false;
            return true;
        }
        private static void Postfix(scrVisualDecoration __instance, bool __runOriginal, bool disable, DecoShaderState __state) {
            if(!__runOriginal || __state == null || __instance == null || !FieldsReady) return;
            if(disable) {
                __state.Invalidate();
                return;
            }
            MaskingType masking = MaskingTypeRef(__instance);
            if(masking != MaskingType.None || HasActiveFilter(__instance.cfpCache)) {
                __state.MarkShaderActive();
                return;
            }
            SpriteRenderer sr = __instance.spriteRenderer;
            MeshRenderer mr = __instance.meshRenderer;
            if(sr == null || mr == null) return;
            Sprite sprite = sr.sprite;
            if(sprite == null) {
                __state.Invalidate();
                return;
            }
            bool meshEnabled = MeshEnabledRef(__instance);
            if(!__instance.GetVisible()) {
                if(!meshEnabled && !sr.enabled) __state.RecordInvisible();
                else __state.Invalidate();
                return;
            }
            if(!meshEnabled || sr.enabled) {
                __state.Invalidate();
                return;
            }
            Material mat = mr.sharedMaterial;
            if(mat != null && mat.mainTexture is RenderTexture) {
                __state.MarkShaderActive();
                return;
            }
            if(!mr.isVisible) return;
            Color c = __instance.color;
            __state.RecordVisible(sprite, mat, c.r, c.g, c.b, c.a, __instance.opacity, __instance.repeatX, __instance.repeatY);
        }
    }
}
