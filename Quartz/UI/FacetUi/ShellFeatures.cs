#if !IL2CPP
using System.Globalization;
using Facet;
using Quartz.Core;
using Quartz.Features;
using Quartz.Utility;
using Quartz.UI.Nav;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
/// <summary>The new menu's Features page: a filter toolbar, then a card of switch tiles for each togglable category.</summary>
internal static class ShellFeatures {
    // One tile's search text, normalised once per query or language, not on every refresh.
    private sealed class Entry {
        internal FeatureService.Handle Handle;
        internal NavCategory Category;
        internal int Seen = -1;
        internal string Haystack;
    }

    private static readonly string[] Chips = ["FEATURES_CHIP_ALL", "FEATURES_CHIP_ON", "FEATURES_CHIP_OFF"];
    private static string query = "", normQuery = "", lang, trLang, typed;
    // The toolbar's field, read by Sync on every refresh: the CI stubs cannot declare a UI Toolkit event (stubs/README.md),
    // so its text is polled rather than heard.
    private static TextField field;
    private static int generation;

    /// <summary>The filter text, kept for the session.</summary>
    internal static string Query {
        get => query;
        set {
            query = value ?? "";
            lang = null;   // the next read normalises it again
        }
    }

    /// <summary>0 all, 1 on, 2 off.</summary>
    internal static int Chip { get; set; }

    internal static void Build(VisualElement p) {
        Controls.PageHeader(p, "FEATURES", null, o => {
            o.Id = "menu-header";
            o.DescriptionText = Line;
        });
        ShellRows.Paragraph(p, "FEATURES_PAGE_HINT");
        Toolbar(p);
        foreach(NavCategory c in FeatureCategories.Togglable()) {
            List<FeatureService.Handle> features = FeatureCategories.In(c.Key);
            List<Entry> entries = [.. features.Select(h => new Entry { Handle = h, Category = c })];
            VisualElement card = Controls.Card(p, QuartzShell.Label(c.LocaleKey, c.Title), o => {
                o.Id = "menu-features-card-" + c.Key;
                // An addon's category can have no features of its own: it is there only to be hidden.
                if(features.Count > 0) o.NoteText = () => features.Count(h => h.Enabled) + " / " + features.Count;
                o.VisibleWhen = features.Count > 0 ? () => entries.Any(Matches) : Unfiltered;
            });
            TitleButton(card.parent, c);
            if(features.Count == 0) continue;
            ClassicSkin.TileCard(card);
            VisualElement grid = Controls.Tiles(card, o => o.Columns = 5);
            foreach(Entry e in entries) Tile(grid, e);
        }
    }

    // The card's title as a button: lit while the category is on the sidebar, and a click hides or shows it there.
    private static void TitleButton(VisualElement card, NavCategory c) {
        VisualElement head = card[0];
        string key = c.Key;
        Button b = Ui.Btn(head, "", () => {
            FeatureCategories.SetEnabled(key, !FeatureCategories.IsEnabled(key));
            QuartzShell.Changed();   // the page is built again, which turns the button over
        });
        b.name = "menu-features-title-" + key;
        head.Insert(0, b);
        Sizes sz = Theme.For(b).Sizes;
        b.style.flexDirection = FlexDirection.Row;
        b.style.alignItems = Align.Center;
        b.style.height = sz.RowHeight - 2f * sz.Gap;   // it has children, so no text measure of its own
        b.style.paddingLeft = b.style.paddingRight = 2f * sz.Gap;
        b.style.paddingTop = b.style.paddingBottom = 0f;   // the fixed height is the title's room: a button's own padding cut the text in half
        if((key == "others" ? MainCore.Spr.Get(Resource.UISprite.Sparkles128) : QuartzShell.CategoryIcon(c)) is { } sprite) {
            VisualElement icon = Ui.Box(b);
            icon.pickingMode = PickingMode.Ignore;
            icon.style.width = icon.style.height = sz.Icon;
            icon.style.marginRight = sz.Gap;
            icon.style.backgroundImage = Background.FromSprite(sprite);
            Paint.Tint(icon, Role.Text);
        }
        Label title = (Label)head[1];
        b.Add(title);
        title.style.flexGrow = 0f;
        title.style.flexShrink = 0f;
        title.pickingMode = PickingMode.Ignore;
        VisualElement gap = Ui.Box();   // the count stays at the right edge
        gap.style.flexGrow = 1f;
        head.Insert(1, gap);
        bool shown = FeatureCategories.IsEnabled(key);
        Paint.Fg(title, shown ? Role.Text : Role.TextMuted);
        if(!shown) b.style.opacity = 0.6f;
        Words.Tip(b, "DESC_FEATURES_CATEGORY");
    }

    // A click switches the feature; its gear, there while the feature is loaded, opens its settings.
    private static void Tile(VisualElement grid, Entry e) {
        FeatureService.Handle h = e.Handle;
        string id = h.Id, desc = "FEATURE_DESC_" + id.ToUpperInvariant();
        bool described = MainCore.Tr.HasKeyForLanguage(desc, "en-US");
        VisualElement tile = Controls.Tile(grid, QuartzShell.Label(h.Info.NameKey, h.Name), QuartzShell.FeatureSwitch(id), o => {
            o.Id = "menu-feature-" + id;
            o.Switch = false;
            o.TooltipText = () => h.Error ?? (described ? QuartzHost.Translate(desc) : null);
            o.VisibleWhen = () => Matches(e);
        }).Root;
        ShellRows.NoEdge(tile);
        Button gear = Ui.IconButton(tile, Background.FromSprite(MainCore.Spr.Get(Resource.UISprite.Gear128)), null,
            () => QuartzShell.Go(NavRegistry.KeyFor(FeaturePages.StateFor(id))));
        gear.name = "menu-feature-" + id + "-open";
        gear.style.flexShrink = 0f;
        // The whole right end of the tile opens the settings: a click that just misses a small gear would switch the feature off.
        gear.style.alignSelf = Align.Stretch;
        gear.style.minWidth = 48f;
        gear.style.marginRight = 0f;
        Controls.Hook(gear, o => o.VisibleWhen = () => h.Loaded && NavRegistry.KeyFor(FeaturePages.StateFor(id)) != null);
        // A failed feature is marked in red; its tooltip says why.
        Label error = Ui.Text(tile, "!", null, Role.Danger, true);
        error.style.marginRight = Theme.For(error).Sizes.Gap;
        error.pickingMode = PickingMode.Ignore;
        error.PlaceBehind(gear);
        Controls.Hook(error, o => o.VisibleWhen = () => h.Error != null);
    }

    // The filter and its chips on one row, on the cards' edges: the field takes whatever width the chips leave. It filters
    // as it is typed, as the classic page's does, on the refresh after.
    private static void Toolbar(VisualElement p) {
        VisualElement bar = Ui.Row(p);
        bar.name = "menu-features-toolbar";
        Sizes sz = Theme.For(bar).Sizes;
        bar.style.minHeight = sz.RowHeight;
        bar.style.marginBottom = 2f * sz.Gap;
        // Its name is the words in the empty field, as the classic page's are. Sync reads what is typed.
        TextField f = Ui.Search(bar, _ => { }, "FEATURES_FILTER");
        f.name = "menu-features-query";
        f.SetValueWithoutNotify(Query);
        for(VisualElement e = f; e != null && e != bar; e = e.parent) {
            e.style.flexGrow = 1f;
            e.style.flexShrink = 1f;
            e.style.minWidth = 0f;
            e.style.maxWidth = StyleKeyword.None;   // Facet's search box stops at a toolbar's width
            e.style.width = StyleKeyword.Auto;
        }
        if(p.panel != null) (field, typed) = (f, Query);   // on screen: the search index builds a throwaway page too
        var chips = new List<Button>();
        for(int i = 0; i < Chips.Length; i++) {
            int chip = i;
            Button b = Ui.Btn(bar, Chips[i], () => {
                Chip = chip;
                for(int j = 0; j < chips.Count; j++) Paint.Select(chips[j], j == chip);
            });
            b.name = "menu-features-chip-" + i;
            b.style.marginLeft = sz.Gap;   // the gap goes before a chip: the last ends on the cards' right edge
            b.style.marginRight = 0f;
            Paint.Select(b, i == Chip);
            chips.Add(b);
        }
    }

    private static string Line() => string.Format(CultureInfo.InvariantCulture,
        QuartzHost.Text("FEATURES_LINE", "{0} of {1} on"),
        FeatureService.Features.Count(h => h.Enabled), FeatureService.Features.Count);

    // The query follows the field, its initials form the settings' language and the haystacks the translator's, which can land
    // later (it loads): a change of any renormalises.
    private static void Sync() {
        if(field != null && field.value != typed) Query = typed = field.value;
        string now = MainCore.Conf.Language, tr = MainCore.Tr.Language;
        if(now == lang && tr == trLang) return;
        lang = now;
        trLang = tr;
        normQuery = Norm(query);
        generation++;
    }

    private static string Norm(string text) => StringUtils.ForQuery(text, MainCore.Conf.Language);

    private static bool Unfiltered() {
        Sync();
        return string.IsNullOrWhiteSpace(normQuery) && Chip == 0;
    }

    // Asked for every tile on every refresh: the haystack is built only when the query or language changed.
    private static bool Matches(Entry e) {
        Sync();
        if(Chip != 0 && (Chip == 1) != e.Handle.Enabled) return false;
        if(string.IsNullOrWhiteSpace(normQuery)) return true;
        if(e.Seen != generation) {
            // Translated now, not when the page was built: the language can change under a built page.
            e.Haystack = Norm(MainCore.Tr.Get(e.Category.LocaleKey, e.Category.Title) + " "
                + MainCore.Tr.Get(e.Handle.Info.NameKey, e.Handle.Name) + " " + e.Handle.Id);
            e.Seen = generation;
        }
        return e.Haystack.Contains(normQuery);
    }
}
#endif
