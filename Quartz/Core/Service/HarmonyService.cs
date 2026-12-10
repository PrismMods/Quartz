using System;
using HarmonyLib;
using Quartz.Compat.Interface;
namespace Quartz.Core.Service;
public sealed class HarmonyService : IRuntimeService, IRuntimeTick {
    public HarmonyLib.Harmony Harmony { get; private set; }
    private bool patchesApplied;
    public void Initialize() => Harmony = new HarmonyLib.Harmony(Info.Name);
    public void Tick() {
        if(patchesApplied) return;
        patchesApplied = true;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        PatchAllResilient();
        MainCore.Log.Msg($"[Harmony] applied patches (deferred to first tick) in {sw.ElapsedMilliseconds} ms");
    }
    private void PatchAllResilient() {
        foreach(Type type in Quartz.Features.FeatureService.UnownedPatchClasses()) {
            try {
                Harmony.CreateClassProcessor(type).Patch();
            } catch(Exception e) {
                MainCore.Log.Wrn($"[Harmony] skipped patch class {type.FullName}: {e.Message}");
            }
        }
    }
    // Harmony's CreateClassProcessor only patches types with [HarmonyPatch] on the type itself;
    // scanning methods forces Mono to resolve signatures referencing lazily-loaded bundles (ImageSharp, Jint).
    internal static bool IsPatchClass(Type type) => Attribute.IsDefined(type, typeof(HarmonyPatch), true);
    public void Dispose() {
        Quartz.Compat.HarmonyCompat.UnpatchOwn(Harmony);
        Harmony = null;
    }
}
