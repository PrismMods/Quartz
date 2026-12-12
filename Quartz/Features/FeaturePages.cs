using Quartz.Localization;
using Quartz.UI.Generator;
using Quartz.UI.Nav;
using Quartz.UI.Objects.Impl;
using UnityEngine;
namespace Quartz.Features;
// A feature's pages exist while enabled on the Features tab; the top switch toggles it without hiding the tab.
internal static class FeaturePages {
    private static readonly Dictionary<string, List<UIToggle>> switches = new(StringComparer.Ordinal);
    // The feature a page belongs to; null for core and addon pages.
    public static string FeatureOf(NavPage page) {
        string owner = page?.OwnerId;
        return owner != null && FeatureService.Find(owner) != null ? owner : null;
    }
    public static void ClearSwitches() => switches.Clear();
    public static void AddSwitch(RectTransform content, string id) {
        UIToggle toggle = GenerateUI.Toggle(
            GenerateUI.Row(content.transform),
            true,
            FeatureService.IsActive(id),
            v => FeatureService.SetActive(id, v),
            "Use this feature",
            "feature_active_" + id
        );
        toggle.Label.GetComponent<TextLocalization>()?.Init("FEATURE_PAGE_ENABLE", "Use this feature");
        toggle.Rect.AddToolTip(
            "DESC_FEATURE_PAGE_ENABLE",
            "Turns this feature on or off while keeping this tab visible. To hide the tab, switch it off in Features."
        );
        if(!switches.TryGetValue(id, out List<UIToggle> list)) switches[id] = list = [];
        list.Add(toggle);
    }
    public static void SyncSwitches(string id, bool active) {
        if(!switches.TryGetValue(id, out List<UIToggle> list)) return;
        for(int i = list.Count - 1; i >= 0; i--) {
            UIToggle toggle = list[i];
            if(toggle == null || toggle.Rect == null) {
                list.RemoveAt(i);
                continue;
            }
            if(toggle.Value != active) toggle.Set(active, false);
        }
    }
}
