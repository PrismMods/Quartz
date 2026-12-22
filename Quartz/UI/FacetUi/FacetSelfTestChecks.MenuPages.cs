#if DEBUG && !IL2CPP
using System.Collections;
using Facet;
using Quartz.UI.Nav;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
/// <summary>
/// The parts of the classic menu that came last: Home's reset buttons, the Credits and Tutorial pages, the tours' targets,
/// Overlay ▸ General's saved positions, and the title bar's Report and Suggest buttons (their forms are opened, never sent).
/// </summary>
internal static partial class FacetSelfTestChecks {
    // Before any check opens the menu: a first visit's tour would cover the page.
    static FacetSelfTestChecks() => Tours.Quiet = true;

    private static IEnumerator MenuPages(Action<string, bool, string> check) {
        try {
            FacetBridge.OpenNewMenu(CorePages.HomePageKey);
            yield return Frames(3);
            string[] home = ["menu-home-reset", "HOME_RESET_ALL", "HOME_RESET_CLEAN", "HOME_STAT_FEATURES", "HOME_STAT_ADDONS"];
            string[] gone = [.. home.Where(n => Body.Q(name: n) is not { } e || !Displayed(e))];
            check("Home holds its two stats and the held reset buttons (not pressed)", gone.Length == 0, string.Join(",", gone));

            QuartzShell.Go("credits.main");
            yield return Frames(3);
            string[] credits = [.. new[] { "CREDITS_TEAM", "CREDITS_TESTERS", "CREDITS_PORTS", "CREDITS_DONORS" }
                .Where(k => Body.Q<Label>(k + "_BODY")?.text != QuartzHost.Translate(k + "_BODY"))];
            check("the Credits page shows its four texts", QuartzShell.CurrentPage == "credits.main" && credits.Length == 0, string.Join(",", credits));

            QuartzShell.Go(CorePages.TutorialPageKey);
            yield return Frames(3);
            string[] cards = [.. Tours.All.Where(Tours.Exists).Where(t => Body.Q(name: "menu-tour-start-" + t.Id) == null).Select(t => t.Id)];
            check("the Tutorial page has a card with Start for every tour", cards.Length == 0, string.Join(",", cards));
            yield return TourTargets(check);
            yield return TourRuns(check);

            yield return ReportButtons(check);
        } finally {
            Tours.End();
            Popup.CloseAll();
            QuartzShell.Hide();
        }
        yield return Frames(3);
    }

    private static IEnumerator TourTargets(Action<string, bool, string> check) {
        var bad = new List<string>();
        foreach(Tours.Tour t in Tours.All.Where(Tours.Ready))
            foreach(Tours.Step s in t.Steps) {
                foreach(string key in new[] { s.Title, s.Body }) if(QuartzHost.Translate(key) == key) bad.Add(key);
                if(s.Target == null) continue;
                QuartzShell.Go(s.Page);
                yield return Frames(2);
                if(QuartzShell.Window.Root.Q(name: s.Target) == null) bad.Add($"{s.Page}:{s.Target}");
            }
        check("every step of every tour that can start has its texts and its target", bad.Count == 0, string.Join(" ", bad));
    }

    private static IEnumerator TourRuns(Action<string, bool, string> check) {
        Tours.Tour basics = Tours.All[0];
        Tours.Start(basics);
        int shown = 0;
        Button last = null;   // a closing popup's button can still be found for a few frames
        for(int i = 0; i < basics.Steps.Length && Tours.Running; i++) {
            Button next = null;
            for(int f = 0; f < 30 && ((next = Popped("menu-tour-next") as Button) == null || next == last); f++) yield return null;
            if(next == null || next == last) break;
            last = next;
            shown++;
            Submit(next);
            yield return Frames(2);
        }
        check("the first tour shows a popup for each step and ends after the last", shown == basics.Steps.Length && !Tours.Running,
            $"shown={shown}/{basics.Steps.Length} running={Tours.Running}");
    }

    // Never presses Send: it posts to the developer.
    private static IEnumerator ReportButtons(Action<string, bool, string> check) {
#if QUARTZ_KEYVIEWER
        yield break;
#else
        foreach(string name in new[] { "report", "suggest" }) {
            VisualElement b = QuartzShell.Window.Root.Q(name: name);
            bool there = b != null && Displayed(b) && b.worldBound.width > 1f && QuartzShell.Window.Root.worldBound.Contains(b.worldBound.center);
            if(b is Button button) Submit(button);
            yield return Frames(4);
            TextField field = null;
            foreach(UIDocument d in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                field ??= d.rootVisualElement?.Query<TextField>().Where(f => f.multiline && Displayed(f)).First();
            check($"the title bar's {name} button opens its form", there && field != null, $"button={b != null} at={b?.worldBound} form={field != null}");
            Popup.CloseAll();
            yield return Frames(2);
        }
#endif
    }
}
#endif
