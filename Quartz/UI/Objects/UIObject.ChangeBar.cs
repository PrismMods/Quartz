using GTweens.Easings;
using GTweens.Tweens;
using Quartz.Core;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Objects;
// A bar left of a control whose value changed from code. Ported from O5Kit's O5Object (LGPLv3, see THIRD-PARTY-NOTICES.md).
public abstract partial class UIObject {
    private const float FlashDuration = 0.3f;
    private const float BarWidth = 3f;
    private const float BarInset = 4f;
    // Off for controls inside another control, such as a color picker's own sliders.
    internal bool FlashOnExternalChange = true;
    // Groups dimmed by SetBlocked: the bar of a locked control stays as bright as any other.
    private static readonly HashSet<CanvasGroup> blockedGroups = [];
    private static readonly Vector3[] corners = new Vector3[4];
    private readonly int createdFrame = Time.frameCount;
    private CanvasGroup barGroup;
    private Image bar;
    private GTween barTween;
    protected void FlashIfExternal(bool changed, bool invoke) {
        if(changed && !invoke && Time.frameCount != createdFrame) FlashExternalChange();
    }
    private void FlashExternalChange() {
        if(IsDisposed || !FlashOnExternalChange || Rect == null || !Rect.gameObject.activeInHierarchy) return;
        if(bar == null) CreateBar();
        PlaceBar();
        barTween?.Kill();
        barTween = UITween.Progress(ShowBar, FlashDuration, Easing.Linear);
    }
    private void CreateBar() {
        GameObject obj = new("ChangeBar");
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.SetParent(Rect.parent != null ? Rect.parent : Rect, false);
        obj.AddComponent<LayoutElement>().ignoreLayout = true;
        obj.AddComponent<ThemeExempt>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        bar = obj.AddComponent<Image>();
        bar.sprite = MainCore.Spr.GetFilled(BarWidth * 0.5f);
        bar.type = Image.Type.Sliced;
        bar.raycastTarget = false;
        bar.color = Color.clear;
        barGroup = obj.AddComponent<CanvasGroup>();
        barGroup.ignoreParentGroups = true;
        barGroup.interactable = false;
        barGroup.blocksRaycasts = false;
    }
    // Centred in the gutter: the left padding of the nearest layout, or the gap to the first ancestor further left.
    private void PlaceBar() {
        RectTransform rect = bar.rectTransform;
        rect.SetAsLastSibling();
        Rect.GetWorldCorners(corners);
        float controlLeft = corners[0].x;
        float y = (corners[0].y + corners[1].y) * 0.5f;
        float x = controlLeft - (5f * Rect.lossyScale.x);
        float previousLeft = controlLeft;
        bool gap = false;
        for(Transform t = Rect.parent; t != null; t = t.parent) {
            if(t is not RectTransform ancestor) continue;
            ancestor.GetWorldCorners(corners);
            float left = corners[0].x;
            LayoutGroup group = ancestor.GetComponent<LayoutGroup>();
            if(group != null && group.enabled && group.padding.left > 0 && group is not HorizontalLayoutGroup) {
                x = left + (group.padding.left * 0.5f * ancestor.lossyScale.x);
                break;
            }
            if(!gap && left < previousLeft - (0.5f * Mathf.Max(0.0001f, ancestor.lossyScale.x))) {
                x = (left + previousLeft) * 0.5f;
                gap = true;
            }
            previousLeft = left;
        }
        // A scroll view clips its gutter away; stay on its edge there.
        RectMask2D mask = Rect.GetComponentInParent<RectMask2D>();
        if(mask != null) {
            mask.rectTransform.GetWorldCorners(corners);
            x = Mathf.Max(x, corners[0].x + (BarWidth * 0.5f * Rect.lossyScale.x));
        }
        float parentScale = Mathf.Max(0.0001f, rect.parent.lossyScale.y);
        float height = Rect.rect.height * Rect.lossyScale.y / parentScale;
        rect.sizeDelta = new Vector2(BarWidth, Mathf.Max(0f, height - (BarInset * 2f)));
        rect.position = new Vector3(x, y, Rect.position.z);
    }
    private void ShowBar(float progress) {
        if(bar == null) return;
        float alpha = progress >= 1f ? 0f : Mathf.Pow(2f, -10f * progress);
        Color c = UIColors.ObjectActive;
        c.a = alpha;
        bar.color = c;
        barGroup.alpha = alpha > 0f ? InheritedAlpha(bar.transform.parent) : 1f;
    }
    private static float InheritedAlpha(Transform from) {
        float alpha = 1f;
        for(Transform t = from; t != null; t = t.parent) {
            CanvasGroup group = t.GetComponent<CanvasGroup>();
            if(group == null || !group.enabled) continue;
            if(!blockedGroups.Contains(group)) alpha *= group.alpha;
            if(group.ignoreParentGroups) break;
        }
        return alpha;
    }
    private void DisposeBar() {
        barTween?.Kill();
        barTween = null;
        if(bar != null) UnityEngine.Object.Destroy(bar.gameObject);
        bar = null;
    }
}
