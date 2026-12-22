#if !IL2CPP
using Facet;
using Quartz.Features.Countdown;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi.GameplayPages;
/// <summary>Gameplay ▸ Countdown in the new menu: both tempo limits on one range. An end moved past the other pushes it at
/// once (the classic page pushes it on release); the stored pair is the same, and one undo puts both ends back.</summary>
internal static class CountdownPage {
    private static CountdownSettings C => CountdownFeature.Conf;
    private static readonly CountdownSettings Def = new();

    internal static void Build(VisualElement p) {
        CountdownFeature.EnsureConf();
        ShellPage.Feature(p, "countdown", "SECTION_COUNTDOWN", "COUNTDOWN_DESC", null, Cards);
    }

    private static void Cards(VisualElement p) {
        VisualElement card = Controls.Card(p, null);
        Controls.Info(card, "COUNTDOWN_HINT", () => "", (InfoOptions o) => o.Id = "COUNTDOWN_HINT");
        // Two bars, as the classic page has: each stops at the other.
        void Bpm(string key, Func<float> get, Action<float> set, float def) => Controls.Slider(card, key, QuartzShell.Writes(get, set), o => {
            o.Id = key;
            o.Min = 100f;
            o.Max = 1000f;
            o.Step = 1f;
            o.Format = "0 BPM";
            o.Default = def;
        });
        Bpm("COUNTDOWN_MINBPM", () => C.MinBpm, v => C.MinBpm = Mathf.Min(v, C.MaxBpm), Def.MinBpm);
        Bpm("COUNTDOWN_MAXBPM", () => C.MaxBpm, v => C.MaxBpm = Mathf.Max(v, C.MinBpm), Def.MaxBpm);
        Controls.AfterChange(card, CountdownFeature.Save);
    }
}
#endif
