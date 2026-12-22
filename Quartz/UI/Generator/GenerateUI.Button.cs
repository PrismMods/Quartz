using System.Globalization;
using Quartz.Core;
using Quartz.Localization;
using Quartz.Resource;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static UnityEngine.EventSystems.PointerEventData;
using GTweens.Tweens;
using GTweens.Easings;
using GTweens.Extensions;
using GTweens.Builders;
using Quartz.Tween;
using GTweenExtensions = GTweens.Extensions.GTweenExtensions;
using TMPro;
using Quartz.Compat.Game;
namespace Quartz.UI.Generator;
public static partial class GenerateUI {
    public static UIButton Button(
        Transform parent,
        Action onClick,
        string text,
        string id,
        float rightInset = 250f
    ) {
        RectTransform rect = BackGround(rightInset);
        rect.SetParent(parent, false);
        TextMeshProUGUI tmp = AddText(rect, true);
        tmp.text = text;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.margin = new Vector4(12f, 0f, 12f, 0f);
        LocalizeById(tmp, id, text);
        FitLine(tmp, 14f);
        Image bg = rect.GetComponent<Image>();
        bg.color = UIColors.ObjectButton;
        UIButton button = new(
            id,
            rect,
            tmp,
            bg,
            onClick
        );
        WireButton(button);
        return button;
    }
    internal static void WireButton(UIButton button, bool outline = true) {
        GameObject obj = button.Rect.gameObject;
        EventTrigger trigger = obj.GetComponent<EventTrigger>() ?? obj.AddComponent<EventTrigger>();
        if(outline) AddOutlineHover(obj, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerEnter, _ => button.OnHoverEnter(), trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerExit, _ => button.OnHoverExit(), trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerDown, e => {
            if(e.button == InputButton.Left) button.OnPressEnter();
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerUp, e => {
            if(e.button == InputButton.Left) button.OnPressExit(true);
        }, trigger);
        PressHandler.Attach(obj, trigger).OnDisabled = button.ResetScale;
    }
    // Acts on the press, as O5Kit's controls do; AddButton acts on the release.
    internal static EventTrigger AddPress(GameObject obj, Action<InputButton> onPress, bool outline = true) {
        EventTrigger trigger = obj.GetComponent<EventTrigger>() ?? obj.AddComponent<EventTrigger>();
        PressHandler.Attach(obj, trigger).OnPress = onPress;
        if(outline) AddOutlineHover(obj, trigger);
        return trigger;
    }
    public static void AddButton(GameObject obj, Action<InputButton> onClick, bool outline = true) {
        EventTrigger trigger = obj.AddComponent<EventTrigger>();
        AddClick(trigger, onClick);
        if(outline) {
            AddOutlineHover(obj, trigger);
        }
    }
    private static void AddClick(EventTrigger trigger, Action<InputButton> onClick)
        => UnityUtils.AddClickEvent(trigger, e => onClick?.Invoke(e.button));
    internal static Image AddOutlineHover(GameObject obj, EventTrigger trigger, Func<Color> hoverColor = null) {
        GTween hoverSeq = null;
        GameObject hover = new("Hover");
        hover.transform.SetParent(obj.transform, false);
        hover.transform.SetAsFirstSibling();
        RectTransform hoverRect = hover.AddComponent<RectTransform>();
        hoverRect.anchorMin = Vector2.zero;
        hoverRect.anchorMax = Vector2.one;
        hoverRect.pivot = new Vector2(0.5f, 0.5f);
        hoverRect.offsetMin = Vector2.zero;
        hoverRect.offsetMax = Vector2.zero;
        hover.AddComponent<LayoutElement>().ignoreLayout = true;
        Image hoverImage = hover.AddComponent<Image>();
        hoverImage.sprite = MainCore.Spr.Get(UISliceSprite.CircleOutline256P2048);
        hoverImage.type = Image.Type.Sliced;
        hoverImage.color = new Color(1f, 1f, 1f, 0f);
        void Fade(Func<Color> target) {
            hoverSeq?.Kill();
            Color start = hoverImage.color;
            hoverSeq = UITween.Progress(t => {
                if(hoverImage != null) hoverImage.color = Color.Lerp(start, target(), t);
            }, 0.1f);
        }
        hoverColor ??= static () => UIColors.ObjectActive;
        UnityUtils.AddEvent(EventTriggerType.PointerEnter, e => Fade(hoverColor), trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerExit, e => Fade(static () => new Color(1f, 1f, 1f, 0f)), trigger);
        return hoverImage;
    }
    public static void FixWidth(UIButton button, float width) {
        LayoutElement le = button.Rect.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = width;
        le.minWidth = width;
        le.flexibleWidth = 0f;
    }
    public static void MiniButton(Transform parent, string text, string key, float rightOffset, float width, Action onClick) {
        GameObject obj = new("MiniBtn_" + text);
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(rightOffset, 0f);
        rect.sizeDelta = new Vector2(width, 36f);
        Image img = obj.AddComponent<Image>();
        img.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        img.type = Image.Type.Sliced;
        img.color = UIColors.ObjectButton;
        var label = AddText(obj.transform, true);
        if(string.IsNullOrEmpty(key)) label.text = text;
        else Localize(label, key, text);
        label.fontSize = 18f;
        label.alignment = TextAlignmentOptions.Center;
        AddButton(obj, btn => {
            if(btn == InputButton.Left) onClick();
        });
    }
    public static Action<T> SegmentedControl<T>(
        Transform row,
        IReadOnlyList<T> values,
        Func<T, string> display,
        Func<T, string> localeKey,
        T value,
        Action<T> onChanged
    ) {
        HorizontalLayoutGroup layout = row.GetComponent<HorizontalLayoutGroup>();
        if(layout == null) {
            layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.padding = new RectOffset(0, 250, 0, 0);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
        }
        var options = new List<Segment<T>>();
        T current = value;
        Color Target(Segment<T> o) {
            bool selected = EqualityComparer<T>.Default.Equals(o.Value, current);
            Color rest = selected ? UIColors.ObjectButton : UIColors.ObjectBG;
            return o.Hovered ? Oklch.Hover(rest) : rest;
        }
        void Tint(Segment<T> o, float duration) {
            o.Tween?.Kill();
            if(o.Background != null) o.Tween = UITween.Color(o.Background, Target(o), duration);
        }
        void Refresh(bool animate) {
            foreach(Segment<T> o in options) {
                bool selected = EqualityComparer<T>.Default.Equals(o.Value, current);
                if(animate) Tint(o, 0.15f);
                else o.Background.color = Target(o);
                o.Label.color = selected ? Color.white : new Color(1f, 1f, 1f, 0.6f);
                o.Label.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
            }
        }
        foreach(T optValue in values) {
            string text = display(optValue);
            GameObject obj = new("Segment_" + text.Replace(" ", ""));
            obj.transform.SetParent(row, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            LayoutElement le = obj.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minHeight = 50f;
            le.preferredHeight = 50f;
            Image bg = obj.AddComponent<Image>();
            bg.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
            bg.type = Image.Type.Sliced;
            TextMeshProUGUI label = AddText(obj.transform, true);
            if(localeKey != null) Localize(label, localeKey(optValue), text);
            else label.text = text;
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = 22f;
            Segment<T> option = new() { Value = optValue, Background = bg, Label = label };
            EventTrigger trigger = AddPress(obj, btn => {
                if(btn != InputButton.Left) return;
                if(EqualityComparer<T>.Default.Equals(current, option.Value)) return;
                current = option.Value;
                Refresh(true);
                onChanged?.Invoke(option.Value);
            }, false);
            UnityUtils.AddEvent(EventTriggerType.PointerEnter, _ => {
                option.Hovered = true;
                Tint(option, 0.12f);
            }, trigger);
            UnityUtils.AddEvent(EventTriggerType.PointerExit, _ => {
                option.Hovered = false;
                Tint(option, 0.12f);
            }, trigger);
            options.Add(option);
        }
        Refresh(false);
        return v => {
            current = v;
            Refresh(true);
        };
    }
    private sealed class Segment<T> {
        internal T Value;
        internal Image Background;
        internal TextMeshProUGUI Label;
        internal bool Hovered;
        internal GTween Tween;
    }
}
