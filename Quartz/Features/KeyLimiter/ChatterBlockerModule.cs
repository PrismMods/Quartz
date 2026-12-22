using Quartz.UI.Nav;
namespace Quartz.Features.KeyLimiter;
// Shares Key Limiter's folder and input filter, but switches on and off on its own; no patches of its own to claim.
[Feature("chatterblocker", "gameplay", 20, "Keyboard Chatter Blocker", "SECTION_KEYBOARD_CHATTER_BLOCKER", Patches = new string[0])]
public sealed class ChatterBlockerModule : QuartzFeature {
    public override void OnLoad() {
        foreach(string lang in new[] { "en-US", "ko-KR", "zh-CN" })
            Context.RegisterTranslations(typeof(ChatterBlockerModule), $"Quartz.Features.KeyLimiter.Lang.{lang}.json");
        ChatterBlocker.EnsureConf();
        // Also starts the ticker that notices released keys.
        KeyLimiter.EnsureConf();
        FeatureMasters.Claim(ChatterBlocker.ConfMgr, ChatterBlocker.Conf.Enabled, static c => c.Enabled = true);
        Context.AddPage(new NavPage {
            Key = "gameplay.chatter",
            CategoryKey = "gameplay",
            Order = 20,
            Title = "Keyboard Chatter Blocker",
            LocaleKey = "SECTION_KEYBOARD_CHATTER_BLOCKER",
#if QUARTZ_CLASSIC_UI
            Build = PageKeyLimiter.ChatterBlockerPage,
#endif
            OwnScroll = true,
        });
        Context.RegisterImportHandler(new ChatterBlockerImport());
    }
    public override void OnEnable() => ChatterBlocker.FeatureActive = true;
    public override void OnDisable() => ChatterBlocker.FeatureActive = false;
}
