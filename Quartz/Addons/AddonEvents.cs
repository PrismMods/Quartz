using HarmonyLib;
using Quartz.Core;
using UnityEngine.SceneManagement;
using System.Reflection;
using Quartz.Compat.Game;
namespace Quartz.Addons;
public static class AddonEvents {
    private static readonly object eventLock = new();
    private static volatile Action[] levelStart = [];
    private static volatile Action[] levelEnd = [];
    private static volatile Action<HitMargin>[] hitHandlers = [];
    private static volatile Action[] replayJudgmentsReset = [];
    private static volatile Action<Scene>[] sceneLoaded = [];
    private static volatile Action<bool>[] modEnabledChanged = [];
    public static event Action LevelStart {
        add { lock(eventLock) levelStart = AddHandler(levelStart, value); }
        remove { lock(eventLock) levelStart = RemoveHandler(levelStart, value); }
    }
    public static event Action LevelEnd {
        add { lock(eventLock) levelEnd = AddHandler(levelEnd, value); }
        remove { lock(eventLock) levelEnd = RemoveHandler(levelEnd, value); }
    }
    public static event Action<HitMargin> Hit {
        add { lock(eventLock) hitHandlers = AddHandler(hitHandlers, value); }
        remove { lock(eventLock) hitHandlers = RemoveHandler(hitHandlers, value); }
    }
    /// <summary>Reset per-run tallies before Hit repeats past judgments during a replay seek.</summary>
    public static event Action ReplayJudgmentsReset {
        add { lock(eventLock) replayJudgmentsReset = AddHandler(replayJudgmentsReset, value); }
        remove { lock(eventLock) replayJudgmentsReset = RemoveHandler(replayJudgmentsReset, value); }
    }
    internal static void RaiseReplayJudgmentsReset() => SafeRaise(replayJudgmentsReset);
    public static event Action<Scene> SceneLoaded {
        add { lock(eventLock) sceneLoaded = AddHandler(sceneLoaded, value); }
        remove { lock(eventLock) sceneLoaded = RemoveHandler(sceneLoaded, value); }
    }
    public static event Action<bool> ModEnabledChanged {
        add { lock(eventLock) modEnabledChanged = AddHandler(modEnabledChanged, value); }
        remove { lock(eventLock) modEnabledChanged = RemoveHandler(modEnabledChanged, value); }
    }
    internal static void RaiseSceneLoaded(Scene scene) {
        if(MainCore.IsModEnabled) SafeRaise(sceneLoaded, scene);
    }
    internal static void RaiseModEnabledChanged(bool enabled) => SafeRaise(modEnabledChanged, enabled);
    internal static void Clear() {
        lock(eventLock) {
            levelStart = [];
            levelEnd = [];
            hitHandlers = [];
            replayJudgmentsReset = [];
            sceneLoaded = [];
            modEnabledChanged = [];
        }
    }
    private static T[] AddHandler<T>(T[] current, T handler) where T : Delegate {
        if(handler == null) return current;
        Delegate[] incoming = handler.GetInvocationList();
        T[] next = new T[current.Length + incoming.Length];
        if(current.Length > 0) Array.Copy(current, next, current.Length);
        for(int i = 0; i < incoming.Length; i++) next[current.Length + i] = (T)incoming[i];
        return next;
    }
    private static T[] RemoveHandler<T>(T[] current, T handler) where T : Delegate {
        if(handler == null || current.Length == 0) return current;
        Delegate[] target = handler.GetInvocationList();
        int len = target.Length;
        for(int i = current.Length - len; i >= 0; i--) {
            bool match = true;
            for(int j = 0; j < len; j++) {
                if(!current[i + j].Equals(target[j])) {
                    match = false;
                    break;
                }
            }
            if(!match) continue;
            if(current.Length == len) return [];
            T[] next = new T[current.Length - len];
            if(i > 0) Array.Copy(current, 0, next, 0, i);
            int tail = current.Length - i - len;
            if(tail > 0) Array.Copy(current, i + len, next, i, tail);
            return next;
        }
        return current;
    }
    private static void SafeRaise(Action[] handlers) {
        for(int i = 0; i < handlers.Length; i++) {
            Action handler = handlers[i];
            try {
                handler();
            } catch(Exception e) {
                MainCore.Log.Err($"[Addon:{OwnerOf(handler)}] event handler threw: {e}");
            }
        }
    }
    private static void SafeRaise<T>(Action<T>[] handlers, T arg) {
        for(int i = 0; i < handlers.Length; i++) {
            Action<T> handler = handlers[i];
            try {
                handler(arg);
            } catch(Exception e) {
                MainCore.Log.Err($"[Addon:{OwnerOf(handler)}] event handler threw: {e}");
            }
        }
    }
    private static string OwnerOf(Delegate handler) {
        try {
            return AddonService.OwnerOfAssembly(handler.Method?.DeclaringType?.Assembly) ?? "?";
        } catch(Exception e) {
            Diag.Ignore(e);
            return "?";
        }
    }
    [HarmonyPatch(typeof(scnGame), "Play")]
    private static class RunStartPatch {
        private static void Postfix() {
            if(!MainCore.IsModEnabled) return;
            SafeRaise(levelStart);
        }
    }
    [HarmonyPatch(typeof(scrController), "Start")]
    private static class ControllerStartPatch {
        private static void Postfix(scrController __instance) {
            if(!MainCore.IsModEnabled) return;
            if(__instance.gameworld) SafeRaise(levelStart);
        }
    }
    [HarmonyPatch(typeof(scrController), "StartLoadingScene")]
    private static class RunExitPatch {
        private static void Postfix() {
            if(!MainCore.IsModEnabled) return;
            SafeRaise(levelEnd);
        }
    }
    [HarmonyPatch]
    private static class AddHitPatch {
        private static MethodBase TargetMethod() => GameApi.AddHitTarget;
        private static void Postfix(HitMargin hit) {
            if(!MainCore.IsModEnabled) return;
            SafeRaise(hitHandlers, hit);
        }
    }
}
