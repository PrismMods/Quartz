using Quartz.UI.Nav;
namespace Quartz.Features.BugFixes;
[Feature("bugfixes", "tweaks", 30, "Bug Fixes", "SECTION_BUG_FIXES")]
public sealed class BugFixesModule : QuartzFeature {
    public override void OnLoad() {
        foreach(string lang in new[] { "en-US", "ko-KR", "zh-CN" })
            Context.RegisterTranslations(typeof(BugFixesModule), $"Quartz.Features.BugFixes.Lang.{lang}.json");
        BugFixes.EnsureConf();
        Context.AddPage(new NavPage {
            Key = "tweaks.bugfixes",
            CategoryKey = "tweaks",
            Order = 30,
            Title = "Bug Fixes",
            LocaleKey = "SECTION_BUG_FIXES",
#if QUARTZ_CLASSIC_UI
            Build = PageBugFixes.Create,
#endif
            OwnScroll = true,
        });
        Context.PatchAll();
    }
}
