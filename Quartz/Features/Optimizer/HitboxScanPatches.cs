using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Quartz.Core;
namespace Quartz.Features.Optimizer;
public static class HitboxScanPatches {
    private sealed class ManagerHitboxCache {
        public readonly List<scrDecoration> DecoHitboxes = [];
        public bool Dirty = true;
        public int BuiltCount = -1;
        public void Invalidate() => Dirty = true;
        public void Clear() {
            DecoHitboxes.Clear();
            Dirty = true;
            BuiltCount = -1;
        }
        public void Sync(List<scrDecoration> all) {
            int count = all.Count;
            if(!Dirty && BuiltCount == count) return;
            DecoHitboxes.Clear();
            for(int i = 0; i < count; i++) {
                scrDecoration d = all[i];
                if(d != null && d.useHitbox && d.hitboxDetectTarget == HitboxDetectTarget.Decoration)
                    DecoHitboxes.Add(d);
            }
            BuiltCount = count;
            Dirty = false;
        }
    }
    private sealed class OverlapInvoker {
        public readonly Action<object, object> Invoke;
        public readonly IList Scratch;
        public readonly Func<scrDecoration, object> GetCollider;
        public readonly Func<scrDecorationManager, IDictionary> GetColliderMap;
        public OverlapInvoker(
            Action<object, object> invoke,
            IList scratch,
            Func<scrDecoration, object> getCollider,
            Func<scrDecorationManager, IDictionary> getColliderMap) {
            Invoke = invoke;
            Scratch = scratch;
            GetCollider = getCollider;
            GetColliderMap = getColliderMap;
        }
    }
    private static readonly ConditionalWeakTable<scrDecorationManager, ManagerHitboxCache> Caches = [];
    private static readonly OverlapInvoker Overlap = BuildOverlapInvoker();
    private static OverlapInvoker BuildOverlapInvoker() {
        try {
            Type colliderType = AccessTools.TypeByName("UnityEngine.Collider2D");
            Type filterType = AccessTools.TypeByName("UnityEngine.ContactFilter2D");
            FieldInfo filterField = AccessTools.Field(typeof(scrDecoration), "hitboxContactFilter");
            FieldInfo colliderField = AccessTools.Field(typeof(scrDecoration), "activeCollider");
            FieldInfo mapField = AccessTools.Field(typeof(scrDecorationManager), "hitboxCollidersToDecorations");
            if(colliderType == null || filterType == null || filterField == null || !filterField.IsStatic || colliderField == null || mapField == null)
                return null;
            Type listType = typeof(List<>).MakeGenericType(colliderType);
            MethodInfo overlapMethod = AccessTools.Method(colliderType, "Overlap", [filterType, listType])
                ?? AccessTools.Method(colliderType, "OverlapCollider", [filterType, listType]);
            if(overlapMethod == null) return null;
            object filterValue = filterField.GetValue(null);
            if(filterValue == null) return null;
            IList scratch = Activator.CreateInstance(listType) as IList;
            if(scratch == null) return null;
            ParameterExpression colParam = Expression.Parameter(typeof(object), "col");
            ParameterExpression listParam = Expression.Parameter(typeof(object), "list");
            MethodCallExpression call = Expression.Call(
                Expression.Convert(colParam, colliderType),
                overlapMethod,
                Expression.Constant(filterValue, filterType),
                Expression.Convert(listParam, listType));
            Action<object, object> invoke = Expression.Lambda<Action<object, object>>(call, colParam, listParam).Compile();
            ParameterExpression decoParam = Expression.Parameter(typeof(scrDecoration), "deco");
            Func<scrDecoration, object> getCol = Expression.Lambda<Func<scrDecoration, object>>(
                Expression.Convert(Expression.Field(decoParam, colliderField), typeof(object)),
                decoParam).Compile();
            ParameterExpression mgrParam = Expression.Parameter(typeof(scrDecorationManager), "mgr");
            Func<scrDecorationManager, IDictionary> getMap = Expression.Lambda<Func<scrDecorationManager, IDictionary>>(
                Expression.Convert(Expression.Field(mgrParam, mapField), typeof(IDictionary)),
                mgrParam).Compile();
            return new OverlapInvoker(invoke, scratch, getCol, getMap);
        } catch(Exception e) {
            Diag.Ignore(e);
            return null;
        }
    }
    private static void InvalidateManager(scrDecorationManager mgr) {
        if(mgr != null && Caches.TryGetValue(mgr, out ManagerHitboxCache cache)) cache.Invalidate();
    }
    [HarmonyPatch(typeof(scrDecorationManager), "Update")]
    private static class ManagerUpdatePatch {
        private static bool Prepare() =>
            AccessTools.Method(typeof(scrDecorationManager), "Update") != null
            && AccessTools.Method(typeof(scrDecoration), nameof(scrDecoration.CheckHitboxHit)) != null
            && AccessTools.Field(typeof(scrDecorationManager), "allDecorations") != null
            && AccessTools.Field(typeof(scrDecoration), "hitboxDetectTarget") != null
            && AccessTools.Field(typeof(scrCamera), "lockCustomFrameUpdate") != null;
        private static bool Prefix(scrDecorationManager __instance) {
            if(!Optimizer.SkipEmptyHitboxChecksActive || __instance == null) return true;
            List<scrDecoration> all = __instance.allDecorations;
            if(all == null) return true;
            bool editing;
            try { editing = ADOBase.isEditingLevel; } catch(Exception e) { Diag.Ignore(e); return true; }
            if(!editing) {
                ManagerHitboxCache cache = Caches.GetValue(__instance, static _ => new ManagerHitboxCache());
                cache.Sync(all);
                List<scrDecoration> active = cache.DecoHitboxes;
                int count = active.Count;
                for(int i = 0; i < count; i++) {
                    scrDecoration deco = active[i];
                    if(deco != null) deco.CheckHitboxHit();
                }
            }
            scrCamera cam = scrCamera.instance;
            if(cam != null) cam.lockCustomFrameUpdate = true;
            return false;
        }
    }
    [HarmonyPatch(typeof(scrDecoration), nameof(scrDecoration.CheckHitboxHit))]
    private static class CheckHitboxHitPatch {
        private static bool Prepare() =>
            AccessTools.Method(typeof(scrDecoration), nameof(scrDecoration.CheckHitboxHit)) != null
            && AccessTools.Method(typeof(scrDecoration), nameof(scrDecoration.HitboxTriggerAction)) != null
            && AccessTools.Field(typeof(scrDecoration), "hitboxDecoTags") != null
            && AccessTools.Field(typeof(scrDecoration), "tags") != null
            && Overlap != null;
        private static bool Prefix(scrDecoration __instance) {
            if(!Optimizer.SkipEmptyHitboxChecksActive || __instance == null || Overlap == null) return true;
            if(!__instance.useHitbox || __instance.hitboxDetectTarget != HitboxDetectTarget.Decoration) return false;
            object col = Overlap.GetCollider(__instance);
            scrDecorationManager mgr = __instance.manager;
            if(col == null || mgr == null) return true;
            IDictionary map = Overlap.GetColliderMap(mgr);
            if(map == null) return true;
            IList scratch = Overlap.Scratch;
            scratch.Clear();
            try {
                Overlap.Invoke(col, scratch);
                HashSet<string> expected = __instance.hitboxDecoTags;
                int count = scratch.Count;
                for(int i = 0; i < count; i++) {
                    object hit = scratch[i];
                    if(hit == null || !map.Contains(hit)) continue;
                    if(map[hit] is scrDecoration deco && deco != null && DecoTagMatcher.SharesAnyTag(expected, deco.tags))
                        __instance.HitboxTriggerAction();
                }
            } finally {
                scratch.Clear();
            }
            return false;
        }
    }
    [HarmonyPatch(typeof(scrDecorationManager), nameof(scrDecorationManager.CreateDecoration))]
    private static class CreateInvalidatePatch {
        private static bool Prepare() => AccessTools.Method(typeof(scrDecorationManager), nameof(scrDecorationManager.CreateDecoration)) != null;
        private static void Postfix(scrDecorationManager __instance) => InvalidateManager(__instance);
    }
    [HarmonyPatch(typeof(scrDecorationManager), nameof(scrDecorationManager.ClearDecorations))]
    private static class ClearInvalidatePatch {
        private static bool Prepare() => AccessTools.Method(typeof(scrDecorationManager), nameof(scrDecorationManager.ClearDecorations)) != null;
        private static void Postfix(scrDecorationManager __instance) {
            if(__instance != null && Caches.TryGetValue(__instance, out ManagerHitboxCache cache)) cache.Clear();
        }
    }
    [HarmonyPatch(typeof(scrDecorationManager), nameof(scrDecorationManager.ResetDecorations))]
    private static class ResetInvalidatePatch {
        private static bool Prepare() => AccessTools.Method(typeof(scrDecorationManager), nameof(scrDecorationManager.ResetDecorations)) != null;
        private static void Postfix(scrDecorationManager __instance) => InvalidateManager(__instance);
    }
    [HarmonyPatch(typeof(scrDecoration), nameof(scrDecoration.Setup))]
    private static class SetupInvalidatePatch {
        private static bool Prepare() => AccessTools.Method(typeof(scrDecoration), nameof(scrDecoration.Setup)) != null;
        private static void Postfix(scrDecoration __instance) {
            if(__instance != null) InvalidateManager(__instance.manager);
        }
    }
    [HarmonyPatch(typeof(scrVisualDecoration), nameof(scrVisualDecoration.UpdateHitbox))]
    private static class UpdateHitboxInvalidatePatch {
        private static bool Prepare() => AccessTools.Method(typeof(scrVisualDecoration), nameof(scrVisualDecoration.UpdateHitbox)) != null;
        private static void Postfix(scrVisualDecoration __instance) {
            if(__instance != null) InvalidateManager(__instance.manager);
        }
    }
}
