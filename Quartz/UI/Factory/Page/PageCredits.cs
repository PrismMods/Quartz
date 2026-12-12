using Quartz.UI.Credits;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Factory.Page;
internal static class PageCredits {
    public static void Create(RectTransform parent) {
        RectTransform content = PageFactory.CreateScrollablePage(parent, out UIScrollController scroll);
        // Full bleed: the sections bring their own margins.
        RectTransform pad = (RectTransform)scroll.transform;
        pad.offsetMin = Vector2.zero;
        pad.offsetMax = Vector2.zero;
        content.GetComponent<VerticalLayoutGroup>().spacing = 0f;
        CreditsStage.Create(content, scroll);
    }
}
