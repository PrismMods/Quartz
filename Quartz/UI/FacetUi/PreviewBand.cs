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
    private const string Store = "preview.band";
    private static VisualElement band;
    /// <summary>Set by a self-test, which looks at the previews: shown whatever the player chose.</summary>
    internal static bool Forced { get; set; }

    /// <summary>Whether the band shows its stage. Folded until the player opens it, as the classic pages have no preview;
    /// the choice is kept.</summary>
    internal static bool Open => Forced || QuartzHost.Host.Read(Store) == "1";

    // The band's first line (its caption and link) stays; what is under it folds away behind an arrow before the caption.
    private static void Fold(VisualElement made) {
        if(made.childCount == 0 || made[0] is not { childCount: > 1 } pane) return;
        VisualElement head = pane[0], body = Ui.Box(null);
        while(pane.childCount > 1) body.Add(pane[1]);
        pane.Add(body);
        Button arrow = null;
        void Show() {
            bool open = Open;
            body.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if(arrow != null) arrow.text = open ? "\u25be" : "\u25b8";
        }
        arrow = Ui.Btn(head, "", () => {
            QuartzHost.Host.Write(Store, Open ? null : "1");
            Show();
        }, true);
        arrow.name = "preview-fold";
        Paint.Look(arrow, Theme.For(head).Looks.FlatButton);
        arrow.style.paddingLeft = arrow.style.paddingRight = 0f;
        arrow.style.width = 18f;
        head.Insert(0, arrow);
        Show();
    }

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
        // A rule over it: rows scroll out under an edge, not into nothing.
        Sizes sz = Theme.For(page).Sizes;
        made.style.borderTopWidth = sz.Line;
        Paint.Border(made, Role.PanelBorder);   // a line that shows on the page's own dark: rows end at it, not in mid-air
        made.style.paddingTop = sz.Gap;
        pane.Insert(pane.IndexOf(scroll) + 1, made);
        build(made);
        Fold(made);
        // Gone with its page: the page's content is cleared when another is built, or search results take its place.
        Ui.WhileAttached(Ui.Box(page), () => { }, () => {
            made.RemoveFromHierarchy();
            if(band == made) band = null;
        });
    }
}
#endif
