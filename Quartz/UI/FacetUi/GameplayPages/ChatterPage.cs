#if !IL2CPP
using Facet;
using Quartz.Features.KeyLimiter;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi.GameplayPages;
/// <summary>Gameplay ▸ Keyboard Chatter Blocker in the new menu.</summary>
internal static class ChatterPage {
    private static ChatterBlockerSettings C => ChatterBlocker.Conf;
    private static readonly ChatterBlockerSettings Def = new();

    internal static void Build(VisualElement p) {
        ChatterBlocker.EnsureConf();
        ShellPage.Feature(p, "chatterblocker", "SECTION_KEYBOARD_CHATTER_BLOCKER", "CHATTER_DESC", null, Cards);
    }

    private static void Cards(VisualElement p) {
        VisualElement card = Controls.Card(p, null);
        ShellRows.ReleaseSlider(card, "KCB_MS", Bind.To(() => C.ThresholdMs, v => C.ThresholdMs = v), 0f, 100f, 1f, "0 ms", null,
            ChatterBlocker.Save, o => o.Default = Def.ThresholdMs);
    }
}
#endif
