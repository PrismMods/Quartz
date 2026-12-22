#if QUARTZ_CLASSIC_UI
using Quartz.UI.Objects.Impl;
#endif
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Quartz.UI.Utility;
// Holding fills the button red from the left and confirms when full; Shift confirms at once, letting go drains it.
// Ported from Overlayer's HoldToConfirm (GPLv3, see THIRD-PARTY-NOTICES.md).
internal sealed class HoldToConfirm : MonoBehaviour {
    private const float Duration = 0.55f;
    private const float DrainDuration = 0.18f;
    private static readonly Color FillRed = new(0.90f, 0.20f, 0.26f, 0.90f);
    private static readonly Color OutlineRed = new(0.95f, 0.22f, 0.28f, 1f);
    private RectTransform fill;
    private Image outline;
    private Action onConfirm;
    private float progress;
    private bool holding, hovered;
#if QUARTZ_CLASSIC_UI
    internal static void Attach(UIButton button, Action onConfirm) {
        button.OnClick = null;
        Attach(button.Rect.gameObject, button.Background, onConfirm);
    }
#endif
    internal static void Attach(GameObject button, Image background, Action onConfirm) {
        RectTransform clip = Stretch("HoldFillClip", button.transform);
        clip.SetAsFirstSibling();
        clip.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        Image clipImage = clip.gameObject.AddComponent<Image>();
        clipImage.sprite = background.sprite;
        clipImage.type = background.type;
        clipImage.raycastTarget = false;
        clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        RectTransform fill = Stretch("Fill", clip);
        fill.anchorMax = new Vector2(0f, 1f);
        Image fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = FillRed;
        fillImage.raycastTarget = false;
        Transform hover = button.transform.Find("Hover");
        HoldToConfirm hold = button.AddComponent<HoldToConfirm>();
        hold.fill = fill;
        hold.outline = hover != null ? hover.GetComponent<Image>() : null;
        hold.onConfirm = onConfirm;
        hold.enabled = false;
        EventTrigger trigger = button.GetComponent<EventTrigger>() ?? button.AddComponent<EventTrigger>();
        UnityUtils.AddEvent(EventTriggerType.PointerEnter, _ => hold.hovered = true, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerExit, _ => {
            hold.hovered = false;
            hold.holding = false;
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerUp, _ => hold.holding = false, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerDown, e => {
            if(e.button == PointerEventData.InputButton.Left) hold.Press();
        }, trigger);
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
    private static bool ShiftHeld() => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    private void Press() {
        holding = true;
        enabled = true;
    }
    // Only runs while filling or draining.
    private void Update() {
        if(!Input.GetMouseButton(0)) holding = false;
        float dt = Time.unscaledDeltaTime;
        progress = holding
            ? ShiftHeld() ? 1f : Mathf.Min(1f, progress + (dt / Duration))
            : Mathf.Max(0f, progress - (dt / DrainDuration));
        bool confirmed = progress >= 1f;
        if(confirmed) holding = false;
        if(confirmed || progress <= 0f) {
            progress = 0f;
            enabled = holding;
        }
        Show();
        if(confirmed) onConfirm?.Invoke();
    }
    private void Show() {
        fill.anchorMax = new Vector2(progress, 1f);
        if(outline == null) return;
        Color rest = hovered ? UIColors.ObjectActive : new Color(1f, 1f, 1f, 0f);
        outline.color = Color.Lerp(rest, OutlineRed, progress);
    }
    private void OnDisable() {
        if(gameObject.activeInHierarchy) return;
        holding = false;
        hovered = false;
        progress = 0f;
        enabled = false;
        Show();
    }
}
