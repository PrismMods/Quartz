#if !IL2CPP
using Facet;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi.CoreMenuPages;
/// <summary>The credits, in the classic page's order. That page's animations are uGUI and not drawn here.</summary>
internal static class CreditsPage {
    private static readonly string[] Sections = ["CREDITS_TEAM", "CREDITS_TESTERS", "CREDITS_PORTS", "CREDITS_DONORS"];

    internal static void Build(VisualElement p) {
        QuartzShell.Header(p, "CREDITS", null, () => QuartzHost.Translate("CREDITS_SUBTITLE"));
        foreach(string key in Sections) {
            VisualElement card = Controls.Card(p, key, o => o.Id = "menu-credits-" + key);
            Label body = ShellRows.Wrapped(Ui.Text(card, key + "_BODY"));
            body.name = key + "_BODY";
            ShellRows.PadText(body);
        }
        foreach(string key in new[] { "CREDITS_AND_YOU", "CREDITS_THANKS", "CREDITS_LICENSE" }) {
            Label line = ShellRows.Paragraph(p, key);
            line.style.unityTextAlign = TextAnchor.MiddleCenter;
            if(key == "CREDITS_AND_YOU") line.style.marginTop = 2f * Theme.For(line).Sizes.Gap;   // clear of the last card
        }
    }
}
#endif
