using System.Runtime.CompilerServices;
using ADOFAI;
using HarmonyLib;
using Quartz.Core;
namespace Quartz.Features.Optimizer;
public static class DecorationLookupPatches {
    private static readonly ConditionalWeakTable<scrDecorationManager, DecorationEventIndex<LevelEvent, scrDecoration>> Indices = [];
    private static readonly Func<scrDecoration, LevelEvent> EventOf = static d => d.sourceLevelEvent;
    private static DecorationEventIndex<LevelEvent, scrDecoration> IndexFor(scrDecorationManager manager) =>
        Indices.GetValue(manager, static _ => new DecorationEventIndex<LevelEvent, scrDecoration>());
    [HarmonyPatch(typeof(scrDecorationManager), nameof(scrDecorationManager.GetDecoration), new[] { typeof(LevelEvent) })]
    private static class GetDecorationPatch {
        private static bool Prepare() =>
            AccessTools.Method(typeof(scrDecorationManager), nameof(scrDecorationManager.GetDecoration), [typeof(LevelEvent)]) != null
            && AccessTools.Field(typeof(scrDecorationManager), "allDecorations") != null;
        private static bool Prefix(LevelEvent source, ref scrDecoration __result) {
            if(!Optimizer.IndexDecorationLookupActive) return true;
            if(source == null) {
                __result = null;
                return false;
            }
            scrDecorationManager mgr = scrDecorationManager.instance;
            if(mgr == null || mgr.allDecorations == null) return true;
            __result = IndexFor(mgr).Find(mgr.allDecorations, source, EventOf);
            return false;
        }
    }
    [HarmonyPatch(typeof(scrDecorationManager), nameof(scrDecorationManager.GetDecorationIndex), new[] { typeof(LevelEvent) })]
    private static class GetDecorationIndexPatch {
        private static bool Prepare() =>
            AccessTools.Method(typeof(scrDecorationManager), nameof(scrDecorationManager.GetDecorationIndex), [typeof(LevelEvent)]) != null
            && AccessTools.Field(typeof(scrDecorationManager), "allDecorations") != null;
        private static bool Prefix(LevelEvent dec, ref int __result) {
            if(!Optimizer.IndexDecorationLookupActive) return true;
            if(dec == null) {
                __result = -1;
                return false;
            }
            scrDecorationManager mgr = scrDecorationManager.instance;
            if(mgr == null || mgr.allDecorations == null) return true;
            __result = IndexFor(mgr).FindIndex(mgr.allDecorations, dec, EventOf);
            return false;
        }
    }
    [HarmonyPatch(typeof(scrDecorationManager), nameof(scrDecorationManager.CreateDecoration))]
    private static class CreateDecorationPatch {
        private static bool Prepare() =>
            AccessTools.Method(typeof(scrDecorationManager), nameof(scrDecorationManager.CreateDecoration)) != null;
        private static void Postfix(scrDecorationManager __instance) {
            if(__instance != null && Indices.TryGetValue(__instance, out var index)) index.Invalidate();
        }
    }
    [HarmonyPatch(typeof(scrDecorationManager), nameof(scrDecorationManager.ClearDecorations))]
    private static class ClearDecorationsPatch {
        private static bool Prepare() =>
            AccessTools.Method(typeof(scrDecorationManager), nameof(scrDecorationManager.ClearDecorations)) != null;
        private static void Postfix(scrDecorationManager __instance) {
            if(__instance != null && Indices.TryGetValue(__instance, out var index)) index.Clear();
        }
    }
    [HarmonyPatch(typeof(scrDecorationManager), "UpdateBordersSizes")]
    private static class UpdateBordersSizesPatch {
        private static bool Prepare() =>
            AccessTools.Method(typeof(scrDecorationManager), "UpdateBordersSizes") != null
            && AccessTools.Field(typeof(scrDecorationManager), "hoveredDecoration") != null;
        private static bool Prefix(scrDecorationManager __instance) {
            if(!Optimizer.IndexDecorationLookupActive || __instance == null) return true;
            try {
                if(__instance.hoveredDecoration != null) return true;
                scnEditor editor = ADOBase.editor;
                if(editor == null || editor.selectedDecorations == null) return true;
                return editor.selectedDecorations.Count > 0;
            } catch(Exception e) {
                Diag.Ignore(e);
                return true;
            }
        }
    }
}
