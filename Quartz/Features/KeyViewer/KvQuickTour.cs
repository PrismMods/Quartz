using Quartz.UI.Tour;
namespace Quartz.Features.KeyViewer;
internal static class KvQuickTour {
    internal const string PageKey = "overlay.keyviewer";
    internal static IReadOnlyList<TourStep> Steps() => [
        Step("kvq_layout", "KvQuickLayouts", "Pick a layout",
            "Pick how many keys you play with, then one of your layouts or the stock one. A layout you changed in the editor is never overwritten: picking stock adds it as a new layout. Foot Keys below adds pedal keys."),
        Step("kvq_bind", "KvQuickBind", "Press to bind",
            "Click Bind Keys, then press your keys left to right, top to bottom. The box you're on blinks in the preview. Esc stops early."),
        Step("kvq_theme", "KvQuickThemes", "Choose a look",
            "One click colors every key. Custom and Base Color make a scheme from your own color. Size, gap, outline, rain and counters sit right below."),
        Step("kvq_preview", "KvQuickPreview", "Preview",
            "Your layout, live. Press your keys to see the presses and rain exactly as in game. Every change shows up here right away."),
        Step("kvq_advanced", "KvQuickAdvancedButton", "Advanced editor",
            "Want to move single keys, add stats, graphs or images, or import a DM Note preset? Customize Layout opens the full editor. Back to Quick Setup brings you here again."),
        Step("kvq_arrange", "KvQuickArrange", "Move it on screen",
            "Opens the arrange screen, where you drag the key viewer anywhere and resize it from a corner."),
    ];
    internal static void Start() => TourCatalog.Start(TourCatalog.KeyViewerPage);
    internal static void Register() => TourCatalog.Register(new TourDef {
        Id = TourCatalog.KeyViewerPage,
        Order = 40,
        AutoOnVisit = true,
        Title = "Key Viewer",
        TitleKey = "TOURS_OVERLAY_KEYVIEWER_TITLE",
        Description = "Pick a layout, bind your keys and choose a look.",
        DescriptionKey = "TOURS_OVERLAY_KEYVIEWER_DESC",
        FeatureId = "keyviewer",
        Steps = Steps,
    });
    private static TourStep Step(string id, string target, string title, string body) {
        string key = "TOUR_" + id.ToUpperInvariant();
        return new TourStep {
            Id = id,
            TitleKey = key + "_TITLE",
            Title = title,
            BodyKey = key + "_BODY",
            Body = body,
            When = static () => TourTargets.PageAvailable(PageKey),
            Enter = static () => {
                TourTargets.Go(PageKey);
                PageKeyViewer.ShowQuickView();
            },
            Target = () => TourTargets.OnPage(PageKey, p => TourTargets.Named(p, target) ?? TourTargets.Named(Quartz.UI.Panes.LivePreviewPane.Root, target)),
        };
    }
}
