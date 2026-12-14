using Quartz.Resource;
using UnityEngine;
using TMPro;
namespace Quartz.Features.KeyViewer;
public static partial class KeyViewerOverlay {
    private static void BuildDmNote() {
        built = true;
        lastSyncedFont = null;
        ApplyDmRuntimeSettings();
        Layout.KvDocument doc = Layout.KvStore.Current;
        string handTab = doc?.SelectedTab;
        string footTab = doc?.SelectedFootTab;
        if(footTab != null && string.Equals(footTab, handTab, StringComparison.Ordinal)) footTab = null;
        rainLayerRef = BuildDmGroup(root, rainManager, doc, handTab);
        int handBoxes = boxes.Count;
        float handCanvasWidth = dmCanvasWidth;
        footRainLayerRef = BuildDmGroup(footRoot, footRainManager, doc, footTab);
        footBuilt = boxes.Count > handBoxes;
        SeedFootPanelPlacement(handCanvasWidth, dmCanvasWidth);
        totalCount = 0;
        foreach(Box box in boxes)
            if(!box.IsStat && box.CountInTotal) totalCount += box.Count;
        RebuildKeyMap();
        PaintInitialCounts();
        AddReorganizeHandles();
        Apply();
    }
    private const float FootPanelGap = 20f;
    private static void SeedFootPanelPlacement(float handCanvasWidth, float footCanvasWidth) {
        if(!footBuilt || Conf == null || Conf.DmFootPlaced) return;
        float handScale = Mathf.Clamp(Conf.DmScale, 0.2f, 4f);
        float footScale = Mathf.Clamp(Conf.DmFootScale, 0.2f, 4f);
        float px = Quartz.Overlay.OverlayAnchors.Vector(Anchor).x;
        float handW = handCanvasWidth * handScale;
        float footW = footCanvasWidth * footScale;
        Conf.DmFootOffsetX = px >= 1f
            ? -(handW + FootPanelGap)
            : (1f - px) * handW + px * footW + FootPanelGap;
        Conf.DmFootOffsetY = 0f;
        Conf.DmFootPlaced = true;
        Save();
    }
    private static RectTransform BuildDmGroup(
        RectTransform groupRoot, RainManager rain, Layout.KvDocument doc, string tab
    ) {
        if(groupRoot == null) return null;
        GameObject rainObj = new("RainLayer");
        rainObj.transform.SetParent(groupRoot, false);
        RectTransform rainLayer = rainObj.AddComponent<RectTransform>();
        rainLayer.anchorMin = Vector2.zero;
        rainLayer.anchorMax = Vector2.one;
        rainLayer.offsetMin = Vector2.zero;
        rainLayer.offsetMax = Vector2.zero;
        rainObj.AddComponent<Canvas>().overrideSorting = false;
        rain?.SetLayer(rainLayer);
        buildRoot = groupRoot;
        buildRain = rain;
        cssGlowLayer = null;
        List<DmNoteSpec> specs = ParseLayoutSpecs(doc, tab);
        groupRoot.sizeDelta = new Vector2(dmCanvasWidth, dmCanvasHeight);
        int[] order = new int[specs.Count];
        for(int i = 0; i < order.Length; i++) order[i] = i;
        System.Array.Sort(order, (a, b) => {
            int byZ = specs[a].ZIndex.CompareTo(specs[b].ZIndex);
            return byZ != 0 ? byZ : a.CompareTo(b);
        });
        foreach(int i in order) AddDmNoteBox(i, specs[i]);
        buildRoot = null;
        buildRain = null;
        cssGlowLayer = null;
        return rainLayer;
    }
    private static void PaintInitialCounts() {
        foreach(Box box in boxes) {
            DmNoteSpec spec = box.Dm;
            if(spec == null) continue;
            if(spec.IsStat) {
                int value = DmStatValue(box);
                if(box.Value != null) SetCount(box.Value, value, thousands: false);
                box.LastShown = value;
            } else if(box.Value != null) {
                SetCount(box.Value, box.Count, thousands: false);
                box.LastShown = box.Count;
            }
        }
    }
    private static void ActivateBox(Box box) {
        if(box == null || box.InActiveList || box.IsStat) return;
        box.InActiveList = true;
        activeBoxes.Add(box);
    }
    private static void DeactivateBoxAt(int index) {
        activeBoxes[index].InActiveList = false;
        int last = activeBoxes.Count - 1;
        if(index != last) activeBoxes[index] = activeBoxes[last];
        activeBoxes.RemoveAt(last);
    }
    private static void RecordDmPress(Box box, float now) {
        box.Count++;
        ActivateBox(box);
        if(box.Value != null && box.Dm is { CounterAnimEnabled: true } spec && spec.CounterAnimScale > 1.001f) {
            if(!box.Bouncing) {
                RectTransform rt = box.ValueRect != null ? box.ValueRect : (box.ValueRect = box.Value.rectTransform);
                box.Bouncing = true;
                box.BounceBasePos = rt.anchoredPosition;
                Vector2 pivotOffset = (new Vector2(0.5f, 0.5f) - rt.pivot) * rt.rect.size;
                box.BouncePivotOffset = pivotOffset;
                box.BounceHasPivotOffset = pivotOffset.sqrMagnitude > 1e-6f;
                counterBounces.Add(box);
            }
            box.BounceStart = now;
        }
        if(box.PerKeyKps) box.KpsLog.Enqueue(now);
        if(box.CountInTotal) {
            totalCount++;
            pressLog.Enqueue(now);
        }
        MarkCountsDirty(now);
    }
    private static void BeginDmNoteRain(Box box, float now) {
        DmNoteSpec spec = box.Dm;
        if(!Conf.DmNoteEffect || spec == null || !spec.NoteEnabled || box.Rain == null) return;
        float delay = dmDelayedNoteEnabled ? dmShortNoteThresholdMs / 1000f : 0f;
        if(delay > 0.0001f) {
            box.DelayedNotePending = true;
            box.DelayedReleasedBeforeStart = false;
            box.DelayedDownTime = now;
            box.DelayedStartTime = now + delay;
            box.DelayedReleaseTime = -1f;
            return;
        }
        box.LastRain = SpawnDmRain(box, now, false);
    }
    private static void EndDmNoteRain(Box box, float now) {
        if(box.DelayedNotePending) {
            box.DelayedReleasedBeforeStart = true;
            box.DelayedReleaseTime = now;
            return;
        }
        if(box.LastRain == null) return;
        box.LastRain.EndTime = NoteEndTime(box.LastRain.StartTime, now);
        box.LastRain = null;
    }
    internal static float NoteEndTime(float startTime, float releaseTime) =>
        startTime + Mathf.Max(0.001f, releaseTime - startTime);
    private static void UpdateDelayedDmNote(Box box, float now) {
        if(!box.DelayedNotePending || now < box.DelayedStartTime) return;
        DmNoteSpec spec = box.Dm;
        box.DelayedNotePending = false;
        if(!Conf.DmNoteEffect || spec == null || !spec.NoteEnabled || box.Rain == null) return;
        box.LastRain = SpawnDmRain(box, box.DelayedStartTime, false);
        if(box.DelayedReleasedBeforeStart) {
            EndDmNoteRain(box, box.DelayedReleaseTime >= 0f ? box.DelayedReleaseTime : now);
            box.DelayedReleasedBeforeStart = false;
        }
    }
    private static int DmStatValue(Box box) {
        if(box.IsKps) return pressLog.Count;
        if(box.IsKpsAvg) return kpsSamples > 0 ? Mathf.RoundToInt(kpsSum / (float)kpsSamples) : 0;
        if(box.IsKpsMax) return kpsMax;
        return box.IsTotal ? totalCount : 0;
    }
    internal static byte ParseGraphStatKind(string statType) {
        if(string.IsNullOrEmpty(statType)) return 0;
        if(statType.Equals("kpsAvg", StringComparison.OrdinalIgnoreCase)) return 1;
        if(statType.Equals("kpsMax", StringComparison.OrdinalIgnoreCase)) return 2;
        if(statType.Equals("total", StringComparison.OrdinalIgnoreCase)) return 3;
        return 0;
    }
    internal static int GraphStatValue(byte statKind) => statKind switch {
        1 => kpsSamples > 0 ? Mathf.RoundToInt(kpsSum / (float)kpsSamples) : 0,
        2 => kpsMax,
        3 => totalCount,
        _ => pressLog.Count,
    };
    internal static int GraphStatValue(string statType) => GraphStatValue(ParseGraphStatKind(statType));
    private static void UpdateDmNote(float now) {
        UpdateTabubState(now);
        SyncHookCoverage();
        DrainInputEvents(now);
        PollUncoveredKeys(now);
        while(pressLog.Count > 0 && now - pressLog.Peek() > 1f) pressLog.Dequeue();
        if(now >= nextKpsSample) {
            int kps = pressLog.Count;
            if(kps > kpsMax) kpsMax = kps;
            if(kps > 0) {
                kpsSum += kps;
                kpsSamples++;
            }
            nextKpsSample = now + 0.05f;
        }
        TMP_FontAsset font = FontManager.For(FontKey);
        if(!ReferenceEquals(font, lastSyncedFont)) {
            lastSyncedFont = font;
            for(int i = 0; i < boxes.Count; i++) {
                Box box = boxes[i];
                if(box.Dm?.CssFont != null) continue;
                if(box.Label != null) { box.Label.font = font; box.GradLabelText = null; }
                if(box.Value != null) { box.Value.font = font; box.GradValueText = null; box.CounterStrokeMat = null; }
                if(box.HasStaticTextGrad) MarkCssPending(box);
            }
        }
        for(int i = 0; i < statBoxes.Count; i++) {
            Box box = statBoxes[i];
            int value = DmStatValue(box);
            if(box.LastShown != value) {
                box.LastShown = value;
                if(box.Value != null) {
                    SetCount(box.Value, value, thousands: false);
                    box.GradValueText = null;
                    if(box.HasStaticTextGrad) MarkCssPending(box);
                }
            }
        }
        if(activeBoxes.Count == 0) return;
        float displayDelay = dmKeyDisplayDelayMs / 1000f;
        bool instantDisplay = displayDelay <= 0.0001f;
        for(int i = activeBoxes.Count - 1; i >= 0; i--) {
            Box box = activeBoxes[i];
            DmNoteSpec spec = box.Dm;
            if(spec == null) {
                DeactivateBoxAt(i);
                continue;
            }
            UpdateDelayedDmNote(box, now);
            bool wantPressed = box.RawPressed || now < box.LitUntil;
            bool displayPressed;
            if(instantDisplay) {
                box.DisplayTargetPressed = wantPressed;
                box.DisplayTargetTime = now;
                displayPressed = wantPressed;
            } else {
                if(wantPressed != box.DisplayTargetPressed) {
                    box.DisplayTargetPressed = wantPressed;
                    box.DisplayTargetTime = now + displayDelay;
                }
                displayPressed = now >= box.DisplayTargetTime ? box.DisplayTargetPressed : box.Pressed;
            }
            if(displayPressed != box.Pressed) {
                box.Pressed = displayPressed;
                ApplyBoxColors(box);
                RaisePressChanged(box);
            }
            int shown = box.Count;
            if(box.PerKeyKps) {
                while(box.KpsLog.Count > 0 && now - box.KpsLog.Peek() > 1f) box.KpsLog.Dequeue();
                shown = box.KpsLog.Count;
            }
            if(shown != box.LastShown) {
                box.LastShown = shown;
                if(box.Value != null) {
                    SetCount(box.Value, shown, thousands: false);
                    box.GradValueText = null;
                    if(box.HasStaticTextGrad) MarkCssPending(box);
                }
            }
            if(!box.RawPressed && !box.Pressed && now >= box.LitUntil
                && !box.DisplayTargetPressed && !box.DelayedNotePending
                && (!box.PerKeyKps || box.KpsLog.Count == 0)) {
                DeactivateBoxAt(i);
            }
        }
    }
}
