namespace Quartz.Features.Overlay;

internal static class OverlayCanvases {
    internal static bool IsHud(string name) => name is
        "QuartzPanelsCanvas" or "QuartzKeyViewerCanvas" or "QuartzComboCanvas" or "QuartzJudgementCanvas"
        or "QuartzProgressBarCanvas" or "QuartzSongTitleCanvas" or "QuartzPracticeCanvas";

    internal static bool IncludeInRender(string name) =>
        IsHud(name) || name.StartsWith("QuartzAddonCanvas ", StringComparison.Ordinal);
}
