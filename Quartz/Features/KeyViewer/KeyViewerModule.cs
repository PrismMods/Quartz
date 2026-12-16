using Quartz.UI.Nav;
namespace Quartz.Features.KeyViewer;
[Feature("keyviewer", "overlay", 20, "Key Viewer", "SECTION_KEY_VIEWER", Deps = new[] { "overlay" })]
public sealed class KeyViewerModule : QuartzFeature {
    private Action<UnityEngine.KeyCode, bool> hookHandler;
    public override void OnLoad() {
        foreach(string lang in new[] { "en-US", "ko-KR", "zh-CN" })
            Context.RegisterTranslations(typeof(KeyViewerModule), $"Quartz.Features.KeyViewer.Lang.{lang}.json");
        KeyViewerOverlay.EnsureConf();
        Quartz.Features.Overlay.SavedPositions.Register(new Quartz.Features.Overlay.PositionSource {
            Id = "keyviewer",
            Name = static () => Quartz.Core.MainCore.Tr.Get("SECTION_KEY_VIEWER", "Key Viewer"),
            Target = static () => KeyViewerOverlay.Conf,
            Fields = [nameof(KeyViewerSettings.DmAnchor), nameof(KeyViewerSettings.DmAnchorClosest), nameof(KeyViewerSettings.DmOffsetX), nameof(KeyViewerSettings.DmOffsetY), nameof(KeyViewerSettings.DmScale), nameof(KeyViewerSettings.DmFootOffsetX), nameof(KeyViewerSettings.DmFootOffsetY), nameof(KeyViewerSettings.DmFootScale), nameof(KeyViewerSettings.DmFootRotation), nameof(KeyViewerSettings.DmFootPlaced), nameof(KeyViewerSettings.DmFootRelative)],
            Applied = static () => { KeyViewerOverlay.Save(); KeyViewerOverlay.Rebuild(); },
        });
        FeatureMasters.Claim(KeyViewerOverlay.ConfMgr, KeyViewerOverlay.Conf.Enabled, static c => c.Enabled = true);
        Layout.KvStore.RegisterHandle();
        hookHandler = KvInputQueue.Push;
        Quartz.Game.HookKeys.KeyEvent += hookHandler;
        Context.RegisterRescalable("keyviewer", KeyViewerOverlay.Rescale);
        Context.AddPage(new NavPage {
            Key = "overlay.keyviewer",
            CategoryKey = "overlay",
            Order = 20,
            Title = "Key Viewer",
            LocaleKey = "SECTION_KEY_VIEWER",
            Build = PageKeyViewer.Create,
            OwnScroll = true,
        });
        Context.AddHomeCard(new Quartz.UI.Home.HomeCard {
            Key = "keyviewer.home",
            Title = "Key Viewer",
            LocaleKey = "SECTION_KEY_VIEWER",
            Order = 10,
            Build = body => {
                KeyViewerOverlay.EnsureConf();
                KeyViewerSettings conf = KeyViewerOverlay.Conf;
                if(conf == null) return;
                Quartz.UI.Home.HomeUI.Line(body, conf.Enabled
                    ? Quartz.Core.MainCore.Tr.Get("KVI_HOME_ON", "Showing during play")
                    : Quartz.Core.MainCore.Tr.Get("KVI_HOME_OFF", "Hidden"));
                Quartz.UI.Home.HomeUI.Line(body, string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    Quartz.Core.MainCore.Tr.Get("KVI_HOME_RAIN", "Rain {0} · speed {1:0} px/s"),
                    conf.RainEnabled
                        ? Quartz.Core.MainCore.Tr.Get("KVI_HOME_ON", "on")
                        : Quartz.Core.MainCore.Tr.Get("KVI_HOME_OFF", "off"),
                    conf.DmNoteSpeed));
            },
        });
        KvQuickTour.Register();
        Context.RegisterImportHandler(new KeyViewerImport());
        Context.PatchAll();
        Context.OnModEnable("KeyViewerOverlay", () => KeyViewerOverlay.Initialize(Quartz.Core.MainCore.Root));
        Context.OnModDisable("KeyViewerOverlay", KeyViewerOverlay.Dispose);
    }
    public override void OnUnload() {
        if(hookHandler != null) {
            Quartz.Game.HookKeys.KeyEvent -= hookHandler;
            hookHandler = null;
        }
        Layout.KvStore.UnregisterHandle();
        KeyViewerOverlay.Dispose();
    }
}
