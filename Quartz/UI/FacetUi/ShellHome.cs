#if !IL2CPP
using System.Globalization;
using Facet;
using Quartz.Async;
using Quartz.Core;
using Quartz.Features;
using Quartz.IO;
using Quartz.Prism;
using Quartz.UI.Home;
using Quartz.UI.Nav;
using Quartz.Update;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
/// <summary>The new menu's Home: the classic page's update banner, counts, home cards and reset, plus quick switches for chosen
/// features and Edit layout.</summary>
internal static class ShellHome {
    internal const string SwitchesStore = "home.switches";
    // A card whose Lines throws is logged once: its row asks again on every refresh.
    private static readonly HashSet<string> failedCards = [];

    internal static void Build(VisualElement p) {
        Controls.PageHeader(p, "HOME", null, o => {
            o.Id = "menu-header";
            o.DescriptionText = HomeLine;
        });
        Banner(p);
        Stats(p);
        Cards(p);
        QuickSwitches(p);
        QuartzShell.LayoutRow(Controls.Card(p, null, o => o.VisibleWhen = () => PrismBridge.UiAvailable), "menu-edit-layout");
        Reset(p);
        ShellRows.Paragraph(p, "HOME_HINT").style.marginTop = Theme.For(p).Sizes.Gap;   // clear of the card over it
    }

    // An update waiting to be installed, or installed and waiting for a restart. UpdateService is followed only while shown:
    // the search index builds this page detached.
    private static void Banner(VisualElement p) {
        VisualElement card = Controls.Card(p, null, o => {
            o.Id = "menu-home-update";
            o.VisibleWhen = () => UpdateService.Status is UpdateStatus.Available or UpdateStatus.Installed;
        });
        VisualElement row = Ui.Row(card);
        Sizes sz = Theme.For(row).Sizes;
        row.style.minHeight = sz.RowHeight;
        row.style.paddingLeft = row.style.paddingRight = sz.Pad;
        foreach((string key, UpdateStatus status) in new[] { ("HOME_UPDATE_AVAILABLE", UpdateStatus.Available), ("HOME_UPDATE_INSTALLED", UpdateStatus.Installed) }) {
            Label text = Ui.Text(row, key);
            text.style.flexGrow = 1f;
            Controls.Hook(text, o => o.VisibleWhen = () => UpdateService.Status == status);
        }
        Button open = ShellRows.Primary(Ui.Btn(row, "HOME_UPDATE_OPEN", () => QuartzShell.Go(CorePages.SettingsPageKey)));
        open.name = "HOME_UPDATE_OPEN";
        Controls.Hook(open, o => o.VisibleWhen = () => UpdateService.Status == UpdateStatus.Available);
        Action changed = () => QuartzShell.Surface?.Refresh();
        Ui.WhileAttached(card, () => UpdateService.OnChanged += changed, () => UpdateService.OnChanged -= changed);
    }

    private static void Stats(VisualElement p) {
        VisualElement row = ShellRows.Pair(p);
        row.style.marginBottom = Theme.For(row).Sizes.Gap + 2.5f;   // the gap the cards under it keep between themselves
        Stat(row, "HOME_STAT_FEATURES", CorePages.FeaturesPageKey, () => FeatureService.Features.Count(h => h.Enabled) + "/" + FeatureService.Features.Count);
        Stat(row, "HOME_STAT_ADDONS", CorePages.AddonsPageKey, () => Quartz.Addons.AddonService.Addons.Count.ToString(CultureInfo.InvariantCulture));
        ShellRows.Apart(row);
    }

    private static readonly Look StatLook = new() { Text = Role.Text, HoverBg = Role.Row, PressedBg = Role.RowHover, FocusBorder = Role.Focus };

    // A count and what it counts; a click opens the page it is about.
    private static void Stat(VisualElement row, string key, string page, Func<string> count) {
        // A box in the panels' fill, the button over it clear until the pointer is on it: one shade for every card on the page.
        VisualElement box = Ui.Box(row);
        Sizes sz = Theme.For(box).Sizes;
        ShellRows.Half(box);
        box.style.height = 2f * sz.RowHeight;   // the button has children, so no text measure of its own
        box.style.backgroundColor = ClassicRows.PanelFill;
        Ui.SetRadius(box, sz.Radius);
        Button b = Ui.Btn(box, "", () => QuartzShell.Go(page));
        b.name = key;
        b.style.flexGrow = 1f;
        b.style.marginRight = 0f;
        b.style.alignItems = Align.FlexStart;
        b.style.justifyContent = Justify.Center;
        b.style.paddingLeft = sz.Line + sz.Pad;
        Ui.SetBorderWidth(b, 0f);
        Paint.Look(b, StatLook);
        Controls.Live(b, () => (object)count(), e => {
            e.pickingMode = PickingMode.Ignore;
            Ui.Text(e, count(), sz.Title, Role.Text, true).pickingMode = PickingMode.Ignore;
        });
        Ui.Muted(b, key).pickingMode = PickingMode.Ignore;
    }

    // Two to a row, as the classic page. A card with only a uGUI builder has nothing to draw here.
    private static void Cards(VisualElement p) {
        List<HomeCard> cards = [.. HomeRegistry.Visible().Where(c => c.Lines != null)];
        VisualElement row = null;
        for(int i = 0; i < cards.Count; i++) {
            HomeCard c = cards[i];
            if(i % 2 == 0) {
                row = ShellRows.Pair(p);
                row.style.marginBottom = 0f;   // a card keeps a gap under it already: with the row's too, these rows sat further apart
            }
            VisualElement half = Ui.Box(row);
            ShellRows.Half(half);
            VisualElement card = Controls.Card(half, QuartzShell.Label(c.LocaleKey, c.Title));
            ClassicSkin.TileCard(card);
            card.parent.style.flexGrow = 1f;   // as tall as its neighbour
            Controls.Live(card, () => StatusLines(c), e => {
                Label lines = Ui.Text(e, StatusLines(c), null, Role.Text, true);
                lines.name = "menu-status-" + c.Key + "-input";
                ShellRows.Wrapped(lines);
                ShellRows.PadText(lines);
            });
        }
        if(cards.Count % 2 == 1) {
            ShellRows.Half(Ui.Box(row));
            row!.name = "menu-home-odd";
        }
        for(int i = 0; i < p.childCount; i++)
            if(p[i].childCount == 2 && p[i].style.marginRight.value.value == -Theme.For(p).Sizes.Gap) ShellRows.Apart(p[i]);
    }

    private static void QuickSwitches(VisualElement p) {
        VisualElement quick = null;
        quick = Controls.Card(p, "MENU_QUICK_SWITCHES", o => o.Actions = new List<KeyValuePair<string, Action>> { new("MENU_EDIT", () => EditSwitches(quick)) });
        ClassicSkin.TileCard(quick);
        VisualElement grid = Controls.Tiles(quick, o => {
            o.Id = "menu-quick";
            o.Columns = 3;
        });
        foreach(string id in Chosen()) {
            FeatureService.Handle h = FeatureService.Find(id);
            ShellRows.NoEdge(Controls.Tile(grid, QuartzShell.Label(h.Info.NameKey, h.Name), QuartzShell.FeatureSwitch(id), o => {
                o.Id = "menu-switch-" + id;
                o.Open = () => QuartzShell.Go(NavRegistry.KeyFor(FeaturePages.StateFor(id)));
            }).Root);
        }
    }

    // What the last reset left to say. That it failed: the next build of the page forgets it. That it is done, and where the
    // settings from before it went: kept, as the restart it asks for is what ends it.
    private static bool resetFailed, resetDone;
    private static string resetBackup;

    private static void Reset(VisualElement p) {
        resetFailed = false;
        VisualElement card = Controls.Card(p, "HOME_RESET", o => o.Id = "menu-home-reset");
        ClassicSkin.TileCard(card);   // a panel, as the classic Home's is: its two buttons are not the page's main blocks
        ShellRows.PadText(ShellRows.Paragraph(card, "HOME_RESET_DESC"));
        Button[] reset = ShellRows.Buttons(card, new ShellRows.Btn("HOME_RESET_ALL", () => Reset(false), danger: true),
            new ShellRows.Btn("HOME_RESET_CLEAN", () => Reset(true), danger: true));
        // In a panel the buttons stand on the panel itself: a row's lighter fill read as a stray bar across its foot.
        VisualElement band = reset[0];
        while(band.parent != null && band.parent != card) band = band.parent;
        Paint.Forget(band);
        band.style.backgroundColor = Color.clear;
        ShellRows.Info(card, "HOME_RESET_FAILED", () => resetFailed, _ => QuartzHost.Translate("HOME_RESET_FAILED"), () => resetFailed, () => Role.Danger);
        ShellRows.Info(card, "HOME_RESET_DONE", () => resetBackup, file => file == null ? QuartzHost.Translate("HOME_RESET_DONE_BARE")
            : string.Format(CultureInfo.InvariantCulture, QuartzHost.Translate("HOME_RESET_DONE"), file), () => resetDone);
    }

    // A pump later; the window takes the reset scale, opacity and input block, and its pages the reset values.
    private static void Reset(bool clean) => QuartzShell.Do("home.reset:" + clean, () => MainThread.Enqueue(() => {
        resetFailed = !ProfileManager.ResetLive(clean);
        (resetDone, resetBackup) = (!resetFailed, ProfileManager.LastResetBackup);
        if(resetFailed) {
            MainCore.Log.Wrn($"[Menu] {(clean ? "clean" : "reset")} of the settings failed; see the lines above");
            QuartzShell.Surface?.Refresh();
            return;
        }
        QuartzShell.ApplyLook();
        if(QuartzShell.Surface != null) QuartzShell.Surface.BlocksGameInput = MainCore.Conf.BlockInputsWhileMenuOpen;
        QuartzShell.Changed();
    }));

    private static string HomeLine() => string.Format(CultureInfo.InvariantCulture,
        QuartzHost.Text("MENU_HOME_LINE", "Profile: {0}"), ProfileManager.Active);   // the title bar has the version, the cards the count

    private static string StatusLines(HomeCard c) {
        try {
            return string.Join("\n", c.Lines());
        } catch(Exception e) {
            if(failedCards.Add(c.Key)) MainCore.Log.Err($"[Home] card '{c.Key}' lines threw: {e}");
            else Diag.Ignore(e);
            return QuartzHost.Text("HOME_CARD_FAILED", "This card failed to build — see the log.");
        }
    }

    private static List<string> Chosen() =>
        ShellModel.ParseSwitches(QuartzHost.Host.Read(SwitchesStore), [.. FeatureService.Features.Select(h => h.Id)]);

    // Every feature, on when chosen. A pick only writes the list: rebuilding Home under the popup would close it, so Home follows on close.
    private static void EditSwitches(VisualElement anchor) => Popup.Open(anchor, content => {
        content.style.width = anchor.layout.width;   // the tiles share out the popup's width, so it needs one
        VisualElement grid = Controls.Tiles(content, o => o.Columns = 3);
        List<string> chosen = Chosen();   // once, here: the tiles' getters run on every refresh
        foreach(FeatureService.Handle h in FeatureService.Features) {
            string id = h.Id;
            ShellRows.NoEdge(Controls.Tile(grid, QuartzShell.Label(h.Info.NameKey, h.Name), Bind.To(() => chosen.Contains(id), on => Choose(chosen, id, on)), o => {
                o.Id = "menu-pick-" + id;
                o.Switch = false;
            }).Root);
        }
    }, QuartzShell.Changed);

    private static void Choose(List<string> ids, string id, bool on) {
        ids.Remove(id);
        if(on) ids.Add(id);
        QuartzHost.Host.Write(SwitchesStore, ShellModel.FormatSwitches(ids));
    }
}
#endif
