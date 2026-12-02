using Quartz.UI.Generator;
using Quartz.UI.Nav;
using UnityEngine;
namespace Quartz.Features;
// A feature's pages exist only while it is loaded; an off feature is turned back on from the Features tab.
internal static class FeaturePages {
    // The feature a page belongs to; null for core and addon pages.
    public static string FeatureOf(NavPage page) {
        string owner = page?.OwnerId;
        return owner != null && FeatureService.Find(owner) != null ? owner : null;
    }
    public static void AddSwitch(RectTransform content, string id) =>
        GenerateUI.Toggle(GenerateUI.Row(content.transform), true, true, v => FeatureService.SetEnabled(id, v), "Use this feature", "feature_page_enable");
}
