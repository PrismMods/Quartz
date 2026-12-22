using Quartz.UI.Nav;
namespace Quartz.Features.Judgement;
[Feature("judgement", "overlay", 50, "Judgement", "SECTION_JUDGEMENT", Deps = new[] { "overlay" })]
public sealed class JudgementModule : QuartzFeature {
    public override void OnLoad() {
        foreach(string lang in new[] { "en-US", "ko-KR", "zh-CN" })
            Context.RegisterTranslations(typeof(JudgementModule), $"Quartz.Features.Judgement.Lang.{lang}.json");
        JudgementOverlay.EnsureConf();
        Quartz.Features.Overlay.SavedPositions.Register(new Quartz.Features.Overlay.PositionSource {
            Id = "judgement",
            Name = static () => Quartz.Core.MainCore.Tr.Get("SECTION_JUDGEMENT", "Judgement"),
            Target = static () => JudgementOverlay.ConfMgr?.Data,
            Fields = [nameof(JudgementSettings.Anchor), nameof(JudgementSettings.AnchorClosest), nameof(JudgementSettings.OffsetX), nameof(JudgementSettings.OffsetY)],
            Applied = static () => { JudgementOverlay.Apply(); JudgementOverlay.Save(); },
        });
        FeatureMasters.Claim(JudgementOverlay.ConfMgr, JudgementOverlay.Conf.Enabled, static c => c.Enabled = true);
        Context.RegisterRescalable("judgement", JudgementOverlay.Rescale);
        Context.AddPage(new NavPage {
            Key = "overlay.judgement", CategoryKey = "overlay", Order = 50,
            Title = "Judgement", LocaleKey = "SECTION_JUDGEMENT",
#if QUARTZ_CLASSIC_UI
            Build = PageJudgement.Create,
#endif
            OwnScroll = true,
        });
        Context.RegisterImportHandler(new JudgementImport());
        Context.PatchAll();
        Context.OnModEnable("JudgementOverlay", () => JudgementOverlay.Initialize(Quartz.Core.MainCore.Root));
        Context.OnModDisable("JudgementOverlay", JudgementOverlay.Dispose);
    }
    public override void OnUnload() => JudgementOverlay.Dispose();
    public override void OnTick() => JudgementOverlay.Gate();
}
