#if !IL2CPP
using Facet;
using Quartz.Core;
using Quartz.Resource;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
internal static partial class ClassicRows {
    // A two-ended scale (TUF's difficulties), as the classic bar: its name and the range it holds on one line, then a thick bar
    // of the scale's colours across the block with a pill at each end of the range.
    private const float ScaleBar = 20f, ScaleGripWidth = 18f, ScaleGripHeight = 30f;
    private static void Scale(VisualElement row, Label label, VisualElement cell, VisualElement track, Sizes sz) {
        Paint.Look(row, Bare);   // the scale is the control; no block behind it, as on the classic page
        row.style.flexDirection = FlexDirection.Column;
        row.style.alignItems = Align.Stretch;
        row.style.paddingTop = row.style.paddingBottom = sz.Gap;
        row.style.paddingLeft = row.style.paddingRight = 0f;   // no block behind it: its bar reaches the blocks' edges
        if(label != null) {
            label.style.fontSize = sz.Small;
            Paint.Fg(label, Role.TextMuted);
            // The range's words go to the name's line, at its right end.
            for(int i = 0; i < cell.childCount; i++) {
                if(cell[i] is not Label value || value.name == null || !value.name.EndsWith("-value", StringComparison.Ordinal)) continue;
                VisualElement head = Ui.Row(null);
                row.Insert(row.IndexOf(label), head);
                head.Add(label);
                head.Add(value);
                label.style.flexGrow = 1f;
                value.style.marginLeft = StyleKeyword.Auto;
                Paint.Fg(value, Role.TextMuted);
                break;
            }
        }
        cell.style.marginLeft = 0f;
        // Facet's words after the track have nothing to say here, and their margin pushed the bar off centre.
        for(int i = 0; i < cell.childCount; i++) if(cell[i] is Label { text: "" } empty) empty.style.display = DisplayStyle.None;
        // Half a pill's width at each side, so a pill at an end stays inside the block.
        cell.style.paddingLeft = cell.style.paddingRight = ScaleGripWidth / 2f;
        track.style.width = StyleKeyword.Auto;
        track.style.maxWidth = StyleKeyword.None;
        track.style.flexGrow = 1f;
        track.style.marginLeft = 0f;
        track.style.height = ScaleGripHeight + sz.Gap;
        for(int i = 0; i < track.childCount; i++) {
            VisualElement part = track[i];
            if(i == 0) {
                // The line: the colours are the bar. Facet's span over them (the accent, end to end) would hide them.
                part.style.height = ScaleBar;
                part.style.marginTop = -ScaleBar / 2f;
                part.style.left = part.style.right = -ScaleGripWidth / 2f;   // out to the block's edges, a pill at an end inside them
                part.style.overflow = Overflow.Hidden;
                Ui.SetRadius(part, sz.Radius);
                if(part.childCount > 0) part[part.childCount - 1].style.display = DisplayStyle.None;
                continue;
            }
            part.style.width = ScaleGripWidth;
            part.style.height = ScaleGripHeight;
            part.style.marginLeft = -ScaleGripWidth / 2f;
            part.style.marginTop = -ScaleGripHeight / 2f;
            Ui.SetRadius(part, ScaleGripWidth / 2f);
            Paint.Forget(part);
            part.style.backgroundColor = Color.white;   // the classic pill, on every colour of the bar
        }
    }
}
#endif
