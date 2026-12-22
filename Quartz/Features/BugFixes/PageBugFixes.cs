using Quartz.UI.Generator;
using UnityEngine;
namespace Quartz.Features.BugFixes;
public static class PageBugFixes {
    public static void Create(RectTransform parent) {
        Transform content = Quartz.UI.Factory.PageFactory.CreateScrollablePage(parent);
        BugFixes.EnsureConf();
        BugFixesSettings conf = BugFixes.Conf;
        BugFixesSettings def = new();
        var sec = GenerateUI.FlatSection(content, "Bug Fixes");
        GenerateUI.ToggleTip(sec.Body, def.EditorPitch, conf.EditorPitch, v => {
            conf.EditorPitch = v;
            BugFixes.Save();
        }, "Fix Editor Song Pitch", "bugfix_editor_pitch",
            "When a playtest in the editor ends, for example when you die, the game resets the song pitch and drops everything after the hundreds, so 120% turns into 100% and 50% into 0%. This keeps your level's real pitch.");
        GenerateUI.ToggleTip(sec.Body, def.WindowsPaths, conf.WindowsPaths, v => {
            conf.WindowsPaths = v;
            BugFixes.Save();
        }, "Fix Windows Image Paths", "bugfix_windows_paths",
            "Levels made on Windows sometimes point to images with \\ in the path, which macOS and Linux can't find, so decorations and backgrounds go missing. This reads \\ as / so they load.");
    }
}
