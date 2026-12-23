#if !IL2CPP
using Facet;
using Quartz.Core;
using Quartz.Resource;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
internal static partial class ClassicRows {
    // Buttons with no name beside them are the blocks themselves, side by side across the row, as the classic menu's are.
    private static void Blocks(VisualElement row, Label label, VisualElement cell, Sizes sz) {
        Paint.Look(row, Bare);
        row.style.paddingLeft = row.style.paddingRight = 0f;
        for(int i = 0; i < row.childCount; i++) if(row[i] != cell && row[i].name != "changed") row[i].style.display = DisplayStyle.None;
        Stretch(cell, sz, true);
    }

    // Every button takes an equal share of the row, whatever boxes it came in (a button joined to another's row arrives in
    // its own row and cell). Each box and button grows from nothing, by the number of buttons it holds, and the gap is the
    // left margin of every part of a box but its first: no margin or padding of its own tips the shares, and the last button
    // ends on the row's edge.
    private static void Stretch(VisualElement box, Sizes sz, bool last) {
        Stretch(box, sz);
        box.style.marginLeft = 0f;
        box.style.flexGrow = 1f;
    }

    private static int Stretch(VisualElement box, Sizes sz) {
        int held = 0, parts = 0;
        box.style.flexBasis = 0f;
        box.style.minWidth = 0f;
        box.style.width = StyleKeyword.Auto;
        box.style.paddingLeft = box.style.paddingRight = 0f;
        for(int i = 0; i < box.childCount; i++) {
            VisualElement k = box[i];
            if(k is Label) {
                k.style.display = DisplayStyle.None;
                continue;
            }
            int n = 1;
            if(k is not Button) n = Stretch(k, sz);
            else {
                k.style.flexBasis = 0f;
                k.style.minWidth = 0f;
                k.style.paddingLeft = k.style.paddingRight = 0f;   // its words are centred: padding would only widen its share
                k.style.minHeight = sz.RowHeight;
                k.style.unityTextAlign = TextAnchor.MiddleCenter;
                k.style.fontSize = sz.Body;
            }
            if(n == 0) continue;
            k.style.marginLeft = parts++ == 0 ? 0f : sz.Gap;
            k.style.marginRight = 0f;
            k.style.flexGrow = n;
            // More than a button's border, which is the least a button can be: from nothing, a bare button started that much
            // wider than one in a box.
            k.style.flexBasis = 4f * sz.Line * n;
            held += n;
        }
        return held;
    }
}
#endif
