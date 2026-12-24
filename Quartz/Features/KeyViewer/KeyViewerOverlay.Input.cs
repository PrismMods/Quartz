using Quartz.Core;
using Quartz.Game;
using UnityEngine;
namespace Quartz.Features.KeyViewer;
public static partial class KeyViewerOverlay {
    private static readonly bool macRuntime = HookInput.IsMacOSRuntime;
    internal static bool PreviewKeyHeld(KeyCode key) => KeyHeld(key);
    private static bool KeyHeld(KeyCode key) =>
        KeyHeldFast(key, macRuntime ? KeyCode.None : NumpadNavTwin(key), HookKeys.Tracked(key));
    private static bool KeyHeldFast(KeyCode key, KeyCode twin, bool isHookFallback) {
        if(key == KeyCode.None) return false;
        if(macRuntime && HookInput.TryMacPhysicalKeyHeld(key, out bool physical))
            return physical;
        try {
            if(Input.GetKey(key)) return true;
            if(!macRuntime && twin != KeyCode.None && Input.GetKey(twin)) return true;
        } catch(Exception e) {
            Diag.Ignore(e);
            return false;
        }
        return isHookFallback && HookKeys.Held(key);
    }
    private static KeyCode NumpadNavTwin(KeyCode key) => key switch {
        KeyCode.KeypadEnter => KeyCode.Return,
        KeyCode.Keypad0 => KeyCode.Insert,
        KeyCode.Keypad1 => KeyCode.End,
        KeyCode.Keypad2 => KeyCode.DownArrow,
        KeyCode.Keypad3 => KeyCode.PageDown,
        KeyCode.Keypad4 => KeyCode.LeftArrow,
        KeyCode.Keypad5 => KeyCode.Clear,
        KeyCode.Keypad6 => KeyCode.RightArrow,
        KeyCode.Keypad7 => KeyCode.Home,
        KeyCode.Keypad8 => KeyCode.UpArrow,
        KeyCode.Keypad9 => KeyCode.PageUp,
        KeyCode.KeypadPeriod => KeyCode.Delete,
        _ => KeyCode.None,
    };
    private static void ClearKeyTable() {
        for(int i = 0; i < usedKeySlots.Count; i++) keyTable[usedKeySlots[i]]?.Clear();
        usedKeySlots.Clear();
        foreach(List<Box> list in keyMapOverflow.Values) list.Clear();
    }
    private static void RebuildKeyMap() {
        ClearKeyTable();
        pollBoxes.Clear();
        uncoveredBoxes.Clear();
        uncoveredBindings = 0;
        drainBuffer.Clear();
        KvInputQueue.Reset();
        Dictionary<int, int> seen = new();
        for(int i = 0; i < boxes.Count; i++) {
            Box box = boxes[i];
            if(!box.IsStat) box.ReplayId = KvReplayCounts.NextId(seen, (int)box.Key);
            box.HookCovered = false;
            box.GhostHookCovered = false;
            box.InUncoveredList = false;
            box.LitUntil = 0f;
            if(box.IsStat || box.Dm == null || box.Dm.IsStat) continue;
            bool bound = false;
            if(box.Key != KeyCode.None) {
                MapKey(box.Key, box);
                box.KeyTwin = macRuntime ? KeyCode.None : NumpadNavTwin(box.Key);
                box.KeyHookFallback = HookKeys.Tracked(box.Key);
                uncoveredBindings++;
                bound = true;
            } else {
                box.KeyTwin = KeyCode.None;
                box.KeyHookFallback = false;
            }
            if(box.Dm.GhostKeyCode != KeyCode.None) {
                MapKey(box.Dm.GhostKeyCode, box);
                box.GhostTwin = macRuntime ? KeyCode.None : NumpadNavTwin(box.Dm.GhostKeyCode);
                box.GhostHookFallback = HookKeys.Tracked(box.Dm.GhostKeyCode);
                uncoveredBindings++;
                bound = true;
            } else {
                box.GhostTwin = KeyCode.None;
                box.GhostHookFallback = false;
            }
            if(bound) {
                pollBoxes.Add(box);
                box.InUncoveredList = true;
                uncoveredBoxes.Add(box);
            }
        }
    }
    private static void MapKey(KeyCode key, Box box) {
        int code = (int)key;
        List<Box> list;
        if((uint)code < KeyTableSize) {
            list = keyTable[code];
            if(list == null) {
                list = [];
                keyTable[code] = list;
            }
            if(list.Count == 0) usedKeySlots.Add(code);
        } else if(!keyMapOverflow.TryGetValue(code, out list)) {
            list = [];
            keyMapOverflow[code] = list;
        }
        if(!list.Contains(box)) list.Add(box);
    }
    private static bool TryGetKeyBoxes(int keyCode, out List<Box> list) {
        if((uint)keyCode < KeyTableSize) {
            list = keyTable[keyCode];
            return list != null && list.Count > 0;
        }
        return keyMapOverflow.TryGetValue(keyCode, out list) && list.Count > 0;
    }
    private static void DrainInputEvents(float frameNow) {
        if(!KvInputQueue.HookActive) return;
        if(KvInputQueue.TakeOverflow()) {
            resyncRequested = true;
            KvInputQueue.RecoverFromGap();
        }
        drainBuffer.Clear();
        KvInputQueue.Drain(drainBuffer);
        for(int i = 0; i < drainBuffer.Count; i++) {
            KvInputQueue.Ev ev = drainBuffer[i];
            if(!TryGetKeyBoxes(ev.Key, out List<Box> list)) continue;
            KeyCode key = (KeyCode)ev.Key;
            for(int b = 0; b < list.Count; b++) {
                Box box = list[b];
                box.HookEdgeTime = ev.Time;
                if(box.Key == key) {
                    MarkCovered(box, ghost: false);
                    ApplyPhysicalEdge(box, ev.Down, ev.Time, frameNow);
                }
                if(box.Dm != null && box.Dm.GhostKeyCode == key) {
                    MarkCovered(box, ghost: true);
                    ApplyGhostEdge(box, ev.Down, ev.Time);
                }
            }
        }
        drainBuffer.Clear();
    }
    private static void MarkCovered(Box box, bool ghost) {
        if(ghost) {
            if(box.GhostHookCovered) return;
            box.GhostHookCovered = true;
        } else {
            if(box.HookCovered) return;
            box.HookCovered = true;
        }
        uncoveredBindings--;
    }
    private static void PollUncoveredKeys(float now) {
        bool resync = resyncRequested;
        resyncRequested = false;
        bool macBackfill = macRuntime && KvInputQueue.HookActive;
        if(!resync && !macBackfill) {
            if(uncoveredBindings <= 0) return;
            for(int i = uncoveredBoxes.Count - 1; i >= 0; i--) {
                Box box = uncoveredBoxes[i];
                DmNoteSpec spec = box.Dm;
                bool needPrimary = box.Key != KeyCode.None && !box.HookCovered;
                bool needGhost = spec != null && spec.GhostKeyCode != KeyCode.None && !box.GhostHookCovered;
                if(!needPrimary && !needGhost) {
                    box.InUncoveredList = false;
                    int last = uncoveredBoxes.Count - 1;
                    if(i != last) uncoveredBoxes[i] = uncoveredBoxes[last];
                    uncoveredBoxes.RemoveAt(last);
                    continue;
                }
                if(needPrimary) {
                    bool pressed = KeyHeldFast(box.Key, box.KeyTwin, box.KeyHookFallback);
                    if(pressed != box.RawPressed) ApplyPhysicalEdge(box, pressed, now, now);
                }
                if(needGhost && spec != null) {
                    bool ghost = KeyHeldFast(spec.GhostKeyCode, box.GhostTwin, box.GhostHookFallback);
                    if(ghost != box.GhostPressed) ApplyGhostEdge(box, ghost, now);
                }
            }
            return;
        }
        for(int i = 0; i < pollBoxes.Count; i++) {
            Box box = pollBoxes[i];
            bool settled = now - box.HookEdgeTime >= MacBackfillGraceSeconds;
            if(box.Key != KeyCode.None) {
                if(resync || !box.HookCovered) {
                    bool pressed = KeyHeldFast(box.Key, box.KeyTwin, box.KeyHookFallback);
                    if(pressed != box.RawPressed) ApplyPhysicalEdge(box, pressed, now, now);
                } else if(macBackfill && settled && HookInput.TryMacKeyState(box.Key, out bool held)
                    && held != box.RawPressed) {
                    ApplyPhysicalEdge(box, held, now, now);
                }
            }
            DmNoteSpec spec = box.Dm;
            if(spec == null || spec.GhostKeyCode == KeyCode.None) continue;
            if(resync || !box.GhostHookCovered) {
                bool ghost = KeyHeldFast(spec.GhostKeyCode, box.GhostTwin, box.GhostHookFallback);
                if(ghost != box.GhostPressed) ApplyGhostEdge(box, ghost, now);
            } else if(macBackfill && settled && HookInput.TryMacKeyState(spec.GhostKeyCode, out bool ghostHeld)
                && ghostHeld != box.GhostPressed) {
                ApplyGhostEdge(box, ghostHeld, now);
            }
        }
    }
    // SkyHook's macOS HID reader can stop at six held keys; a short grace after each hook edge avoids phantom presses from the window-server backfill.
    private const float MacBackfillGraceSeconds = 0.05f;
    private static void ApplyPhysicalEdge(Box box, bool down, float time, float frameNow) {
        if(down == box.RawPressed) return;
        box.RawPressed = down;
        ActivateBox(box);
        if(!down) {
            EndDmNoteRain(box, time);
            return;
        }
        RecordDmPress(box, time);
        BeginDmNoteRain(box, time);
        float minLit = macRuntime && box.Key == KeyCode.CapsLock
            ? Mathf.Max(dmMinLitSeconds, MacCapsLockLitSeconds) : dmMinLitSeconds;
        if(minLit > 0f)
            box.LitUntil = Mathf.Max(box.LitUntil, Mathf.Max(time, frameNow) + minLit);
    }
    // macOS sends Caps Lock press and release together per toggle; the hold itself is invisible.
    private const float MacCapsLockLitSeconds = 0.1f;
    private static void ApplyGhostEdge(Box box, bool down, float time) {
        DmNoteSpec spec = box.Dm;
        if(spec == null || down == box.GhostPressed) return;
        box.GhostPressed = down;
        if(down) {
            if(Conf.DmNoteEffect && spec.NoteEnabled && box.Rain != null)
                box.LastGhostRain = SpawnDmRain(box, time, true);
            return;
        }
        if(box.LastGhostRain == null) return;
        box.LastGhostRain.EndTime = NoteEndTime(box.LastGhostRain.StartTime, time);
        box.LastGhostRain = null;
    }
    private static void SyncHookCoverage() {
        bool active = KvInputQueue.HookActive;
        if(!active) KvInputQueue.Discard();
        if(active == hookWasActive) return;
        hookWasActive = active;
        if(active) return;
        foreach(Box box in boxes) {
            box.HookCovered = false;
            box.GhostHookCovered = false;
        }
        uncoveredBindings = 0;
        uncoveredBoxes.Clear();
        for(int i = 0; i < pollBoxes.Count; i++) {
            Box box = pollBoxes[i];
            if(box.Key != KeyCode.None) uncoveredBindings++;
            if(box.Dm is { GhostKeyCode: not KeyCode.None }) uncoveredBindings++;
            box.InUncoveredList = true;
            uncoveredBoxes.Add(box);
        }
    }
    private static void ResetInputState(float now, bool clearTransientStats) {
        foreach(Box box in boxes) {
            bool wasPressed = box.Pressed;
            bool changed = box.Pressed || box.RawPressed || box.GhostPressed || box.DisplayTargetPressed
                || box.DelayedNotePending || box.LastRain != null || box.LastGhostRain != null;
            if(box.LastRain != null) {
                box.LastRain.EndTime = now;
                box.LastRain = null;
            }
            if(box.LastGhostRain != null) {
                box.LastGhostRain.EndTime = now;
                box.LastGhostRain = null;
            }
            box.Pressed = false;
            box.RawPressed = false;
            box.GhostPressed = false;
            box.LitUntil = 0f;
            box.DisplayTargetPressed = false;
            box.DisplayTargetTime = now;
            box.DelayedNotePending = false;
            box.DelayedReleasedBeforeStart = false;
            box.DelayedDownTime = 0f;
            box.DelayedStartTime = 0f;
            box.DelayedReleaseTime = -1f;
            if(changed) ApplyBoxColors(box);
            if(wasPressed) RaisePressChanged(box);
        }
        if(clearTransientStats) {
            pressLog.Clear();
            kpsMax = 0;
            kpsSum = 0;
            kpsSamples = 0;
            nextKpsSample = 0f;
        }
    }
    private static void PrimeInputState(float now) {
        KvInputQueue.Discard();
        foreach(Box box in boxes) {
            if(box.IsStat) continue;
            bool wasPressed = box.Pressed;
            bool pressed = KeyHeld(box.Key);
            bool ghostPressed = false;
            box.LitUntil = 0f;
            if(box.Dm != null) {
                ghostPressed = KeyHeld(box.Dm.GhostKeyCode);
                box.RawPressed = pressed;
                box.Pressed = pressed;
                box.DisplayTargetPressed = pressed;
                box.DisplayTargetTime = now;
                box.GhostPressed = ghostPressed;
                box.DelayedNotePending = false;
                box.DelayedReleasedBeforeStart = false;
                box.DelayedReleaseTime = -1f;
                if(pressed) ActivateBox(box);
                ApplyBoxColors(box);
                if(wasPressed != box.Pressed) RaisePressChanged(box);
                continue;
            }
            if(Conf.RainEnabled && box.RainGroup != 0 && box.GhostKey != KeyCode.None)
                ghostPressed = KeyHeld(box.GhostKey);
            box.Pressed = pressed;
            box.GhostPressed = ghostPressed;
            ApplyBoxColors(box);
            if(wasPressed != box.Pressed) RaisePressChanged(box);
        }
    }
    private static void EnsureInputPrimed(float now) {
        if(!inputWasActive) {
            inputWasActive = true;
            inputPrimed = false;
        }
        if(inputPrimed) return;
        PrimeInputState(now);
        inputPrimed = true;
    }
    private static void MarkInputInactive(float now, bool clearTransientStats) {
        KvInputQueue.Discard();
        tabubActive = false;
        if(inputWasActive || inputPrimed) ResetInputState(now, clearTransientStats);
        inputWasActive = false;
        inputPrimed = false;
    }
}
