using Quartz.UI.Nav;
namespace Quartz.Features.EffectRemover;
[Feature("effectremover", "visuals", 10, "Effect Remover", "SECTION_EFFECT_REMOVER")]
public sealed class EffectRemoverModule : QuartzFeature {
    public override void OnLoad() {
        foreach(string lang in new[] { "en-US", "ko-KR", "zh-CN" })
            Context.RegisterTranslations(typeof(EffectRemoverModule), $"Quartz.Features.EffectRemover.Lang.{lang}.json");
        EffectRemover.EnsureConf();
        FeatureMasters.Claim(EffectRemover.ConfMgr, EffectRemover.Conf.On, static c => c.On = true);
        Context.AddPage(new NavPage {
            Key = "visuals.effectremover",
            CategoryKey = "visuals",
            Order = 10,
            Title = "Effect Remover",
            LocaleKey = "SECTION_EFFECT_REMOVER",
#if QUARTZ_CLASSIC_UI
            Build = PageEffectRemover.Create,
#endif
            OwnScroll = true,
        });
        Context.RegisterImportHandler(new EffectRemoverImport());
        Context.PatchAll();
    }
    public override void OnEnable() {
        EffectRemover.FeatureActive = true;
        EffectRemover.RefreshEditorSaveButtons();
    }
    public override void OnDisable() {
        EffectRemover.FeatureActive = false;
        EffectRemover.RefreshEditorSaveButtons();
    }
    public override void OnUnload() {
        EffectRemover.FeatureActive = false;
        EffectRemover.RefreshEditorSaveButtons();
    }
}
