using System.Reflection;
using System.Reflection.Emit;
using ADOFAI;
using HarmonyLib;
using Quartz.Core;
using Quartz.Features.Replay;
using UnityEngine;
namespace Quartz.Features.KeyLimiter;
internal static class EnumToStringPatch {
    // All Assembly-CSharp call sites that stringify LevelEventType via Enum.ToString() or string.Format boxing
    // (editor UI, chart serialization, favorites) instead of GCS.levelEventTypeString. None run during gameplay.
    private static readonly (string TypeName, string MethodName)[] TargetSpecs = [
        ("ADOFAI.LevelEvent", "Encode"),
        ("ADOFAI.LevelEvent", "ToString"),
        ("scnEditor", "RemoveEventAtSelected"),
        ("Persistence", "SetFavoriteEditorEvents"),
        ("ADOFAI.InspectorPanel", "ShowPanel"),
        ("ADOFAI.InspectorPanel", "ShowTabsForFloor"),
        ("ADOFAI.InspectorTab", "Init"),
        ("ADOFAI.LevelEventButton", "Init"),
        ("ADOFAI.LevelEventButton", "ShowAsSelected"),
        ("ADOFAI.ListItem_Event", "SetEvent"),
        ("ADOFAI.LevelEditor.Controls.PropertyControl_EventsList", "FilterSearchResults"),
    ];
    private static readonly List<MethodBase> patchedTargets = [];
    private static HarmonyLib.Harmony harmony;
    private static bool applied;
    internal static void Bind(HarmonyLib.Harmony instance) => harmony = instance;
    internal static bool Apply() {
        if(applied) return true;
        if(harmony == null) return false;
        try {
            HarmonyMethod transpiler = new(AccessTools.Method(typeof(EnumToStringPatch), nameof(Transpiler)));
            patchedTargets.Clear();
            foreach((string typeName, string methodName) in TargetSpecs) {
                Type type = AccessTools.TypeByName(typeName);
                MethodInfo method = type == null ? null : AccessTools.Method(type, methodName);
                if(method == null) continue;
                harmony.Patch(method, transpiler: transpiler);
                patchedTargets.Add(method);
            }
            if(patchedTargets.Count == 0) {
                MainCore.Log.Err("[KeyLimiter] no LevelEventType serialization targets found, chart key limiter events stay off");
                return false;
            }
            applied = true;
            return true;
        } catch(Exception e) {
            RemovePatched();
            MainCore.Log.Err($"[KeyLimiter] could not name the chart event type: {e}");
            return false;
        }
    }
    internal static void Remove() {
        if(!applied) return;
        applied = false;
        RemovePatched();
    }
    private static void RemovePatched() {
        for(int i = 0; i < patchedTargets.Count; i++) {
            try {
                harmony?.Unpatch(patchedTargets[i], HarmonyPatchType.Transpiler, harmony.Id);
            } catch(Exception e) {
                Diag.Warn(e, "unpatching the chart key limiter event name hook");
            }
        }
        patchedTargets.Clear();
    }
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
        List<CodeInstruction> code = [.. instructions];
        MethodInfo toStringHelper = AccessTools.Method(typeof(EnumToStringPatch), nameof(EventTypeToString));
        MethodInfo formatArgHelper = AccessTools.Method(typeof(EnumToStringPatch), nameof(EventTypeToFormatArg));
        for(int i = 0; i < code.Count; i++) {
            if(code[i].opcode == OpCodes.Constrained
                && Equals(code[i].operand, typeof(LevelEventType))
                && i + 1 < code.Count
                && code[i + 1].opcode == OpCodes.Callvirt
                && code[i + 1].operand is MethodInfo mi
                && mi.Name == nameof(ToString)
                && mi.GetParameters().Length == 0) {
                code[i].opcode = OpCodes.Call;
                code[i].operand = toStringHelper;
                code.RemoveAt(i + 1);
            } else if(code[i].opcode == OpCodes.Box
                && Equals(code[i].operand, typeof(LevelEventType))
                && i + 1 < code.Count
                && code[i + 1].operand is MethodInfo fmt
                && fmt.DeclaringType == typeof(string)
                && (fmt.Name == nameof(string.Format) || fmt.Name == nameof(string.Concat))) {
                code[i].opcode = OpCodes.Call;
                code[i].operand = formatArgHelper;
            }
        }
        return code;
    }
    private static string EventTypeToString(ref LevelEventType type) =>
        (int)type == ChartKeyLimiter.EventTypeId ? ChartKeyLimiter.EventName : type.ToString();
    private static object EventTypeToFormatArg(LevelEventType type) =>
        (int)type == ChartKeyLimiter.EventTypeId ? ChartKeyLimiter.EventName : type;
}
public static partial class ChartKeyLimiter {
    [HarmonyPatch(typeof(ADOStartup), nameof(ADOStartup.SetupLevelEventsInfo))]
    private static class SetupLevelEventsInfoPatch {
        private static void Postfix() => Apply();
    }
    [HarmonyPatch(typeof(scnGame), nameof(scnGame.ApplyEvent))]
    private static class ApplyEventPatch {
        private static bool Prefix(
            LevelEvent evnt,
            float bpm,
            float pitch,
            List<scrFloor> floors,
            float offset,
            int? customFloorID,
            ref ffxPlusBase __result
        ) {
            if(evnt == null || (int)evnt.eventType != EventTypeId) return true;
            if(!Registered) return false;
            try {
                int floorId = customFloorID ?? evnt.floor;
                if(floors == null || floorId < 0 || floorId >= floors.Count) return false;
                scrFloor floor = floors[floorId];
                if(floor == null) return false;
                FfxKeyLimiter effect = floor.gameObject.AddComponent<FfxKeyLimiter>();
                effect.floorID = floorId;
                effect.floors = floors;
                effect.crotchet = (float)(60.0 / ((double)bpm * pitch * floor.speed));
                effect.Decode(evnt);
                effect.SetStartTime(bpm, offset);
                effect.sourceLevelEvent = evnt;
                floor.plusEffects.Add(effect);
                __result = effect;
            } catch(Exception e) {
                MainCore.Log.Err($"[KeyLimiter] could not apply a chart key limiter event: {e}");
            }
            return false;
        }
    }
    [HarmonyPatch(typeof(scnGame), nameof(scnGame.Play), [typeof(int), typeof(bool)])]
    private static class PlayPatch {
        private static void Prefix() => ChartKeyLimiterState.Instance.Clear();
    }
    [HarmonyPatch(typeof(scrPlanet), "SwitchChosen")]
    private static class SwitchChosenPatch {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
            List<CodeInstruction> code = [.. instructions];
            MethodInfo validate = AccessTools.Method(typeof(SwitchChosenPatch), nameof(Validate));
            for(int i = 0; i < code.Count; i++) {
                if(code[i].opcode != OpCodes.Call) continue;
                if(code[i].operand is not MethodInfo called || called.ReturnType != typeof(HitMargin)
                    || !called.Name.Contains("GetHitMargin")) continue;
                code.Insert(i + 1, new CodeInstruction(OpCodes.Call, validate));
                code.Insert(i + 1, new CodeInstruction(OpCodes.Ldarg_0));
                return code;
            }
            MainCore.Log.Err("[KeyLimiter] no GetHitMargin call in scrPlanet.SwitchChosen, chart key limits will not fire");
            return code;
        }
        private static readonly System.Collections.Generic.List<AnyKeyCode> MainPressKeysBuffer = new();
        private static bool dying;
        private static HitMargin Validate(HitMargin margin, scrPlanet planet) {
            // Die under NoFail/lives calls Hit -> SwitchChosen -> here again with the same keys held
            if(dying) return margin;
            // The recorded judgement already includes the limit, and the keys held now are not the run's.
            if(ReplaySession.Active) return margin;
            try {
                if(!ChartKeyLimiterState.Instance.Active) return margin;
                if(planet == null || planet.player == null || RDC.auto) return margin;
                int playerId = planet.player.playerID;
                Quartz.Compat.Game.GameApi.MainPressKeys(MainPressKeysBuffer);
                foreach(AnyKeyCode pressed in MainPressKeysBuffer) {
                    KeyCode key = Resolve(pressed);
                    if(key == KeyCode.None) continue;
                    if(ChartKeyLimiterState.Instance.IsKeyValid(playerId, key)) continue;
                    if(!ChartKeyLimiterState.Instance.OnInvalidPress(ref margin)) continue;
                    dying = true;
                    try {
                        planet.player.Die(false, true, ChartKeyLimiterState.Instance.Message, false);
                    } finally {
                        dying = false;
                    }
                    break;
                }
            } catch(Exception e) {
                Diag.Warn(e, "checking a hit against the chart key limiter");
            }
            return margin;
        }
        private static KeyCode Resolve(AnyKeyCode pressed) {
            object value = pressed.value;
            if(value is KeyCode key) return key;
            if(value is AsyncKeyCode asyncKey)
                return KeyLimiter.HookKeyToPhysicalUnityKey(asyncKey.key, asyncKey.label);
            return KeyCode.None;
        }
    }
    [HarmonyPatch(typeof(LevelData), nameof(LevelData.Encode))]
    private static class EncodePatch {
        private static void Prefix(LevelData __instance) {
            if(!Registered || __instance?.levelSettings == null || __instance.levelEvents == null) return;
            try {
                bool used = false;
                foreach(LevelEvent evnt in __instance.levelEvents) {
                    if(evnt == null || (int)evnt.eventType != EventTypeId) continue;
                    used = true;
                    break;
                }
                if(__instance.levelSettings["requiredMods"] is not object[] mods) return;
                bool listed = Array.IndexOf(mods, RequiredModName) >= 0;
                if(listed == used) return;
                HashSet<object> updated = [.. mods];
                if(used) updated.Add(RequiredModName);
                else updated.Remove(RequiredModName);
                __instance.levelSettings["requiredMods"] = updated.ToArray();
            } catch(Exception e) {
                Diag.Warn(e, "recording the chart key limiter in the level's required mods");
            }
        }
    }
    [HarmonyPatch]
    private static class EditorEventSpritesPatch {
        private static MethodBase TargetMethod() {
            string name = AccessTools.GetMethodNames(typeof(scnEditor))
                .FirstOrDefault(n => n.StartsWith("<Start>g__LoadLevelEventSprites", StringComparison.Ordinal));
            return name == null ? null : AccessTools.Method(typeof(scnEditor), name);
        }
        private static bool Prepare(MethodBase original) => original != null || TargetMethod() != null;
        private static void Postfix() => RegisterEditorIcon();
    }
    [HarmonyPatch]
    private static class ParseLevelEventTypePatch {
        private static MethodBase TargetMethod() {
            MethodInfo generic = typeof(RDUtils)
                .GetMethods(BindingFlags.Static | BindingFlags.Public)
                .FirstOrDefault(m => m.Name == "ParseEnum" && m.IsGenericMethodDefinition);
            return generic?.MakeGenericMethod(typeof(LevelEventType));
        }
        private static bool Prepare(MethodBase original) => original != null || TargetMethod() != null;
        private static bool Prefix(string str, ref LevelEventType __result) {
            if(!Registered || str != EventName) return true;
            __result = EventType;
            return false;
        }
    }
    [HarmonyPatch]
    private static class EditorStringsPatch {
        private static MethodBase TargetMethod() => AccessTools.Method(
            typeof(RDString), nameof(RDString.GetWithCheck),
            [typeof(string), typeof(bool).MakeByRefType(), typeof(Dictionary<string, object>)]);
        private static bool Prepare(MethodBase original) => original != null || TargetMethod() != null;
        private static void Postfix(string key, ref bool exists, ref string __result) {
            if(exists || !Registered) return;
            if(!ChartKeyLimiterStrings.TryGet(key, out string value)) return;
            __result = value;
            exists = true;
        }
    }
}
