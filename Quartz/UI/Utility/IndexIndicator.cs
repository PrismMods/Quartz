using GTweens.Easings;
using GTweens.Extensions;
using GTweens.Tweens;
using Quartz.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Utility;
// One pill per dropdown item, the selected one wider. Ported from O5Kit's O5Dropdown (LGPLv3, see THIRD-PARTY-NOTICES.md).
internal sealed class IndexIndicator : MonoBehaviour {
    private const float LeftPadding = 16f;
    private const float BottomPadding = 4f;
    private const float Height = 4f;
    private const float Duration = 0.3f;
    private readonly List<Image> pills = [];
    private Image barDot;
    private RectTransform rect;
    private GTween tween;
    private int count;
    private int selected = -1;
    private float builtWidth = -1f;
    internal static IndexIndicator Create(RectTransform header) {
        GameObject obj = new("IndexIndicator");
        obj.transform.SetParent(header, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = Vector2.zero;
        rect.offsetMin = new Vector2(LeftPadding, BottomPadding);
        rect.offsetMax = new Vector2(0f, BottomPadding + Height);
        IndexIndicator indicator = obj.AddComponent<IndexIndicator>();
        indicator.rect = rect;
        return indicator;
    }
    internal void Show(int itemCount, int selectedIndex) {
        if(itemCount != count) {
            count = itemCount;
            selected = selectedIndex;
            Rebuild();
        } else if(selectedIndex != selected) {
            selected = selectedIndex;
            Refresh(builtWidth > 0f);
        }
    }
    private void OnEnable() => CheckWidth();
    private void OnRectTransformDimensionsChange() => CheckWidth();
    private void CheckWidth() {
        if(rect != null && Mathf.Abs(rect.rect.width - builtWidth) > 0.5f) Rebuild();
    }
    private void OnDestroy() => tween?.Kill();
    private void Rebuild() {
        tween?.Kill();
        foreach(Transform child in transform) Destroy(child.gameObject);
        pills.Clear();
        barDot = null;
        builtWidth = rect.rect.width;
        if(count <= 1 || builtWidth <= 0f) return;
        if(IndexIndicatorLayout.UseBar(count, builtWidth)) {
            Image track = Pill("Track", UIColors.ObjectInactive);
            track.rectTransform.sizeDelta = new Vector2(builtWidth, 0f);
            barDot = Pill("Dot", UIColors.ObjectActive);
            barDot.rectTransform.sizeDelta = new Vector2(IndexIndicatorLayout.BarDotWidth, 0f);
        } else {
            for(int i = 0; i < count; i++) pills.Add(Pill("Pill", UIColors.ObjectInactive));
        }
        Refresh(false);
    }
    private Image Pill(string name, Color color) {
        GameObject obj = new(name);
        obj.transform.SetParent(transform, false);
        RectTransform pill = obj.AddComponent<RectTransform>();
        pill.anchorMin = Vector2.zero;
        pill.anchorMax = new Vector2(0f, 1f);
        pill.pivot = new Vector2(0f, 0.5f);
        pill.anchoredPosition = Vector2.zero;
        pill.sizeDelta = Vector2.zero;
        Image image = obj.AddComponent<Image>();
        image.sprite = MainCore.Spr.GetFilled(Height * 0.5f);
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }
    private void Refresh(bool animate) {
        tween?.Kill();
        if(!animate) {
            if(barDot != null) {
                barDot.gameObject.SetActive(selected >= 0);
                barDot.rectTransform.anchoredPosition = new Vector2(IndexIndicatorLayout.BarDotX(selected, count, builtWidth), 0f);
            } else {
                float x = 0f;
                for(int i = 0; i < pills.Count; i++) {
                    bool on = i == selected;
                    float w = on ? IndexIndicatorLayout.SelectedWidth : IndexIndicatorLayout.UnselectedWidth;
                    pills[i].color = on ? UIColors.ObjectActive : UIColors.ObjectInactive;
                    pills[i].rectTransform.sizeDelta = new Vector2(w, 0f);
                    pills[i].rectTransform.anchoredPosition = new Vector2(x, 0f);
                    x += w + IndexIndicatorLayout.Gap;
                }
            }
            return;
        }
        Action<float> apply;
        if(barDot != null) {
            barDot.gameObject.SetActive(selected >= 0);
            float from = barDot.rectTransform.anchoredPosition.x;
            float to = IndexIndicatorLayout.BarDotX(selected, count, builtWidth);
            apply = t => barDot.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(from, to, t), 0f);
        } else {
            float[] widths = new float[pills.Count];
            Color[] colors = new Color[pills.Count];
            for(int i = 0; i < pills.Count; i++) {
                widths[i] = pills[i].rectTransform.sizeDelta.x;
                colors[i] = pills[i].color;
            }
            apply = t => {
                float x = 0f;
                for(int i = 0; i < pills.Count; i++) {
                    bool on = i == selected;
                    float w = Mathf.Lerp(
                        widths[i], on ? IndexIndicatorLayout.SelectedWidth : IndexIndicatorLayout.UnselectedWidth, t);
                    pills[i].color = Color.Lerp(colors[i], on ? UIColors.ObjectActive : UIColors.ObjectInactive, t);
                    pills[i].rectTransform.sizeDelta = new Vector2(w, 0f);
                    pills[i].rectTransform.anchoredPosition = new Vector2(x, 0f);
                    x += w + IndexIndicatorLayout.Gap;
                }
            };
        }
        tween = GTweenExtensions.Tween(
            0f,
            1f,
            t => {
                if(this != null) apply(t);
            },
            Duration
        ).SetEasing(Easing.OutQuad);
        MainCore.TC.Play(tween);
    }
}
