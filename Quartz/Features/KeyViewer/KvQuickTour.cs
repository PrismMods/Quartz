using Quartz.UI.Tour;
using UnityEngine;
namespace Quartz.Features.KeyViewer;
internal static class KvQuickTour {
    internal const string PageKey = "overlay.keyviewer";
    internal static IReadOnlyList<TourStep> Steps() => [
        Step("kvq_layout", "KvQuickLayouts", "Pick a layout",
            "Click how many keys you play with. Foot Keys below adds pedal keys. If you changed your layout in the editor, you're asked first, and Undo brings it back."),
        Step("kvq_bind", "KvQuickBind", "Press to bind",
            "Click Bind Keys, then press your keys left to right, top to bottom. The box you're on blinks in the preview. Esc stops early."),
        Step("kvq_theme", "KvQuickThemes", "Choose a look",
            "One click colors every key. Size, gap, outline, rain and counters sit right below."),
        Step("kvq_preview", "KvQuickPreview", "Preview",
            "This is what you'll see in game. Press your keys to light it up."),
        Step("kvq_advanced", "KvQuickAdvancedButton", "Advanced editor",
            "Want to move single keys, add stats, graphs or images, or import a DM Note preset? Customize Layout opens the full editor. Back to Quick Setup brings you here again."),
        Step("kvq_arrange", "KvQuickArrange", "Move it on screen",
            "Opens the arrange screen, where you drag the key viewer anywhere and resize it from a corner."),
    ];
    internal static void Start() => TourRunner.Start(Steps(), false);
    internal static void Register() => TourPages.Register(
        PageKey, Steps,
        static () => KeyViewerOverlay.Conf?.QuickTourDone ?? true,
        static () => {
            if(KeyViewerOverlay.Conf == null) return;
            KeyViewerOverlay.Conf.QuickTourDone = true;
            KeyViewerOverlay.Save();
        }
    );
    internal static void Unregister() => TourPages.Unregister(PageKey);
    internal static void Hook(RectTransform host) => host.gameObject.AddComponent<TourPageVisit>().Key = PageKey;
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
            Target = () => TourTargets.OnPage(PageKey, p => TourTargets.Named(p, target)),
        };
    }
}
