using Quartz.Core;
using Quartz.Tween;
using Quartz.UI.Generator;
using Quartz.UI.Utility;
using GTweens.Builders;
using GTweens.Easings;
using GTweens.Tweens;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
namespace Quartz.UI.Objects.Impl;
public sealed partial class UIColorPicker {
    internal readonly struct PopupParts(
        GameObject body,
        CanvasGroup bodyCanvas,
        RectTransform wheelRect,
        RectTransform hueHandle,
        RectTransform colorHandle,
        UISlider[] sliders,
        Image rgbModeBackground,
        TextMeshProUGUI rgbModeLabel,
        Image hsvModeBackground,
        TextMeshProUGUI hsvModeLabel,
        Image oklchModeBackground,
        TextMeshProUGUI oklchModeLabel
    ) {
        public readonly GameObject Body = body;
        public readonly CanvasGroup BodyCanvas = bodyCanvas;
        public readonly RectTransform WheelRect = wheelRect;
        public readonly RectTransform HueHandle = hueHandle;
        public readonly RectTransform ColorHandle = colorHandle;
        public readonly UISlider[] Sliders = sliders;
        public readonly Image RgbModeBackground = rgbModeBackground;
        public readonly TextMeshProUGUI RgbModeLabel = rgbModeLabel;
        public readonly Image HsvModeBackground = hsvModeBackground;
        public readonly TextMeshProUGUI HsvModeLabel = hsvModeLabel;
        public readonly Image OklchModeBackground = oklchModeBackground;
        public readonly TextMeshProUGUI OklchModeLabel = oklchModeLabel;
    }
    private void EnsurePopupBuilt() {
        if(popupBuilt || IsDisposed) return;
        popupBuilt = true;
        PopupParts parts = buildPopup(this);
        body = parts.Body;
        bodyCanvas = parts.BodyCanvas;
        wheelRect = parts.WheelRect;
        hueHandle = parts.HueHandle;
        colorHandle = parts.ColorHandle;
        sliders = parts.Sliders;
        rgbModeBackground = parts.RgbModeBackground;
        rgbModeLabel = parts.RgbModeLabel;
        hsvModeBackground = parts.HsvModeBackground;
        hsvModeLabel = parts.HsvModeLabel;
        oklchModeBackground = parts.OklchModeBackground;
        oklchModeLabel = parts.OklchModeLabel;
        for(int i = 0; i < sliders.Length; i++) sliders[i].FlashOnExternalChange = false;
        popup = new GameObject("ColorPickerPopup");
        popup.transform.SetParent(canvasRect, false);
        popupRect = popup.AddComponent<RectTransform>();
        popupRect.anchorMin = new Vector2(0.5f, 0.5f);
        popupRect.anchorMax = new Vector2(0.5f, 0.5f);
        popupRect.pivot = new Vector2(0f, 1f);
        popupRect.sizeDelta = new Vector2(popupWidth, popupHeight);
        popupCanvas = popup.AddComponent<CanvasGroup>();
        Canvas subCanvas = popup.AddComponent<Canvas>();
        subCanvas.overrideSorting = false;
        popup.AddComponent<GraphicRaycaster>();
        bodyRect = body.GetComponent<RectTransform>();
        bodyRect.SetParent(popupRect, false);
        bodyRect.anchorMin = Vector2.zero;
        bodyRect.anchorMax = Vector2.one;
        bodyRect.pivot = new Vector2(0.5f, 0.5f);
        bodyRect.offsetMin = new Vector2(12f, 12f);
        bodyRect.offsetMax = new Vector2(-12f, -12f);
        popupBlocker = CreatePopupBlocker(canvasRect);
        popupBlocker.SetActive(false);
        GenerateUI.AddPress(popupBlocker, button => {
            if(button == PointerEventData.InputButton.Left) SetExpanded(false);
        }, false);
        popup.SetActive(false);
        body.SetActive(false);
        ApplyModeToPopup();
    }
    private void SetTickActive(bool active) {
        if(tickRegistered == active) return;
        tickRegistered = active;
        if(active) RegisterTick();
        else UnregisterTick();
    }
    public void ToggleExpanded() => SetExpanded(!Expanded);
    public override void Tick() {
        if(IsDisposed || !Expanded || !popupBuilt) return;
        PositionPopup();
        float size = Mathf.Min(wheelRect.rect.width, wheelRect.rect.height);
        if(!Mathf.Approximately(size, handleLayoutSize)) {
            handleLayoutSize = size;
            UpdateHandles();
        }
    }
    public void SetExpanded(bool expanded, bool noAnimate = false) {
        if(IsDisposed) return;
        popupTween?.Kill();
        bool changed = Expanded != expanded;
        Expanded = expanded;
        if(changed) OnExpandedChanged?.Invoke(expanded);
        if(expanded) {
            EnsurePopupBuilt();
            SetTickActive(true);
            PositionPopup();
            popup.SetActive(true);
            popupBlocker.SetActive(true);
            popupBlocker.transform.SetAsLastSibling();
            popup.transform.SetAsLastSibling();
            popupRect.localScale = new Vector3(PopupScale * 0.96f, PopupScale * 0.96f, 1f);
            popupCanvas.alpha = 0f;
            popupCanvas.interactable = true;
            popupCanvas.blocksRaycasts = true;
            body.SetActive(true);
            EnsureTexture();
            LayoutRebuilder.ForceRebuildLayoutImmediate(popupRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(bodyRect);
            UpdateSliderValues();
            UpdateTexture();
            UpdateHandles();
            bodyCanvas.alpha = 1f;
            if(noAnimate) {
                popupRect.localScale = new Vector3(PopupScale, PopupScale, 1f);
                popupCanvas.alpha = 1f;
            } else {
                popupTween = PlayPopupAnimation(true);
            }
        } else {
            SetTickActive(false);
            if(!popupBuilt) return;
            bodyCanvas.interactable = false;
            bodyCanvas.blocksRaycasts = false;
            popupCanvas.interactable = false;
            popupCanvas.blocksRaycasts = false;
            if(noAnimate) {
                popup.SetActive(false);
                popupBlocker.SetActive(false);
                body.SetActive(false);
                bodyCanvas.alpha = 0f;
                popupCanvas.alpha = 0f;
                return;
            }
            popupTween = PlayPopupAnimation(false).OnComplete(() => {
                if(Expanded || IsDisposed) return;
                popup.SetActive(false);
                popupBlocker.SetActive(false);
                body.SetActive(false);
                bodyCanvas.alpha = 0f;
            });
        }
        bodyCanvas.interactable = expanded;
        bodyCanvas.blocksRaycasts = expanded;
    }
    private GTween PlayPopupAnimation(bool opening) {
        GTween sequence = GTweenSequenceBuilder.New()
            .Join(popupRect.GTScale(
                opening ? new Vector3(PopupScale, PopupScale, 1f) : new Vector3(PopupScale * 0.96f, PopupScale * 0.96f, 1f),
                0.2f
            ).SetEasing(Easing.OutBack))
            .Join(popupCanvas.GTFade(opening ? 1f : 0f, 0.16f).SetEasing(Easing.OutSine))
            .Build();
        MainCore.TC.Play(sequence);
        return sequence;
    }
    private static GameObject CreatePopupBlocker(RectTransform parent) {
        GameObject blockerObject = new("ColorPickerPopupBlocker");
        blockerObject.transform.SetParent(parent, false);
        RectTransform blocker = blockerObject.AddComponent<RectTransform>();
        blocker.anchorMin = Vector2.zero;
        blocker.anchorMax = Vector2.one;
        blocker.offsetMin = Vector2.zero;
        blocker.offsetMax = Vector2.zero;
        blockerObject.AddComponent<EmptyGraphic>().raycastTarget = true;
        return blockerObject;
    }
    private void PositionPopup() {
        if(canvasRect == null || Rect == null) return;
        Vector3 bottomWorld = Rect.TransformPoint(new Vector3(Rect.rect.xMin, Rect.rect.yMin, 0f));
        Vector2 bottomScreen = RectTransformUtility.WorldToScreenPoint(null, bottomWorld);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, bottomScreen, null, out Vector2 bottomPosition);
        float scaledWidth = popupWidth * PopupScale;
        float scaledHeight = popupHeight * PopupScale;
        float minX = canvasRect.rect.xMin + 8f;
        float maxX = canvasRect.rect.xMax - scaledWidth - 8f;
        bottomPosition.x = maxX >= minX ? Mathf.Clamp(bottomPosition.x, minX, maxX) : minX;
        float minY = canvasRect.rect.yMin + scaledHeight + 8f;
        float maxY = canvasRect.rect.yMax - 8f;
        bottomPosition.y = maxY >= minY ? Mathf.Clamp(bottomPosition.y, minY, maxY) : maxY;
        popupRect.pivot = new Vector2(0f, 1f);
        popupRect.anchoredPosition = bottomPosition;
    }
}