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
    private const float StepperButtonWidth = 30f;
    private const float StepperValueWidth = 84f;
    private const float StepperPad = 6f;
    private const float StepperClusterWidth = (StepperButtonWidth * 2f) + StepperValueWidth + (StepperPad * 2f);
    public static (RectTransform Left, RectTransform Right) SplitRow(
        Transform parent, float height = 50f, float rightInset = 250f, float gap = 12f
    ) {
        RectTransform row = Row(parent, height);
        RectTransform Half(string name, float anchorMin, float anchorMax, float left, float right) {
            RectTransform half = Stretch(name, row);
            half.anchorMin = new Vector2(anchorMin, 0f);
            half.anchorMax = new Vector2(anchorMax, 1f);
            half.offsetMin = new Vector2(left, 0f);
            half.offsetMax = new Vector2(right, 0f);
            return half;
        }
        return (
            Half("Left", 0f, 0.5f, 0f, -(rightInset + gap) * 0.5f),
            Half("Right", 0.5f, 1f, (gap - rightInset) * 0.5f, -rightInset)
        );
    }
    public static UIStepper Stepper(
        Transform parent, string label, string id,
        float defVal, float min, float max, float val,
        string format, float step,
        Action<float> setter,
        Action live, Action save,
        float rightInset = 250f
    ) {
        RectTransform rect = BackGround(rightInset);
        rect.SetParent(parent, false);
        TextMeshProUGUI text = AddText(rect);
        text.text = label;
        text.fontSize = 22f;
        LocalizeById(text, id, label);
        text.rectTransform.offsetMax = new Vector2(-(StepperClusterWidth + StepperPad), 0f);
        FitLine(text, 13f);
        Image changed = AddSmallChangedCircle(rect).GetComponent<Image>();
        RectTransform cluster = Stretch("Stepper", rect);
        cluster.anchorMin = new Vector2(1f, 0f);
        cluster.pivot = new Vector2(1f, 0.5f);
        cluster.offsetMin = new Vector2(-(StepperClusterWidth + StepperPad), StepperPad);
        cluster.offsetMax = new Vector2(-StepperPad, -StepperPad);
        RectTransform box = Stretch("Value", cluster);
        box.offsetMin = new Vector2(StepperButtonWidth + StepperPad, 0f);
        box.offsetMax = new Vector2(-(StepperButtonWidth + StepperPad), 0f);
        Image boxImg = box.gameObject.AddComponent<Image>();
        boxImg.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        boxImg.type = Image.Type.Sliced;
        boxImg.color = new Color(0f, 0f, 0f, 0.25f);
        RectTransform inputRect = Stretch("ValueInput", box);
        inputRect.offsetMin = new Vector2(4f, 0f);
        inputRect.offsetMax = new Vector2(-4f, 0f);
        inputRect.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
        inputRect.gameObject.AddComponent<RectMask2D>();
        TextMeshProUGUI valueText = AddText(inputRect, true);
        valueText.fontSize = 20f;
        valueText.alignment = TextAlignmentOptions.Center;
        valueText.raycastTarget = false;
        TMP_InputField field = AddField(inputRect.gameObject, inputRect, valueText, null);
        field.navigation = new Navigation { mode = Navigation.Mode.None };
        TextCompat.NoWrap(valueText);
        UIStepper stepper = new(id, rect, cluster, text, field, changed, defVal, min, max, step, val, format);
        stepper.OnChanged = v => { setter(v); live?.Invoke(); };
        stepper.OnComplete = v => { setter(v); live?.Invoke(); save?.Invoke(); };
        AddPress(rect.gameObject, btn => {
            if(btn == InputButton.Middle && MainCore.Conf.MiddleClickToDefault) stepper.Reset();
        });
        rect.GetComponent<PressHandler>().OnDisabled = () => {
            stepper.EndHold();
            stepper.EndScrub();
        };
        StepperButton(cluster, stepper, -1, "−");
        StepperButton(cluster, stepper, 1, "+");
        WireStepperValue(box, stepper, valueText);
        return stepper;
    }
    private static void StepperButton(RectTransform cluster, UIStepper stepper, int direction, string glyph) {
        RectTransform button = Stretch(direction < 0 ? "Minus" : "Plus", cluster);
        float edge = direction < 0 ? 0f : 1f;
        button.anchorMin = new Vector2(edge, 0f);
        button.anchorMax = new Vector2(edge, 1f);
        button.pivot = new Vector2(edge, 0.5f);
        button.sizeDelta = new Vector2(StepperButtonWidth, 0f);
        button.anchoredPosition = Vector2.zero;
        Image img = button.gameObject.AddComponent<Image>();
        img.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        img.type = Image.Type.Sliced;
        img.color = UIColors.ObjectButton;
        TextMeshProUGUI label = AddText(button, true);
        label.text = glyph;
        label.fontSize = 24f;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        EventTrigger trigger = button.gameObject.AddComponent<EventTrigger>();
        AddOutlineHover(button.gameObject, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerDown, e => {
            if(e.button == InputButton.Left) stepper.BeginHold(direction);
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerUp, e => {
            if(e.button == InputButton.Left) stepper.EndHold();
        }, trigger);
    }
    private static void WireStepperValue(RectTransform box, UIStepper stepper, TextMeshProUGUI valueText) {
        EventTrigger trigger = box.gameObject.AddComponent<EventTrigger>();
        float startX = 0f;
        bool scrubbed = false;
        UnityUtils.AddEvent(EventTriggerType.PointerDown, e => {
            if(e.button == InputButton.Left) scrubbed = false;
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.BeginDrag, e => {
            if(e.button != InputButton.Left || stepper.EditField.isFocused) return;
            scrubbed = true;
            startX = e.position.x;
            stepper.BeginScrub();
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.Drag, e => {
            if(!stepper.Scrubbing) return;
            float scale = box.lossyScale.x > 0.0001f ? box.lossyScale.x : 1f;
            stepper.Scrub((e.position.x - startX) / scale);
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.EndDrag, _ => stepper.EndScrub(), trigger);
        UnityUtils.AddClickEvent(trigger, e => {
            if(e.button != InputButton.Left || scrubbed || stepper.EditField.isFocused) return;
            FocusField(stepper.EditField);
        });
        UnityUtils.AddEvent(EventTriggerType.PointerEnter, _ => {
            if(!stepper.EditField.isFocused) valueText.color = UIColors.ObjectActiveLightBright;
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerExit, _ => valueText.color = Color.white, trigger);
    }
}
