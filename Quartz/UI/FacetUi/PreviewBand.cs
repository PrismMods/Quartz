#if !IL2CPP
using Facet;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
/// <summary>
/// A feature page's preview, in a band under the page as the classic menu shows it: it stays in view while the rows scroll,
/// and the rows keep the page's whole width. The band is outside the page's scroll view and goes when its page does.
/// </summary>
internal static class PreviewBand {
    /// <summary>The stage's height: the band is this, its caption and its gaps.</summary>
    internal const float Stage = 118f;
    private static VisualElement band;

    internal static void Dock(VisualElement page, Action<VisualElement> build) {
        if(page.panel == null) return;   // the search index's throwaway page shows nothing
        if(page.GetFirstAncestorOfType<ScrollView>() is not { parent: { } pane } scroll) {
            build(page);
            return;
        }
        band?.RemoveFromHierarchy();
        VisualElement made = band = Ui.Box(null);
        made.name = "preview-band";
        made.style.flexShrink = 0f;
        made.style.paddingTop = Theme.For(page).Sizes.Gap;
        pane.Insert(pane.IndexOf(scroll) + 1, made);
        build(made);
        // Gone with its page: the page's content is cleared when another is built, or search results take its place.
        Ui.WhileAttached(Ui.Box(page), () => { }, () => {
            made.RemoveFromHierarchy();
            if(band == made) band = null;
        });
    }
}
#endif
