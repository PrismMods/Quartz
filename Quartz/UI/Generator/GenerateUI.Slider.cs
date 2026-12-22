using Quartz.Compat.Game;
using Quartz.Core;
using Quartz.Resource;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static UnityEngine.EventSystems.PointerEventData;
namespace Quartz.UI.Generator;
public static partial class GenerateUI {
    public static UISlider Slider(
        Transform parent,
        float defaultValue,
        float min,
        float max,
        float value,
        Func<float, float> filter,
        Action<float> onChanged,
        Action<float> onComplete,
        string text,
        string id,
        float rightInset = 250f
    ) {
        RectTransform rect = BackGround(rightInset);
        rect.SetParent(parent, false);
        TextMeshProUGUI label = AddText(rect);
        label.text = text;
        label.alignment = TextAlignmentOptions.Left;
        LocalizeById(label, id, text);
        label.rectTransform.offsetMax = new(-150f, 0f);
        FitLine(label);
        return BuildSlider(rect, label, 24f, 14f, defaultValue, min, max, value, filter, onChanged, onComplete, id);
    }
    // The slider itself, around a background and label the caller has laid out.
    internal static UISlider BuildSlider(
        RectTransform rect,
        TextMeshProUGUI label,
        float fontSize,
        float valuePad,
        float defaultValue,
        float min,
        float max,
        float value,
        Func<float, float> filter,
        Action<float> onChanged,
        Action<float> onComplete,
        string id
    ) {
        RectTransform clipRect = Stretch("FillClip", rect);
        Image clipImg = clipRect.gameObject.AddComponent<Image>();
        clipImg.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        clipImg.type = Image.Type.Sliced;
        clipImg.raycastTarget = false;
        clipRect.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        clipRect.SetAsFirstSibling();
        RectTransform fillRect = Stretch("Fill", clipRect);
        fillRect.anchorMin = new Vector2(-1f, 0f);
        fillRect.anchorMax = new Vector2(0f, 1f);
        fillRect.pivot = new Vector2(0f, 0.5f);
        Image fillImg = fillRect.gameObject.AddComponent<Image>();
        fillImg.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        fillImg.type = Image.Type.Sliced;
        fillRect.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        Image changeUpImg = AddSmallChangedCircle(fillRect).GetComponent<Image>();
        Image changeImg = AddSmallChangedCircle(rect).GetComponent<Image>();
        changeImg.transform.SetAsFirstSibling();
        RectTransform inputRect = Stretch("ValueInput", rect);
        inputRect.gameObject.SetActive(false);
        inputRect.offsetMax = new Vector2(-valuePad, 0f);
        // The control takes the pointer; the field only shows and edits the value.
        inputRect.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
        inputRect.gameObject.AddComponent<RectMask2D>();
        TextMeshProUGUI preview = ValueLabel(inputRect, fontSize);
        preview.richText = true;
        preview.color = new Color(1f, 1f, 1f, 0.6f);
        TMP_InputField field = inputRect.gameObject.AddComponent<TMP_InputField>();
        TextMeshProUGUI valueText = ValueLabel(inputRect, fontSize);
        valueText.richText = false;
        field.textViewport = inputRect;
        field.textComponent = valueText;
        // Arrow keys must not walk from slider to slider.
        field.navigation = new Navigation { mode = Navigation.Mode.None };
        EventTrigger trigger = rect.gameObject.AddComponent<EventTrigger>();
        UISlider slider = null;
        Image outline = AddOutlineHover(rect.gameObject, trigger, () => slider?.HoverOutline ?? UIColors.ObjectActive);
        slider = new UISlider(
            id, rect, fillRect, fillImg, label, field, changeImg, changeUpImg, outline, preview,
            defaultValue, min, max, value, filter, onChanged, onComplete
        );
        inputRect.gameObject.SetActive(true);
        // Unity 6 gives the field a wrap mode that counts its trailing zero-width caret sentinel.
        TextCompat.NoWrap(valueText);
        TextCompat.NoWrap(preview);
        WireSliderPointer(slider, rect, trigger);
        AddValueZone(slider, rect, valueText);
        return slider;
    }
    private static RectTransform Stretch(string name, Transform parent) {
        GameObject obj = new(name);
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }
    private static TextMeshProUGUI ValueLabel(Transform parent, float fontSize) {
        TextMeshProUGUI text = AddText(parent, true);
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Right;
        text.verticalAlignment = VerticalAlignmentOptions.Middle;
        text.rectTransform.pivot = new Vector2(1f, 0.5f);
        text.raycastTarget = false;
        text.text = "";
        return text;
    }
    private static void WireSliderPointer(UISlider slider, RectTransform rect, EventTrigger trigger) {
        bool dragging = false;
        bool completed = false;
        void SetFromMouse() {
            float width = rect.rect.width;
            if(width <= 0f) return;
            Vector2 local = rect.InverseTransformPoint(UnityEngine.Input.mousePosition);
            slider.Set(Mathf.Lerp(slider.Min, slider.Max, Mathf.Clamp01((local.x + (width * 0.5f)) / width)));
        }
        void Complete() {
            if(completed) return;
            completed = true;
            slider.OnComplete?.Invoke(slider.Value);
        }
        UnityUtils.AddClickEvent(trigger, e => {
            switch(e.button) {
                case InputButton.Left:
                    if(dragging || completed) break;
                    SetFromMouse();
                    Complete();
                    break;
                case InputButton.Middle:
                    if(MainCore.Conf.MiddleClickToDefault) slider.Reset();
                    break;
            }
        });
        UnityUtils.AddEvent(EventTriggerType.PointerDown, e => {
            if(e.button == InputButton.Left) completed = false;
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.BeginDrag, _ => {
            if(!UnityEngine.Input.GetMouseButton(0)) return;
            completed = false;
            dragging = true;
            SetFromMouse();
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.Drag, _ => {
            if(dragging && UnityEngine.Input.GetMouseButton(0)) SetFromMouse();
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.EndDrag, _ => {
            if(!dragging) return;
            dragging = false;
            Complete();
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerUp, e => {
            if(e.button != InputButton.Left || !dragging) return;
            if(UnityUtils.ReleasedInside(e, rect)) SetFromMouse();
            dragging = false;
            Complete();
        }, trigger);
        PressHandler.Attach(rect.gameObject, trigger).OnDisabled = () => {
            dragging = false;
            slider.ResetShake();
        };
    }
    // The right end of the slider edits the value as text.
    private static void AddValueZone(UISlider slider, RectTransform rect, TextMeshProUGUI valueText) {
        RectTransform zone = Stretch("ValueEditZone", rect);
        zone.anchorMin = new Vector2(1f, 0f);
        zone.pivot = new Vector2(1f, 0.5f);
        zone.sizeDelta = new Vector2(110f, 0f);
        zone.gameObject.AddComponent<EmptyGraphic>().raycastTarget = true;
        EventTrigger trigger = zone.gameObject.AddComponent<EventTrigger>();
        UnityUtils.AddClickEvent(trigger, e => {
            switch(e.button) {
                case InputButton.Left:
                    if(!slider.EditField.isFocused) FocusField(slider.EditField);
                    break;
                case InputButton.Middle:
                    if(MainCore.Conf.MiddleClickToDefault) slider.Reset();
                    break;
            }
        });
        UnityUtils.AddEvent(EventTriggerType.PointerEnter, _ => {
            if(!slider.EditField.isFocused) valueText.color = UIColors.ObjectActiveLightBright;
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerExit, _ => valueText.color = Color.white, trigger);
    }
    internal static void FocusField(TMP_InputField field) {
        if(EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        field.Select();
        field.ActivateInputField();
    }
    public static UISlider SnapSlider(
        Transform body, string label, string id,
        float defVal, float min, float max, float val,
        string format, float step,
        Action<float> setter,
        Action live, Action save
    ) {
        float Snap(float v) => Mathf.Clamp(Mathf.Round(v / step) * step, min, max);
        UISlider s = Slider(
            Row(body),
            defVal, min, max, val,
            Snap, null, null,
            label, id
        );
        s.Format = format;
        s.OnChanged = v => { setter(v); live?.Invoke(); };
        s.OnComplete = v => { setter(v); live?.Invoke(); save?.Invoke(); };
        return s;
    }
}
