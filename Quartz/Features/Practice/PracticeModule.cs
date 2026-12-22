using Quartz.UI.Nav;
namespace Quartz.Features.Practice;
[Feature("practice", "gameplay", 60, "Practice Difficulty", "SECTION_PRACTICE_DIFFICULTY", Deps = new[] { "overlay" })]
public sealed class PracticeModule : QuartzFeature {
    public override void OnLoad() {
        foreach(string lang in new[] { "en-US", "ko-KR", "zh-CN" })
            Context.RegisterTranslations(typeof(PracticeModule), $"Quartz.Features.Practice.Lang.{lang}.json");
        PracticeDifficulty.EnsureConf();
        Quartz.Features.Overlay.SavedPositions.Register(new Quartz.Features.Overlay.PositionSource {
            Id = "practice",
            Name = static () => Quartz.Core.MainCore.Tr.Get("SECTION_PRACTICE_DIFFICULTY", "Practice Difficulty"),
            Target = static () => PracticeDifficulty.Conf,
            Fields = [nameof(PracticeSettings.OffsetX), nameof(PracticeSettings.OffsetY)],
            Applied = static () => { PracticeOverlay.Apply(); PracticeDifficulty.Save(); },
        });
        FeatureMasters.Claim(PracticeDifficulty.ConfMgr, PracticeDifficulty.Conf.Enabled, static c => c.Enabled = true);
        Context.AddPage(new NavPage {
            Key = "gameplay.practice",
            CategoryKey = "gameplay",
            Order = 60,
            Title = "Practice Difficulty",
            LocaleKey = "SECTION_PRACTICE_DIFFICULTY",
#if QUARTZ_CLASSIC_UI
            Build = PagePractice.Create,
#endif
            OwnScroll = true,
        });
        Context.PatchAll();
        Context.OnModEnable("PracticeOverlay", () => PracticeOverlay.Initialize(Quartz.Core.MainCore.Root));
        Context.OnModDisable("PracticeOverlay", PracticeOverlay.Dispose);
    }
    public override void OnUnload() => PracticeOverlay.Dispose();
    public override void OnTick() => PracticeOverlay.Gate();
}
