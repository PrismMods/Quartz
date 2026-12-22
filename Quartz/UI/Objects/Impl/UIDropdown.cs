using Quartz.Core;
using Quartz.Resource;
using Quartz.UI.Generator;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using GTweens.Tweens;
using Quartz.Tween;
using GTweens.Builders;
using GTweens.Easings;
using TMPro;
using Quartz.Compat.Game;
namespace Quartz.UI.Objects.Impl;
// Behaviour ported from O5Kit's O5Dropdown (LGPLv3, see THIRD-PARTY-NOTICES.md).
public class UIDropDown<T> : UIObject {
    public T DefaultValue { get; }
    public T Value { get; private set; }
    public IReadOnlyList<T> Values { get; private set; }
    public Func<T, string> Display { get; }
    public Action<T> OnChanged { get; }
    public TextMeshProUGUI Label { get; }
    public Image TriangleImage { get; }
    public RectTransform TriangleRect { get; }
    public Image ChangedImage { get; }
    public GameObject ListObject { get; }
    public RectTransform ListRect { get; }
    public CanvasGroup ListCanvasGroup { get; }
    public bool Expanded { get; private set; }
    public Action OnLayoutChanged;
    public Func<T, TMP_FontAsset> ItemFont;
    // Closed-row text when it differs from the list items, e.g. "Anchor: Bottom Center".
    private Func<T, string> headerDisplay;
    public Func<T, string> HeaderDisplay {
        get => headerDisplay;
        set {
            headerDisplay = value;
            if(Label != null && !IsDisposed) Label.text = HeaderText(Value);
        }
    }
    private int SelectedIndex() {
        for(int i = 0; i < Values.Count; i++)
            if(EqualityComparer<T>.Default.Equals(Values[i], Value)) return i;
        return -1;
    }
    private IndexIndicator indicator;
    internal IndexIndicator Indicator {
        set {
            indicator = value;
            RefreshIndicator();
        }
    }
    private void RefreshIndicator() {
        if(indicator != null) indicator.Show(Values.Count, SelectedIndex());
    }
    private string HeaderText(T value) => headerDisplay != null ? headerDisplay(value) : Display(value);
    private readonly List<(T item, TextMeshProUGUI text)> rowTexts = [];
    private bool listDirty = true;
    private bool itemFontsApplied;
    private GTween triangleSeq;
    private GTween changeSeq;
    public UIDropDown(
        string id,
        RectTransform rect,
        TextMeshProUGUI label,
        Image triangleImage,
        RectTransform triangleRect,
        Image changedImage,
        GameObject listObject,
        RectTransform listRect,
        CanvasGroup listCanvasGroup,
        IReadOnlyList<T> values,
        Func<T, string> display,
        T defaultValue,
        T value,
        Action<T> onChanged
    ) : base(id, rect) {
        Label = label;
        TriangleImage = triangleImage;
        TriangleRect = triangleRect;
        ChangedImage = changedImage;
        ListObject = listObject;
        ListRect = listRect;
        ListCanvasGroup = listCanvasGroup;
        Values = values;
        Display = display;
        DefaultValue = defaultValue;
        Value = value;
        OnChanged = onChanged;
        Label.text = HeaderText(Value);
        UpdateVisual(true);
    }
    public void Set(T value, bool invoke = true) {
        if(IsDisposed) return;
        bool changed = !EqualityComparer<T>.Default.Equals(Value, value);
        Value = value;
        Label.text = HeaderText(Value);
        RefreshIndicator();
        if(invoke) OnChanged?.Invoke(value);
        UpdateVisual(true);
        if(Expanded) OnLayoutChanged?.Invoke();
        FlashIfExternal(changed, invoke);
    }
    public void SetValues(IReadOnlyList<T> values) {
        if(IsDisposed) return;
        Values = values;
        listDirty = true;
        itemFontsApplied = false;
        if(Expanded) RebuildList();
        else RefreshIndicator();
        if(!Values.Contains(Value) && Values.Count > 0) Set(Values[0], false);
        if(Expanded) OnLayoutChanged?.Invoke();
    }
    public void Reset() => Set(DefaultValue);
    public void RefreshLanguage() {
        if(Label != null) Label.text = HeaderText(Value);
        if(listDirty) return;
        for(int i = 0; i < rowTexts.Count; i++) {
            (T item, TextMeshProUGUI text) = rowTexts[i];
            if(text != null) text.text = Display(item);
        }
    }
    public void SetExpanded(bool expanded) {
        if(IsDisposed) return;
        Expanded = expanded;
        if(expanded) {
            if(listDirty) RebuildList();
            else if(!itemFontsApplied) ApplyItemFonts();
        }
        if(ListObject != null) ListObject.SetActive(expanded);
        UpdateVisual();
        OnLayoutChanged?.Invoke();
    }
    private void ApplyItemFonts() {
        if(ItemFont == null) return;
        itemFontsApplied = true;
        for(int i = 0; i < rowTexts.Count; i++) {
            (T item, TextMeshProUGUI text) = rowTexts[i];
            if(text == null) continue;
            TMP_FontAsset font = ItemFont(item);
            if(font == null) continue;
            if(text.font != font) text.font = font;
            if(text.GetComponent<FontExempt>() == null) text.gameObject.AddComponent<FontExempt>();
        }
    }
    public void ToggleExpanded() => SetExpanded(!Expanded);
    public void UpdateVisual(bool noAnimate = false) {
        if(IsDisposed) return;
        triangleSeq?.Kill();
        changeSeq?.Kill();
        bool isDefault = DefaultValue == null || EqualityComparer<T>.Default.Equals(DefaultValue, Value);
        if(noAnimate) {
            TriangleRect.localRotation = Expanded ? Quaternion.Euler(0f, 0f, 180f) : Quaternion.identity;
            TriangleImage.color = Expanded ? UIColors.ObjectActive : UIColors.ObjectInactive;
            Color c = ChangedImage.color;
            c.a = isDefault ? 0f : 1f;
            ChangedImage.color = c;
            return;
        }
        triangleSeq = GTweenSequenceBuilder.New()
            .Join(
                TriangleRect.GTRotate(Expanded ? new Vector3(0f, 0f, 180f) : Vector3.zero, 0.4f)
                    .SetEasing(Easing.OutBack)
            )
            .Join(
                TriangleImage.GTColor(Expanded ? UIColors.ObjectActive : UIColors.ObjectInactive, 0.2f)
                    .SetEasing(Easing.OutSine)
            ).Build();
        MainCore.TC.Play(triangleSeq);
        changeSeq = ChangedImage.GTAlpha(isDefault ? 0f : 1f, 0.2f).SetEasing(Easing.OutSine);
        MainCore.TC.Play(changeSeq);
    }
    public void RebuildList() {
        if(IsDisposed || ListObject == null) return;
        listDirty = false;
        itemFontsApplied = false;
        for(int i = ListObject.transform.childCount - 1; i >= 0; i--)
            Object.Destroy(ListObject.transform.GetChild(i).gameObject);
        rowTexts.Clear();
        for(int i = 0; i < Values.Count; i++) {
            T item = Values[i];
            GameObject row = new("Row");
            row.transform.SetParent(ListObject.transform, false);
            RectTransform rowRect = row.AddComponent<RectTransform>();
            rowRect.sizeDelta = new(0f, 50f);
            Image rowImage = row.AddComponent<Image>();
            rowImage.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
            rowImage.type = Image.Type.Sliced;
            rowImage.color = Color.clear;
            TextMeshProUGUI rowText = GenerateUI.AddText(rowRect);
            rowText.text = Display(item);
            TextCompat.NoWrap(rowText);
            rowText.overflowMode = TextOverflowModes.Ellipsis;
            rowText.rectTransform.offsetMax = new(-16f, 0f);
            rowTexts.Add((item, rowText));
            EventTrigger trigger = row.AddComponent<EventTrigger>();
            GTween hoverSeq = null;
            UnityUtils.AddEvent(EventTriggerType.PointerEnter, _ => {
                hoverSeq?.Kill();
                hoverSeq = rowImage.GTColor(UIColors.ObjectActive, 0.12f).SetEasing(Easing.OutSine);
                MainCore.TC.Play(hoverSeq);
            }, trigger);
            UnityUtils.AddEvent(EventTriggerType.PointerExit, _ => {
                hoverSeq?.Kill();
                hoverSeq = rowImage.GTColor(Color.clear, 0.12f).SetEasing(Easing.OutSine);
                MainCore.TC.Play(hoverSeq);
            }, trigger);
            UnityUtils.AddClickEvent(trigger, e => {
                if(e.button != PointerEventData.InputButton.Left) return;
                Set(item);
                rowImage.color = Color.clear;
                SetExpanded(false);
            });
        }
        if(Expanded) ApplyItemFonts();
        RefreshIndicator();
    }
    public override void SetBlocked(bool blocked, bool noAnimate = false) {
        base.SetBlocked(blocked, noAnimate);
        if(Expanded) SetExpanded(false);
    }
    public override void Dispose() {
        if(IsDisposed) return;
        triangleSeq?.Kill();
        changeSeq?.Kill();
        triangleSeq = null;
        changeSeq = null;
        base.Dispose();
    }
}
