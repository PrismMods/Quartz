using Quartz.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Utility;
// View-only scroll position on the window's right border: follows the innermost scrollable view under the pointer.
// Ported from Overlayer's ScrollIndicator (GPLv3, see THIRD-PARTY-NOTICES.md).
internal static class ScrollIndicator {
    private const float Corner = 12f;
    private const float MinThumb = 24f;
    private const float FadeSpeed = 6f;
    private const float RescanSeconds = 0.5f;
    // Less overflow than this is layout rounding, not something to scroll.
    private const float MinScroll = 8f;
    private const float Follow = 18f;
    private static RectTransform panel, thumb;
    private static Image thumbImage;
    private static float topInset;
    private static readonly List<UIScrollController> scrollers = [];
    private static float rescanAt, alpha;
    private static float targetFrac, targetSize = 1f, shownFrac, shownSize = 1f;
    private static float lastAppliedSize = -1f;
    private static float lastAppliedY = float.NaN;
    private static Color lastAppliedColor;
    private static bool hasAppliedColor;
    private static UIScrollController lastHovered;
    private static bool hoverCacheValid;
    private static Vector2 lastHoverMouse;
    private static bool lastHoverMouseDown;
    private static int lastHoverState = -1;
    private static Vector2 lastHoverPanelPos;
    private static Vector2 lastHoverPanelSize;
    internal static void Create(RectTransform window, float top) {
        panel = window;
        topInset = top;
        scrollers.Clear();
        rescanAt = 0f;
        alpha = 0f;
        lastAppliedSize = -1f;
        lastAppliedY = float.NaN;
        hasAppliedColor = false;
        lastHovered = null;
        hoverCacheValid = false;
        lastHoverState = -1;
        GameObject obj = new("ScrollIndicator");
        obj.transform.SetParent(window, false);
        obj.AddComponent<ThemeExempt>();
        thumb = obj.AddComponent<RectTransform>();
        thumb.anchorMin = thumb.anchorMax = Vector2.one;
        thumb.pivot = Vector2.one;
        thumbImage = obj.AddComponent<Image>();
        thumbImage.sprite = MainCore.Spr.GetFilled(UICore.OUTLINE_WIDTH * 0.5f);
        thumbImage.type = Image.Type.Sliced;
        thumbImage.raycastTarget = false;
        obj.SetActive(false);
    }
    internal static void Tick() {
        if(panel == null || thumb == null || !panel.gameObject.activeInHierarchy) return;
        if(Time.unscaledTime >= rescanAt) {
            rescanAt = Time.unscaledTime + RescanSeconds;
            panel.GetComponentsInChildren(false, scrollers);
            hoverCacheValid = false;
        }
        UIScrollController view;
        if(LoadingBorder.Active || Credits.CreditsIntro.Busy) {
            hoverCacheValid = false;
            view = null;
        } else {
            view = Hovered();
        }
        if(view == null && alpha <= 0f) return;
        if(view != null) {
            targetSize = Mathf.Clamp01(view.viewport.rect.height / Mathf.Max(1f, view.content.rect.height));
            targetFrac = Mathf.Clamp01(view.content.anchoredPosition.y / view.MaxOffset);
            // Appearing: start in place instead of sliding in from the last view.
            if(alpha <= 0f) {
                shownSize = targetSize;
                shownFrac = targetFrac;
            }
        }
        float dt = Time.unscaledDeltaTime;
        float k = MainCore.Conf.ScrollEasing ? 1f - Mathf.Exp(-Follow * dt) : 1f;
        shownSize = Mathf.Lerp(shownSize, targetSize, k);
        shownFrac = Mathf.Lerp(shownFrac, targetFrac, k);
        alpha = Mathf.MoveTowards(alpha, view != null ? 1f : 0f, dt * FadeSpeed);
        Apply();
    }
    private static UIScrollController Hovered() {
        foreach(UIScrollController s in scrollers)
            if(Scrollable(s) && s.DragScrolling) return s;
        Vector2 mouse = Input.mousePosition;
        bool mouseDown = Input.GetMouseButton(0);
        int state = UICore.CurrentMenuState;
        Vector2 panelPos = panel.anchoredPosition;
        Vector2 panelSize = panel.sizeDelta;
        if(hoverCacheValid
            && mouse == lastHoverMouse
            && mouseDown == lastHoverMouseDown
            && state == lastHoverState
            && panelPos == lastHoverPanelPos
            && panelSize == lastHoverPanelSize
            && (lastHovered == null || Scrollable(lastHovered))) {
            return lastHovered;
        }
        UIScrollController best = null;
        Transform top = null;
        bool topKnown = false;
        foreach(UIScrollController s in scrollers) {
            if(!Scrollable(s) || !s.ContainsPointer() || !Reachable(s.transform)) continue;
            if(!topKnown) {
                top = UIPointer.TopHit();
                topKnown = true;
            }
            // Covered by something drawn over it.
            if(top != null && !top.IsChildOf(s.transform) && DrawsAfter(top, s.transform)) continue;
            if(best == null || DrawsAfter(s.transform, best.transform)) best = s;
        }
        lastHovered = best;
        lastHoverMouse = mouse;
        lastHoverMouseDown = mouseDown;
        lastHoverState = state;
        lastHoverPanelPos = panelPos;
        lastHoverPanelSize = panelSize;
        hoverCacheValid = true;
        return best;
    }
    private static bool Scrollable(UIScrollController s) =>
        s != null && s.isActiveAndEnabled && s.MaxOffset >= MinScroll;
    // Faded-out pages can still be active under a CanvasGroup.
    private static bool Reachable(Transform t) {
        for(; t != null && t != panel; t = t.parent) {
            CanvasGroup group = t.GetComponent<CanvasGroup>();
            if(group == null) continue;
            if(group.alpha <= 0.01f || !group.blocksRaycasts) return false;
            if(group.ignoreParentGroups) return true;
        }
        return true;
    }
    private static bool DrawsAfter(Transform a, Transform b) {
        int orderA = SortOrder(a), orderB = SortOrder(b);
        if(orderA != orderB) return orderA > orderB;
        FillPath(a, pathA);
        FillPath(b, pathB);
        int shared = Mathf.Min(pathA.Count, pathB.Count);
        for(int i = 1; i <= shared; i++)
            if(pathA[^i] != pathB[^i]) return pathA[^i] > pathB[^i];
        return pathA.Count > pathB.Count;
    }
    private static int SortOrder(Transform t) {
        Canvas canvas = t.GetComponentInParent<Canvas>();
        if(canvas == null) return 0;
        return canvas.overrideSorting ? canvas.sortingOrder : canvas.rootCanvas.sortingOrder;
    }
    // Sibling indices, leaf first.
    private static readonly List<int> pathA = [], pathB = [];
    private static void FillPath(Transform t, List<int> path) {
        path.Clear();
        for(; t != null && t != panel.parent; t = t.parent) path.Add(t.GetSiblingIndex());
    }
    private static void Apply() {
        float track = Mathf.Max(0f, panel.rect.height - topInset - Corner);
        float size = Mathf.Min(track, Mathf.Max(MinThumb, track * shownSize));
        float y = -topInset - ((track - size) * shownFrac);
        if(Mathf.Abs(size - lastAppliedSize) > 0.05f) {
            lastAppliedSize = size;
            thumb.sizeDelta = new Vector2(UICore.OUTLINE_WIDTH, size);
        }
        if(float.IsNaN(lastAppliedY) || Mathf.Abs(y - lastAppliedY) > 0.05f) {
            lastAppliedY = y;
            thumb.anchoredPosition = new Vector2(0f, y);
        }
        Color c = UIColors.ObjectActive;
        c.a = alpha;
        if(!hasAppliedColor
            || Mathf.Abs(c.r - lastAppliedColor.r) > 0.001f
            || Mathf.Abs(c.g - lastAppliedColor.g) > 0.001f
            || Mathf.Abs(c.b - lastAppliedColor.b) > 0.001f
            || Mathf.Abs(c.a - lastAppliedColor.a) > 0.001f) {
            lastAppliedColor = c;
            hasAppliedColor = true;
            thumbImage.color = c;
        }
        bool visible = alpha > 0f;
        if(thumb.gameObject.activeSelf != visible) thumb.gameObject.SetActive(visible);
    }
}
