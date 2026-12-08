using System;
using System.Reflection;
using HarmonyLib;
using Quartz.Compat.Interface;
namespace Quartz.Core.Service;
public sealed class HarmonyService : IRuntimeService, IRuntimeTick {
    private const BindingFlags DeclaredAll = BindingFlags.DeclaredOnly | BindingFlags.Instance
        | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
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
    internal static bool IsPatchClass(Type type) {
        if(Attribute.IsDefined(type, typeof(HarmonyPatch), true)) return true;
        MethodInfo[] methods = type.GetMethods(DeclaredAll);
        for(int i = 0; i < methods.Length; i++)
            if(Attribute.IsDefined(methods[i], typeof(HarmonyPatch), true)) return true;
        return false;
    }
    public void Dispose() {
        Quartz.Compat.HarmonyCompat.UnpatchOwn(Harmony);
        Harmony = null;
    }
}
