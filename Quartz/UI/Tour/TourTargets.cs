using Quartz.Localization;
using Quartz.UI.Factory;
using Quartz.UI.Generator;
using Quartz.UI.Nav;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Tour;
internal static class TourTargets {
    internal static bool PageAvailable(string key) {
        NavPage page = NavRegistry.ByKey(key);
        if(page == null || !page.IsVisible) return false;
        NavCategory category = NavRegistry.Category(page.CategoryKey);
        return category == null || category.IsVisible;
    }
    internal static void Go(string key) {
        UICore.TourShowPanel();
        if(!PageAvailable(key)) return;
        int state = NavRegistry.StateFor(key);
        if(state >= 0 && state != UICore.CurrentMenuState) MenuFactory.SetState(state);
    }
    internal static void GoFirst(params string[] keys) {
        foreach(string key in keys) {
            if(!PageAvailable(key)) continue;
            Go(key);
            return;
        }
    }
    internal static bool AnyAvailable(params string[] keys) {
        foreach(string key in keys)
            if(PageAvailable(key)) return true;
        return false;
    }
    internal static RectTransform CurrentPage() =>
        UICore.Pages.TryGetValue(UICore.CurrentMenuState, out RectTransform page) && page != null && page.gameObject.activeInHierarchy
            ? page
            : null;
    internal static RectTransform OnPage(string key, Func<Transform, RectTransform> find) {
        int state = NavRegistry.StateFor(key);
        if(state < 0 || state != UICore.CurrentMenuState) return null;
        RectTransform page = CurrentPage();
        return page == null ? null : find(page);
    }
    internal static RectTransform Named(Transform root, string name) {
        if(root == null) return null;
        for(int i = 0; i < root.childCount; i++) {
            Transform child = root.GetChild(i);
            if(!child.gameObject.activeInHierarchy) continue;
            if(child.name == name) return child as RectTransform;
            RectTransform found = Named(child, name);
            if(found != null) return found;
        }
        return null;
    }
    internal static RectTransform NamedPrefix(Transform root, string prefix) {
        if(root == null) return null;
        for(int i = 0; i < root.childCount; i++) {
            Transform child = root.GetChild(i);
            if(!child.gameObject.activeInHierarchy) continue;
            if(child.name.StartsWith(prefix, StringComparison.Ordinal)) return child as RectTransform;
            RectTransform found = NamedPrefix(child, prefix);
            if(found != null) return found;
        }
        return null;
    }
    internal static RectTransform Labeled(Transform root, string localeKey) {
        if(root == null) return null;
        foreach(TextLocalization label in root.GetComponentsInChildren<TextLocalization>(false))
            if(label.Key == localeKey && label.transform.parent is RectTransform control) return control;
        return null;
    }
    internal static void Reveal(RectTransform target) {
        foreach(GenerateUI.CollapsibleSection section in GenerateUI.Sections) {
            if(section.Body == null) continue;
            if(target == section.Section || target.IsChildOf(section.Body)) section.SetExpanded(true, false, false);
        }
        RectTransform focus = target;
        foreach(UIScrollController scroller in target.GetComponentsInParent<UIScrollController>(false)) {
            if(scroller.content == null || scroller.viewport == null) continue;
            if(focus == scroller.content || scroller.content.IsChildOf(focus)) break;
            if(Visible(focus, scroller.viewport)) {
                focus = scroller.viewport;
                continue;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroller.content);
            Vector3 world = focus.TransformPoint(focus.rect.center);
            float localY = scroller.content.InverseTransformPoint(world).y;
            scroller.ScrollTo(-localY - focus.rect.height * 0.5f - 8f);
            focus = scroller.viewport;
        }
    }
    private static readonly Vector3[] a = new Vector3[4];
    private static readonly Vector3[] b = new Vector3[4];
    private static bool Visible(RectTransform inner, RectTransform outer) {
        inner.GetWorldCorners(a);
        outer.GetWorldCorners(b);
        return a[0].y >= b[0].y - 0.5f && a[1].y <= b[1].y + 0.5f;
    }
}
