#if DEBUG && !IL2CPP
using System.Collections;
using Facet;
using Quartz.Core;
using Quartz.Features;
using Quartz.Features.Overlay;
using Quartz.UI.Nav;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
/// <summary>
/// Overlay ▸ General in the new menu: its rows against the classic page, its edges, the master switch in its header seen by
/// the classic page, the slide-out hotkey, Korean initials, and Overlay Core switched back on from its header.
/// </summary>
internal static partial class FacetSelfTestChecks {
    private const string GeneralPage = "overlay.general";
    private static readonly string[] GeneralRows =
        ["SECTION_POP_IN_ANIMATION", "OVERLAY_POP_EDGE_LABEL", "OVERLAY_POP_EASE_LABEL", "OVERLAY_POP_SECONDS", "OVERLAY_POP_EXIT"];

    private static IEnumerator OverlayGeneral(Action<string, bool, string> check) {
        OverlaySwitch.EnsureConf();
        OverlaySettings c = OverlaySwitch.Conf;
        bool popWas = c.PopEnabled;
        try {
            c.PopEnabled = true;   // the group the animation rows sit in shows
            FacetBridge.OpenNewMenu(GeneralPage);
            yield return Frames(3);
            yield return Parity(check, GeneralPage, GeneralRows);
            string misfits = EdgeMisfits(PageContent());
            check($"{GeneralPage}: every part of the page draws on the cards' left and right edges (±1)", misfits == "", misfits);
            HeaderSwitchEdge(check, GeneralPage, "MODULE_OVERLAY_CORE", "SECTION_POP_IN_ANIMATION");
            // As the rows write them: the master switch's setter saves.
            Bind<bool> popExit = Bind.To(() => OverlaySwitch.Conf.PopExit, v => {
                OverlaySwitch.Conf.PopExit = v;
                OverlaySwitch.Save();
            });
            yield return Flips(check, GeneralPage, "MODULE_OVERLAY_CORE", Bind.To(() => OverlaySwitch.Enabled, v => OverlaySwitch.Enabled = v));
            yield return Hotkey(check, GeneralPage, "OVERLAY_POP_EXIT", "overlay_pop_exit", "DESC_OVERLAY_POP_EXIT", popExit);
            yield return OptionChord(check, GeneralPage, "OVERLAY_POP_EXIT", "overlay_pop_exit", popExit);
            yield return SearchKorean(check, "OVERLAY_POP_EXIT", "OVERLAY_GENERAL", "Korean initials find Overlay General's slide-out row on its page");
            QuartzShell.Nav.Filter("");
            yield return OverlayCoreOff(check);
        } finally {
            OverlaySwitch.Conf.PopEnabled = popWas;
            OverlaySwitch.Save();
            QuartzShell.Nav?.Filter("");
            QuartzShell.Hide();
        }
        yield return Frames(3);
    }

    // The slide feature switched off elsewhere (its own hotkey): the header reads off, and one click turns everything on again.
    private static IEnumerator OverlayCoreOff(Action<string, bool, string> check) {
        // Every feature is read before any is flipped, and put back in reverse: "overlay" is the others' dependency.
        var saved = FeatureService.Features.Select(h => (id: h.Id, was: h.Enabled, had: FeatureService.State.Features.TryGetValue(h.Id, out bool v), value: v)).ToList();
        bool enabledWas = OverlaySwitch.Enabled;
        try {
            FeatureService.SetActive("overlay", false);
            QuartzShell.Go(GeneralPage);
            yield return Frames(2);
            VisualElement head = Body.Q(name: "MODULE_OVERLAY_CORE-input");
            bool off = head != null && Shows(head, false);
            if(head != null) Click(head);
            yield return Frames(3);
            check("Overlay Core off elsewhere: General's header reads off, and one click turns the overlays and their slide on",
                off && FeatureService.IsActive("overlay") && OverlaySwitch.Enabled && QuartzShell.CurrentPage == GeneralPage,
                $"switch={head != null} off={off} active={FeatureService.IsActive("overlay")} on={OverlaySwitch.Enabled} page={QuartzShell.CurrentPage}");
        } finally {
            OverlaySwitch.Enabled = enabledWas;
            for(int i = saved.Count - 1; i >= 0; i--) RestoreFeature(saved[i].id, saved[i].was, saved[i].had, saved[i].value);
        }
        yield return Frames(3);
    }
}
#endif
