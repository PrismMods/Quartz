using Quartz.Core;
using Quartz.UI.Generator;
using Quartz.UI.Home;
using Quartz.UI.Nav;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Tour;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
namespace Quartz.UI.Factory.Page;
internal static class PageTutorial {
    private sealed class Entry {
        public TourDef Def;
        public TextMeshProUGUI Status;
        public TextMeshProUGUI Hint;
        public UIButton Start;
    }
    private static readonly List<Entry> entries = [];
    public static void Create(RectTransform parent) {
        entries.Clear();
        RectTransform content = PageFactory.CreateScrollablePage(parent);
        GenerateUI.Localize(GenerateUI.AddTextH1(GenerateUI.Row(content.transform)), "TUTORIAL", "Tutorial");
        TextMeshProUGUI intro = GenerateUI.AddMutedText(GenerateUI.Row(content.transform, 30f), 17f, 0.5f, true);
        GenerateUI.WrapGrow(intro);
        GenerateUI.Localize(intro, "TUTORIAL_INTRO",
            "Short guided tours, one part of Quartz at a time. Skip or Esc ends a tour whenever you like.");
        GenerateUI.ToggleTip(
            content.transform, true, MainCore.Conf.PageTips,
            static v => {
                MainCore.Conf.PageTips = v;
                MainCore.ConfMgr.RequestSave();
            },
            "Show Page Tips", "tour_page_tips",
            "The first time you open a page, a short tour of it starts by itself. Turn this off to stop them."
        );
        List<TourDef> shown = [];
        foreach(TourDef def in TourCatalog.All)
            if(TourCatalog.Exists(def)) shown.Add(def);
        for(int i = 0; i < shown.Count; i += 2) {
            RectTransform grid = HomeUI.Grid(content.transform);
            Card(grid, shown[i]);
            if(i + 1 < shown.Count) Card(grid, shown[i + 1]);
            else HomeUI.Spacer(grid);
        }
        RectTransform resetRow = GenerateUI.Row(content.transform, 56f);
        GenerateUI.ButtonRow(resetRow);
        UIButton reset = GenerateUI.Button(resetRow, null, "Reset Tutorial Progress", "tour_reset", 0f).SetSecondary();
        GenerateUI.FixWidth(reset, 300f);
        reset.Rect.AddToolTip("DESC_TOUR_RESET", "Marks every tour as not taken, so page tips show again. Hold to confirm.");
        HoldToConfirm.Attach(reset, static () => {
            TourCatalog.ResetProgress();
            Refresh();
        });
        TourRunner.Ended -= Refresh;
        TourRunner.Ended += Refresh;
        MenuFactory.OnStateChanged -= OnState;
        MenuFactory.OnStateChanged += OnState;
        Refresh();
    }
    private static void Card(Transform grid, TourDef def) {
        Transform card = HomeUI.Card(grid, MainCore.Tr.Get(def.TitleKey, def.Title));
        card.name = "Tour_" + def.Id;
        Entry entry = new() { Def = def };
        entry.Status = HomeUI.Line(card, "");
        HomeUI.Paragraph(card, MainCore.Tr.Get(def.DescriptionKey, def.Description), 24f);
        entry.Hint = HomeUI.Line(card, "");
        RectTransform row = GenerateUI.Row(card, 50f);
        GenerateUI.ButtonRow(row);
        entry.Start = GenerateUI.Button(row, () => TourCatalog.Start(def), MainCore.Tr.Get("TOUR_CARD_START", "Start"), null, 0f);
        GenerateUI.FixWidth(entry.Start, 150f);
        entries.Add(entry);
    }
    private static void OnState(int state) {
        if(state == NavRegistry.StateFor(CorePages.TutorialPageKey)) Refresh();
    }
    private static void Refresh() {
        foreach(Entry entry in entries) {
            if(entry.Status == null || entry.Hint == null) continue;
            bool done = TourCatalog.Done(entry.Def.Id);
            bool ready = TourCatalog.Ready(entry.Def);
            entry.Status.text = done
                ? MainCore.Tr.Get("TOUR_STATUS_DONE", "Done")
                : MainCore.Tr.Get("TOUR_STATUS_NEW", "Not taken yet");
            entry.Status.color = done ? UIColors.ObjectActiveBright : new Color(1f, 1f, 1f, 0.5f);
            string name = TourCatalog.FeatureName(entry.Def);
            entry.Hint.text = ready ? "" : string.IsNullOrEmpty(name)
                ? MainCore.Tr.Get("TOUR_NEEDS_PAGE", "Open this part of Quartz first to take this tour.")
                : string.Format(MainCore.Tr.Get("TOUR_NEEDS_FEATURE", "Turn on {0} on the Features page to take this tour."), name);
            entry.Hint.transform.parent.gameObject.SetActive(!ready);
            entry.Start.SetBlocked(!ready, true);
        }
    }
}
