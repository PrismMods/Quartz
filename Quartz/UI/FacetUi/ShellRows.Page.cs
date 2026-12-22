#if !IL2CPP
using Facet;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
// Parts of pages that are not rows: text that wraps, and two boxes side by side.
internal static partial class ShellRows {
    internal static Label Wrapped(Label l) {
        l.style.whiteSpace = WhiteSpace.Normal;
        l.style.overflow = Overflow.Visible;
        l.style.flexShrink = 1f;
        return l;
    }

    /// <summary>A muted text of as many lines as it needs, on a page: it starts where the cards' text does.</summary>
    internal static Label Paragraph(VisualElement parent, string key) {
        Label l = Wrapped(Ui.Muted(parent, key));
        l.name = key;
        Sizes sz = Theme.For(l).Sizes;
        l.style.paddingLeft = l.style.paddingRight = sz.Line + sz.Pad;
        l.style.marginBottom = sz.Gap;
        return l;
    }

    /// <summary>Puts a text on a card's row edges.</summary>
    internal static void PadText(Label l) {
        Sizes sz = Theme.For(l).Sizes;
        l.style.paddingLeft = l.style.paddingRight = sz.Pad;
        l.style.marginTop = l.style.marginBottom = 2f * sz.Gap;
    }

    /// <summary>A row for two Half boxes of the same width and height, a Gap apart.</summary>
    internal static VisualElement Pair(VisualElement parent) {
        VisualElement row = Ui.Row(parent);
        row.style.alignItems = Align.Stretch;
        row.style.marginRight = -Theme.For(row).Sizes.Gap;   // each half carries a Gap to its right
        row.style.marginBottom = Theme.For(row).Sizes.Gap;
        return row;
    }

    internal static void Half(VisualElement e) {
        e.style.flexGrow = 1f;
        e.style.flexShrink = 1f;
        e.style.flexBasis = 0f;
        e.style.minWidth = 0f;
        e.style.marginRight = Theme.For(e).Sizes.Gap;
    }
}
#endif
