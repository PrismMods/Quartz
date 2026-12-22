using Quartz.UI.Nav;
namespace Quartz.Features.ProgressBar;
[Feature("progressbar", "overlay", 30, "Progress Bar", "SECTION_PROGRESS_BAR", Deps = new[] { "overlay" })]
public sealed class ProgressBarModule : QuartzFeature {
    public override void OnLoad() {
        foreach(string lang in new[] { "en-US", "ko-KR", "zh-CN" })
            Context.RegisterTranslations(typeof(ProgressBarModule), $"Quartz.Features.ProgressBar.Lang.{lang}.json");
        ProgressBarOverlay.EnsureConf();
        Quartz.Features.Overlay.SavedPositions.Register(new Quartz.Features.Overlay.PositionSource {
            Id = "progressbar",
            Name = static () => Quartz.Core.MainCore.Tr.Get("SECTION_PROGRESS_BAR", "Progress Bar"),
            Target = static () => ProgressBarOverlay.ConfMgr?.Data,
            Fields = [nameof(ProgressBarSettings.Anchor), nameof(ProgressBarSettings.AnchorClosest), nameof(ProgressBarSettings.OffsetX), nameof(ProgressBarSettings.TopOffset)],
            Applied = static () => { ProgressBarOverlay.Apply(); ProgressBarOverlay.Save(); },
        });
        FeatureMasters.Claim(ProgressBarOverlay.ConfMgr, ProgressBarOverlay.Conf.Enabled, static c => c.Enabled = true);
        Context.ReserveOverlayBand(ProgressBarOverlay.BandId, ProgressBarOverlay.BottomEdge);
        Context.RegisterRescalable("progressbar", ProgressBarOverlay.Rescale);
        Context.AddPage(new NavPage {
            Key = "overlay.progressbar", CategoryKey = "overlay", Order = 30,
            Title = "Progress Bar", LocaleKey = "SECTION_PROGRESS_BAR",
#if QUARTZ_CLASSIC_UI
            Build = PageProgressBar.Create,
#endif
            OwnScroll = true,
        });
        Context.RegisterImportHandler(new ProgressBarImport());
        Context.PatchAll();
        Context.OnModEnable("ProgressBarOverlay", () => ProgressBarOverlay.Initialize(Quartz.Core.MainCore.Root));
        Context.OnModDisable("ProgressBarOverlay", ProgressBarOverlay.Dispose);
    }
    public override void OnUnload() => ProgressBarOverlay.Dispose();
    public override void OnTick() => ProgressBarOverlay.Gate();
}
