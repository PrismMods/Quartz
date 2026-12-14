using HarmonyLib;
using Quartz.Core;
using UnityEngine;
namespace Quartz.Features.Optimizer;
public static class FloorMeshCachePatches {
    private readonly struct Entry(string key, FloorMesh.MeshCache cache) {
        public readonly string Key = key;
        public readonly FloorMesh.MeshCache Cache = cache;
    }
    private static readonly Dictionary<FloorMeshKey, Entry> StructCache = [];
    private static readonly AccessTools.FieldRef<FloorMesh, float> Angle0Ref = BindValue<float>("angle0");
    private static readonly AccessTools.FieldRef<FloorMesh, float> Angle1Ref = BindValue<float>("angle1");
    private static readonly AccessTools.FieldRef<FloorMesh, float> WidthRef = BindValue<float>("width");
    private static readonly AccessTools.FieldRef<FloorMesh, float> LengthRef = BindValue<float>("length");
    private static readonly AccessTools.FieldRef<FloorMesh, int> CurvatureRef = BindValue<int>("curvaturePoints");
    private static readonly AccessTools.FieldRef<FloorMesh, bool> IsSpriteRef = BindValue<bool>("isSprite");
    private static readonly AccessTools.FieldRef<FloorMesh, MeshFilter> MeshFilterRef = BindClass<MeshFilter>("meshFilter");
    private static readonly bool FieldsReady =
        Angle0Ref != null
        && Angle1Ref != null
        && WidthRef != null
        && LengthRef != null
        && CurvatureRef != null
        && IsSpriteRef != null
        && MeshFilterRef != null;
    private static AccessTools.FieldRef<FloorMesh, T> BindValue<T>(string name) where T : struct {
        try {
            return AccessTools.FieldRefAccess<FloorMesh, T>(name);
        } catch(Exception e) {
            Diag.Ignore(e);
            return null;
        }
    }
    private static AccessTools.FieldRef<FloorMesh, T> BindClass<T>(string name) where T : class {
        try {
            return AccessTools.FieldRefAccess<FloorMesh, T>(name);
        } catch(Exception e) {
            Diag.Ignore(e);
            return null;
        }
    }
    internal static void Clear() => StructCache.Clear();
    [HarmonyPatch(typeof(FloorMesh), nameof(FloorMesh.UpdateMesh))]
    private static class UpdateMeshPatch {
        private static bool Prepare() =>
            AccessTools.Method(typeof(FloorMesh), nameof(FloorMesh.UpdateMesh)) != null
            && AccessTools.Field(typeof(FloorMesh), "cache") != null
            && AccessTools.Field(typeof(FloorMesh), "cacheKey") != null
            && FieldsReady;
        private static bool Prefix(FloorMesh __instance, out FloorMeshKey __state) {
            __state = default;
            if(!Optimizer.CacheFloorMeshKeysActive || __instance == null || !FieldsReady) return true;
            Dictionary<string, FloorMesh.MeshCache> vanillaCache = FloorMesh.cache;
            if(vanillaCache == null) return true;
            if(vanillaCache.Count < StructCache.Count) StructCache.Clear();
            FloorMeshKey key = new(
                IsSpriteRef(__instance),
                Angle0Ref(__instance),
                Angle1Ref(__instance),
                WidthRef(__instance),
                LengthRef(__instance),
                CurvatureRef(__instance));
            __state = key;
            if(!StructCache.TryGetValue(key, out Entry entry) || entry.Cache == null || entry.Cache.mesh == null) return true;
            MeshFilter filter = MeshFilterRef(__instance);
            if(filter == null) return true;
            __instance.cacheKey = entry.Key;
            if(!ReferenceEquals(filter.sharedMesh, entry.Cache.mesh)) filter.sharedMesh = entry.Cache.mesh;
            return false;
        }
        private static void Postfix(FloorMesh __instance, bool __runOriginal, FloorMeshKey __state) {
            if(!__runOriginal || !Optimizer.CacheFloorMeshKeysActive || __instance == null) return;
            string key = __instance.cacheKey;
            if(key == null || FloorMesh.cache == null) return;
            if(FloorMesh.cache.TryGetValue(key, out FloorMesh.MeshCache cached) && cached != null && cached.mesh != null)
                StructCache[__state] = new Entry(key, cached);
        }
    }
}
