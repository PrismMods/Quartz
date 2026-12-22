#if !IL2CPP
using Facet;
using Quartz.Features.BugFixes;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi.TweaksPages;
/// <summary>Tweaks ▸ Bug Fixes in the new menu, row for row as PageBugFixes.</summary>
internal static class BugFixesPage {
    private static BugFixesSettings C => BugFixes.Conf;
    private static readonly BugFixesSettings Def = new();

    internal static void Build(VisualElement p) {
        BugFixes.EnsureConf();
        ShellPage.Feature(p, "bugfixes", "SECTION_BUG_FIXES", "BUGFIXES_DESC", null, Cards);
    }

    private static void Cards(VisualElement p) {
        VisualElement card = Controls.Card(p, null);
        ShellRows.Toggle(card, "BUGFIX_EDITOR_PITCH", "bugfix_editor_pitch", Bind.To(() => C.EditorPitch, v => C.EditorPitch = v), null, BugFixes.Save,
            o => { o.Default = Def.EditorPitch; o.Tooltip = "DESC_BUGFIX_EDITOR_PITCH"; });
        ShellRows.Toggle(card, "BUGFIX_WINDOWS_PATHS", "bugfix_windows_paths", Bind.To(() => C.WindowsPaths, v => C.WindowsPaths = v), null, BugFixes.Save,
            o => { o.Default = Def.WindowsPaths; o.Tooltip = "DESC_BUGFIX_WINDOWS_PATHS"; });
    }
}
#endif
