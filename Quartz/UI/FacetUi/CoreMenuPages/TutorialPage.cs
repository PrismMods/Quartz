#if !IL2CPP
using Facet;
using Quartz.Core;
using Quartz.Features;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi.CoreMenuPages;
/// <summary>The tours, two to a row as the classic page: whether each was taken, what it shows, and Start.</summary>
internal static class TutorialPage {
    internal static void Build(VisualElement p) {
        QuartzShell.Header(p, "TUTORIAL", null, () => QuartzHost.Translate("TUTORIAL_INTRO"));
        ShellRows.Toggle(Controls.Card(p, null), "TOUR_PAGE_TIPS", "tour_page_tips", Bind.To(() => MainCore.Conf.PageTips, v => MainCore.Conf.PageTips = v),
            null, () => MainCore.ConfMgr.RequestSave(), o => {
                o.Default = true;
                o.Tooltip = "DESC_TOUR_PAGE_TIPS";
            });
        Tours.Tour[] shown = [.. Tours.All.Where(Tours.Exists)];
        VisualElement row = null;
        for(int i = 0; i < shown.Length; i++) {
            if(i % 2 == 0) row = ShellRows.Pair(p);
            Card(row, shown[i]);
        }
        if(shown.Length % 2 == 1) ShellRows.Half(Ui.Box(row));
        for(int i = 0; i < p.childCount; i++)
            if(p[i].childCount == 2 && p[i].style.marginRight.value.value == -Theme.For(p).Sizes.Gap) ShellRows.Apart(p[i]);
        ShellRows.Buttons(Controls.Card(p, null), new ShellRows.Btn("TOUR_RESET", () => {
            Tours.ResetProgress();
            QuartzShell.Surface?.Refresh();
        }, "DESC_TOUR_RESET", danger: true));
    }

    private static void Card(VisualElement row, Tours.Tour t) {
        VisualElement half = Ui.Box(row);
        ShellRows.Half(half);
        VisualElement card = Controls.Card(half, t.Key + "_TITLE", o => {
            o.Id = "menu-tour-" + t.Id;
            o.NoteText = () => QuartzHost.Translate(Tours.Done(t.Id) ? "TOUR_STATUS_DONE" : "TOUR_STATUS_NEW");
        });
        ClassicSkin.TileCard(card);   // a panel each: eight Start blocks across the page would be a wall of red
        card.parent.style.flexGrow = 1f;
        card.style.flexGrow = 1f;
        ShellRows.PadText(ShellRows.Paragraph(card, t.Key + "_DESC"));
        Controls.Live(card, () => Tours.Ready(t), box => {
            if(Tours.Ready(t)) return;
            string name = t.Feature != null && FeatureService.Find(t.Feature) is { } h ? MainCore.Tr.Get(h.Info.NameKey, h.Name) : null;
            Label why = ShellRows.Wrapped(Ui.Muted(box, name == null ? QuartzHost.Translate("TOUR_NEEDS_PAGE")
                : string.Format(QuartzHost.Translate("TOUR_NEEDS_FEATURE"), name), true));
            ShellRows.PadText(why);
        });
        VisualElement gap = Ui.Box(card);   // Start sits at the bottom of the taller neighbour's height
        gap.style.flexGrow = 1f;
        Button start = ShellRows.Primary(Controls.Action(card, "", "TOUR_CARD_START", () => Tours.Start(t), o => {
            o.Id = "menu-tour-start-" + t.Id;
            o.EnabledWhen = () => Tours.Ready(t);
        }));
        // On the panel itself: a row's lighter fill stopped short of the card's foot and left a stripe under it.
        VisualElement band = start;
        while(band.parent != null && band.parent != card) band = band.parent;
        Paint.Forget(band);
        band.style.backgroundColor = UnityEngine.Color.clear;
    }
}
#endif
