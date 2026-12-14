using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace Quartz.Features.KeyViewer;
public static partial class KeyViewerOverlay {
    private static void AddDmNoteBox(int index, DmNoteSpec spec) {
        if(spec.IsImage) {
            AddDmNoteImage(index, spec);
            return;
        }
        if(spec.IsGraph) {
            AddDmNoteGraph(index, spec);
            return;
        }
        (Image fill, Image border) = NewBoxVisual(
            "DmNote_" + index, buildRoot, spec.X, spec.Y, spec.W, spec.H,
            spec.BorderRadius, spec.BoxBorderWidth
        );
        Box box = new() {
            Rain = buildRain,
            Key = spec.KeyCode,
            Name = spec.CountKey,
            Fill = fill,
            FillRect = fill.rectTransform,
            Border = border,
            Dm = spec,
            LastLabelText = spec.DisplayText,
            Source = spec.Source,
            CountInTotal = spec.CountInTotal,
            PerKeyKps = spec.PerKeyKps,
            IsKps = spec.IsKps,
            IsKpsAvg = spec.IsKpsAvg,
            IsKpsMax = spec.IsKpsMax,
            IsTotal = spec.IsTotal,
            Count = spec.IsStat ? 0
                : spec.Source != null ? spec.Source.Count
                : Conf.GetCount(spec.CountKey),
            RainGroup = 1,
            CenterX = spec.TrackX + spec.NoteW * 0.5f,
            BoxW = spec.NoteW,
        };
        if(spec.LabelEnabled) {
            box.Label = NewText(fill.transform, "Label", spec.DisplayText, spec.FontSize);
            box.Label.enableAutoSizing = true;
            box.Label.fontSizeMin = 0f;
            box.Label.fontSizeMax = Mathf.Max(8, spec.FontSize);
            if(spec.LabelFontStyles != FontStyles.Normal) box.Label.fontStyle |= spec.LabelFontStyles;
            LayoutDmText(box.Label.rectTransform, spec);
            box.Label.alignment = DmCounterAlignment(spec, false);
        }
        if(spec.CounterEnabled) {
            Transform counterParent = spec.CounterOutside ? buildRoot : fill.transform;
            box.Value = NewText(counterParent, "Counter", "0", spec.CounterFontSize);
            box.ValueRect = box.Value.rectTransform;
            box.Value.enableAutoSizing = true;
            box.Value.fontSizeMin = 0f;
            box.Value.fontSizeMax = Mathf.Max(8, spec.CounterFontSize);
            if(spec.CounterFontStyles != FontStyles.Normal) box.Value.fontStyle |= spec.CounterFontStyles;
            if(spec.CounterOutside) {
                LayoutDmOutsideCounter(box.ValueRect, spec);
                box.Value.alignment = TextAlignmentOptions.Center;
            } else {
                LayoutDmText(box.ValueRect, spec);
                box.Value.alignment = DmCounterAlignment(spec, true);
            }
        }
        boxes.Add(box);
        if(spec.IsStat) statBoxes.Add(box);
        BuildCssFx(box, spec);
        ApplyBoxColors(box);
    }
    private const float LineHeight = 1.2f;
    internal static void LayoutDmText(RectTransform rt, DmNoteSpec spec) {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        float innerW = Mathf.Max(1f, spec.W - 4f);
        float innerH = Mathf.Max(1f, spec.H - 4f);
        if(DmTextAlone(spec)) {
            rt.sizeDelta = new Vector2(innerW, innerH);
            return;
        }
        bool vertical = string.Equals(spec.CounterAlign, "top", StringComparison.OrdinalIgnoreCase)
            || string.Equals(spec.CounterAlign, "bottom", StringComparison.OrdinalIgnoreCase);
        float pad = Mathf.Max(0f, spec.CounterGap);
        rt.sizeDelta = vertical
            ? new Vector2(innerW, Mathf.Max(1f, innerH - pad * 2f))
            : new Vector2(Mathf.Max(1f, innerW - pad * 2f), innerH);
    }
    internal static void LayoutDmOutsideCounter(RectTransform rt, DmNoteSpec spec) {
        string align = spec.CounterAlign;
        float gap = Mathf.Max(0f, spec.CounterGap);
        float w = Mathf.Max(spec.W, spec.CounterFontSize * 4f);
        float h = Mathf.Max(12f, spec.CounterFontSize + 8f);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        if(string.Equals(align, "bottom", StringComparison.OrdinalIgnoreCase)) {
            rt.anchoredPosition = new Vector2(spec.X + spec.W * 0.5f - w * 0.5f, -(spec.Y + spec.H + gap));
            rt.sizeDelta = new Vector2(w, h);
            return;
        }
        if(string.Equals(align, "left", StringComparison.OrdinalIgnoreCase)) {
            rt.anchoredPosition = new Vector2(spec.X - gap - w, -(spec.Y + spec.H * 0.5f - h * 0.5f));
            rt.sizeDelta = new Vector2(w, h);
            return;
        }
        if(string.Equals(align, "right", StringComparison.OrdinalIgnoreCase)) {
            rt.anchoredPosition = new Vector2(spec.X + spec.W + gap, -(spec.Y + spec.H * 0.5f - h * 0.5f));
            rt.sizeDelta = new Vector2(w, h);
            return;
        }
        rt.anchoredPosition = new Vector2(spec.X + spec.W * 0.5f - w * 0.5f, -(spec.Y - gap - h));
        rt.sizeDelta = new Vector2(w, h);
    }
    private static bool DmTextAlone(DmNoteSpec spec) =>
        !spec.CounterEnabled || spec.CounterOutside || string.IsNullOrWhiteSpace(spec.DisplayText);
    internal static TextAlignmentOptions DmCounterAlignment(DmNoteSpec spec, bool counter) {
        if(DmTextAlone(spec)) return TextAlignmentOptions.Center;
        string align = spec.CounterAlign;
        if(string.Equals(align, "top", StringComparison.OrdinalIgnoreCase))
            return counter ? TextAlignmentOptions.Top : TextAlignmentOptions.Bottom;
        if(string.Equals(align, "bottom", StringComparison.OrdinalIgnoreCase))
            return counter ? TextAlignmentOptions.Bottom : TextAlignmentOptions.Top;
        if(string.Equals(align, "left", StringComparison.OrdinalIgnoreCase))
            return counter ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight;
        if(string.Equals(align, "right", StringComparison.OrdinalIgnoreCase))
            return counter ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
        return TextAlignmentOptions.Center;
    }
}
