using Quartz.Game;
using Quartz.Utility;
using UnityEngine;

namespace Quartz.Features.KeyViewer;

public static partial class KeyViewerOverlay {
    private static readonly KvReplayCounts replayCounts = new();
    private static bool replaying;
    internal static bool IsReplaying => replaying;
    internal static bool ReplayHolds(KeyCode key) => replaying && replayCounts.IsHeld((int)key);

    internal static Dictionary<string, int> CaptureReplayCounts() {
        if(boxes.Count == 0) return null;
        const int limit = KvReplayCounts.MaxSavedBoxes;
        var counts = new Dictionary<string, int>(Math.Min(boxes.Count, limit), StringComparer.Ordinal);
        foreach(Box box in boxes) {
            if(box.IsStat) continue;
            counts[box.ReplayId] = box.Count;
            if(counts.Count == limit) break;
        }
        return counts;
    }

    internal static void BeginReplay(Func<double> clock) {
        EndReplay();
        KvExternalDriver.End();
        // Flush into each layout's own data. A user can switch tabs or reset
        // counters during playback, so an old key-to-count snapshot is unsafe.
        CaptureCounts();
        KvInputQueue.SetWanted(false);
        KvInputQueue.Discard();
        KvClock.SetExternal(clock);
        replaying = true;
        ResetReplay(null);
    }

    internal static void ResetReplay(Dictionary<string, int> counts) {
        if(!replaying) return;
        replayCounts.Reset(counts);
        ResetReplayVisuals();
        ApplyReplayCounts();
    }

    // A Windows virtual key fills in a missing Unity code. Overriding a known one
    // would, for example, turn keypad Enter into Return.
    private static KeyCode ReplayCode(KeyCode key, int? nativeKey) =>
        key == KeyCode.None && HookInput.IsWindowsRuntime && nativeKey is >= 0 and <= ushort.MaxValue
            ? KeyCodes.WindowsVirtualKeyToUnityKey((ushort)nativeKey.Value) : key;

    internal static void ReplayKey(KeyCode key, int? nativeKey, bool down, double seconds) {
        if(!replaying) return;
        key = ReplayCode(key, nativeKey);
        if(key == KeyCode.None) return;
        replayCounts.Edge((int)key, down);
        if(!TryGetKeyBoxes((int)key, out List<Box> list)) return;
        float time = KvClock.FromExternal(seconds);
        float now = KvClock.Now;
        for(int i = 0; i < list.Count; i++) {
            Box box = list[i];
            if(box.Key == key) ApplyPhysicalEdge(box, down, time, now);
            if(box.Dm != null && box.Dm.GhostKeyCode == key) ApplyGhostEdge(box, down, time);
        }
    }

    // At capture start and after a seek the key may already be held. Light it
    // without a counter bounce, KPS sample or new rain trail.
    internal static void RestoreReplayHold(KeyCode key, int? nativeKey, bool down) {
        if(!replaying) return;
        key = ReplayCode(key, nativeKey);
        if(key == KeyCode.None) return;
        replayCounts.SetHeld((int)key, down);
        if(!TryGetKeyBoxes((int)key, out List<Box> list)) return;
        foreach(Box box in list) RestoreHeldBox(box);
    }

    private static void RestoreHeldBox(Box box) {
        box.RawPressed = replayCounts.IsHeld((int)box.Key);
        box.GhostPressed = box.Dm != null && replayCounts.IsHeld((int)box.Dm.GhostKeyCode);
        ActivateBox(box);
    }

    internal static void RestoreReplayCount(KeyCode key, int? nativeKey, int presses) {
        if(!replaying) return;
        key = ReplayCode(key, nativeKey);
        if(key == KeyCode.None) return;
        replayCounts.Restore((int)key, presses);
        if(!TryGetKeyBoxes((int)key, out List<Box> list)) return;
        foreach(Box box in list) {
            if(box.Key != key) continue;
            int count = replayCounts.Count((int)key, box.ReplayId);
            if(box.CountInTotal) totalCount = KvReplayCounts.Add(totalCount - box.Count, count);
            box.Count = count;
            ActivateBox(box);
        }
    }

    // Render keys can arrive after LateUpdate. Bring the viewer up to video time before capture.
    internal static void RefreshReplay() {
        if(!replaying || root == null || Conf == null) return;
        float now = KvClock.Now;
        UpdateDmNote(now);
        rainManager?.Flush();
        footRainManager?.Flush();
        if(cssFx.Count > 0 && lastShow) CssTick(now);
        if(counterBounces.Count > 0) Updater.TickCounterBounces(now);
    }

    internal static void EndReplay() {
        if(!replaying) return;
        replaying = false;
        KvClock.ClearExternal();
        KvInputQueue.Discard();
        inputWasActive = false;
        inputPrimed = false;
        replayCounts.Reset(null);
        ApplyReplayCounts();
        ResetReplayVisuals();
    }

    private static void ApplyReplayCounts() {
        totalCount = 0;
        foreach(Box box in boxes) {
            if(box.IsStat) continue;
            if(replaying) {
                box.Count = replayCounts.Count((int)box.Key, box.ReplayId);
                RestoreHeldBox(box);
            }
            else box.Count = box.Source != null ? box.Source.Count : Conf.GetCount(box.Name);
            if(box.CountInTotal) totalCount = KvReplayCounts.Add(totalCount, box.Count);
            box.LastShown = int.MinValue;
            ActivateBox(box);
        }
    }

    private static void ResetReplayVisuals() {
        ResetInputState(KvClock.Now, clearTransientStats: true);
        rainManager?.Clear();
        footRainManager?.Clear();
        foreach(Box box in boxes) {
            box.KpsLog.Clear();
            box.BounceStart = float.NegativeInfinity;
            if(box.TransStart < 0f) continue;
            ApplyBoxColors(box);
            box.TransStart = -1f;
        }
        ResetGraphs(root);
        ResetGraphs(footRoot);
    }

    private static void ResetGraphs(RectTransform group) {
        if(group == null) return;
        foreach(KpsGraphGraphic graph in group.GetComponentsInChildren<KpsGraphGraphic>(true)) graph.ResetHistory();
    }
}
