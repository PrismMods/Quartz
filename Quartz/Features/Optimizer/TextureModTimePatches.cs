using System.Runtime.CompilerServices;
using ADOFAI;
using HarmonyLib;
using Quartz.Core;
namespace Quartz.Features.Optimizer;
public static class TextureModTimePatches {
    private sealed class ManagerState {
        public readonly VerifiedKeyCache Sprites = new();
        public readonly VerifiedKeyCache Textures = new();
        public void Clear() {
            Sprites.Clear();
            Textures.Clear();
        }
    }
    private static readonly ConditionalWeakTable<TextureManager, ManagerState> States = [];
    internal static void ClearFor(TextureManager manager) {
        if(manager != null && States.TryGetValue(manager, out ManagerState state)) state.Clear();
    }
    [HarmonyPatch(typeof(TextureManager), nameof(TextureManager.GetOrAddSprite))]
    private static class GetOrAddSpritePatch {
        private static bool Prepare() =>
            AccessTools.Method(typeof(TextureManager), nameof(TextureManager.GetOrAddSprite)) != null
            && AccessTools.Field(typeof(TextureManager), "customSprites") != null;
        private static bool Prefix(TextureManager __instance, string key, ref LoadResult status, ref TextureManager.CustomSprite __result) {
            if(!Optimizer.CacheTextureModTimesActive || __instance == null || string.IsNullOrEmpty(key)) return true;
            if(!States.TryGetValue(__instance, out ManagerState state) || !state.Sprites.Contains(key)) return true;
            Dictionary<string, TextureManager.CustomSprite> map = __instance.customSprites;
            if(map == null || !map.TryGetValue(key, out TextureManager.CustomSprite existing)
            || existing == null || existing.texture == null || existing.sprite == null)
                return true;
            existing.inUse = true;
            status = LoadResult.Successful;
            __result = existing;
            return false;
        }
        private static void Postfix(TextureManager __instance, bool __runOriginal, string key, LoadResult status, TextureManager.CustomSprite __result) {
            if(!__runOriginal || !Optimizer.CacheTextureModTimesActive || __instance == null || string.IsNullOrEmpty(key)) return;
            if(status != LoadResult.Successful || __result == null || __result.texture == null || __result.sprite == null) return;
            States.GetValue(__instance, static _ => new ManagerState()).Sprites.Mark(key);
        }
    }
    [HarmonyPatch(typeof(TextureManager), nameof(TextureManager.AddTexture))]
    private static class AddTexturePatch {
        private static bool Prepare() =>
            AccessTools.Method(typeof(TextureManager), nameof(TextureManager.AddTexture)) != null
            && AccessTools.Field(typeof(TextureManager), "customTextures") != null;
        private static bool Prefix(TextureManager __instance, string key, ref LoadResult status, ref TextureManager.CustomTexture __result) {
            if(!Optimizer.CacheTextureModTimesActive || __instance == null || string.IsNullOrEmpty(key)) return true;
            if(!States.TryGetValue(__instance, out ManagerState state) || !state.Textures.Contains(key)) return true;
            Dictionary<string, TextureManager.CustomTexture> map = __instance.customTextures;
            if(map == null || !map.TryGetValue(key, out TextureManager.CustomTexture existing)
            || existing == null || existing.texture == null)
                return true;
            existing.inUse = true;
            status = LoadResult.Successful;
            __result = existing;
            return false;
        }
        private static void Postfix(TextureManager __instance, bool __runOriginal, string key, LoadResult status, TextureManager.CustomTexture __result) {
            if(!__runOriginal || !Optimizer.CacheTextureModTimesActive || __instance == null || string.IsNullOrEmpty(key)) return;
            if(status != LoadResult.Successful || __result == null || __result.texture == null) return;
            States.GetValue(__instance, static _ => new ManagerState()).Textures.Mark(key);
        }
    }
    [HarmonyPatch(typeof(scnGame), nameof(scnGame.ReloadAssets))]
    private static class ReloadAssetsPatch {
        private static bool Prepare() =>
            AccessTools.Method(typeof(scnGame), nameof(scnGame.ReloadAssets)) != null;
        private static void Prefix(scnGame __instance) {
            try {
                if(__instance != null) ClearFor(__instance.imgHolder);
            } catch(Exception e) { Diag.Ignore(e); }
        }
    }
}
