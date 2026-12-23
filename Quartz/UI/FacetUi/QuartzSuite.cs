#if !IL2CPP && !QUARTZ_KEYVIEWER
using Quartz.Core;
using Quartz.Features;
using Quartz.Prism;
using Quartz.Resource;
using Quartz.UI.Nav;
using UnityEngine.UIElements;
using SuiteAdapter = PrismLib.UI.Toolkit.SuiteAdapter;
using SuiteCategory = PrismLib.UI.Toolkit.SuiteCategory;
using SuitePage = PrismLib.UI.Toolkit.SuitePage;
namespace Quartz.UI.FacetUi;
/// <summary>
/// What Quartz gives PrismLib.UI's suite shell: NavRegistry's categories and pages, Quartz's look settings and the
/// classic menu's hand-off. The one Quartz class that names a shell type; QuartzShell builds it behind its NoInlining
/// doors only, after FacetBridge.MenuAvailable().
/// </summary>
internal sealed class QuartzSuite : SuiteAdapter {
    public override Facet.Host Host => QuartzHost.Host;
    public override string WindowId => QuartzShell.WindowId;
    public override string Title => "QUARTZ";
    public override string Version => Info.DisplayVersion;   // the title bar shows it, and its Report form sends it
    public override string HomePage => CorePages.HomePageKey;
    public override Background? Logo => Background.FromSprite(MainCore.Spr.Get(UISprite.QuartzLogo));
    public override float RailWidth => 160f;
    public override int Revision => NavRegistry.Version;

    // One object per category, brought up to date on each call: the shell keeps the ones it filled the rail with, and a feature
    // switched on or off changes how many pages a category has, so whether it needs a tab row.
    private readonly Dictionary<string, SuiteCategory> categories = [];

    public override IList<SuiteCategory> Categories() => [.. NavRegistry.AllCategories.Select(c => {
        if(!categories.TryGetValue(c.Key, out SuiteCategory s)) categories[c.Key] = s = New(c);
        s.Label = QuartzShell.Label(c.LocaleKey, c.Title);
        s.Tabs = NavRegistry.ShowsSubmenu(c);
        return s;
    })];

    private static SuiteCategory New(NavCategory c) => new() {
        Key = c.Key,
        Icon = QuartzShell.CategoryIcon(c) is { } icon ? Background.FromSprite(icon) : default,   // the rail draws a fixed square: IconScale has no say
        Group = ShellModel.RailGroup(c.Key),
        Visible = () => c.IsVisible && NavRegistry.PagesIn(c.Key).Count > 0,
        Pages = () => NavRegistry.PagesIn(c.Key).Select(pg => new SuitePage {
            Key = pg.Key,
            Label = QuartzShell.Label(pg.LocaleKey, pg.Title),
            Feature = FeaturePages.FeatureOf(pg),
            Visible = pg.Visible,
        }).ToList(),
    };

    private string built;

    public override void BuildPage(VisualElement panel, SuitePage page) {
        NavPage pg = NavRegistry.ByKey(page.Key);
        if(pg == null) return;
        // Facet workaround: every page shares one scroll view, and Nav.Go leaves it where the last page was scrolled to.
        if(built != page.Key && panel.GetFirstAncestorOfType<ScrollView>() is { } scroll) scroll.scrollOffset = UnityEngine.Vector2.zero;
        built = page.Key;
        if(QuartzShell.PoweredOff && pg.Key != CorePages.SettingsPageKey) QuartzShell.Inactive(panel);
        else if(QuartzShell.BuilderFor(pg) is { } build) build(panel);
        else QuartzShell.Undrawable(panel, pg);
        ClassicSkin.Polish(panel);
    }

    public override IEnumerable<Facet.SearchIndex.Entry> SearchRows() => OverlayPages.PanelsList.SearchRows();
    public override string Key(string id, string english) => id switch {
        "suite.search" => UnityEngine.Application.platform is UnityEngine.RuntimePlatform.OSXPlayer or UnityEngine.RuntimePlatform.OSXEditor ? "MENU_SEARCH_MAC" : "MENU_SEARCH",
        "suite.power.confirm" => "MENU_POWER_CONFIRM",
        "suite.power" => "MENU_POWER_TIP",
        "suite.power.off" => "MENU_POWER_OFF",
        "suite.power.on" => "MENU_POWER_ON",
        "suite.sidebar" => "MENU_SIDEBAR",
        "suite.sidebar.tip" => "MENU_SIDEBAR_TIP",
        "suite.sidebar.toggle" => "MENU_SIDEBAR_TOGGLE",
        "suite.sidebar.shown" => "MENU_SIDEBAR_SHOWN",
        "suite.sidebar.hidden" => "MENU_SIDEBAR_HIDDEN",
        "suite.smooth" => "SMOOTH_SCROLL",
        "suite.smooth.tip" => "DESC_SMOOTH_SCROLL",
        "suite.animation" => "MENU_ANIM",
        "suite.animation.open" => "MENU_OPEN_PRISM",
        "suite.scroll" => "SCROLL_SPEED",
        "suite.classic.menu" => "MENU_CLASSIC_MENU",
        "suite.classic.page" => "MENU_CLASSIC_PAGE",
        "suite.classic.open" => "MENU_CLASSIC_OPEN",
        "suite.layout.hint" => "MENU_LAYOUT_HINT",
        "suite.layout.edit" => "MENU_EDIT_LAYOUT",
        _ => english,
    };

    public override float Scale => MainCore.Conf.UIScale / 0.85f * QuartzShell.BaseScale;
    public override float Opacity => MainCore.Conf.PanelOpacity;
    public override bool BlockInput => MainCore.Conf.BlockInputsWhileMenuOpen;
    public override bool KeepEscape => Keybind.Capturing;
    public override bool CanEditLayout => PrismBridge.UiAvailable;
    public override Facet.Bind<bool> Master => QuartzShell.Power;
    public override string MasterLabel => "MENU_POWER";
    public override Background? MasterIcon => Background.FromSprite(MainCore.Spr.Get(UISprite.Power128));

    public override void OpenLayoutEditor() => PrismBridge.OpenLayoutEditor();
    public override bool LayoutEditorShowing => UICore.IsArranging || LayoutEditorProbe.Shown();
}
#endif
