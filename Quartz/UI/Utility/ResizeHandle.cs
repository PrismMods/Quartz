using Quartz.Core;
using Quartz.Resource;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Quartz.UI.Utility;
public enum ResizeHandleType {
    Top,
    Left,
    Right,
    Bottom,
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight
}
public class ResizeHandle : MonoBehaviour {
    public ResizeHandleType Type;
    public RectTransform Panel;
    public RectTransform PanelParent;
    private Vector2 startMouse;
    private Vector2 startSize;
    private Vector2 startPos;
    private bool hovered;
    private bool dragging;
    public const float MIN_WIDTH = 900f;
    public const float MIN_HEIGHT = 500f;
    private ResizeCursorShape Shape => Type switch {
        ResizeHandleType.Left or ResizeHandleType.Right => ResizeCursorShape.Horizontal,
        ResizeHandleType.Top or ResizeHandleType.Bottom => ResizeCursorShape.Vertical,
        ResizeHandleType.TopRight or ResizeHandleType.BottomLeft => ResizeCursorShape.DiagNESW,
        _ => ResizeCursorShape.DiagNWSE,
    };
    private void Awake() {
        enabled = false;
        var trigger = gameObject.AddComponent<EventTrigger>();
        UnityUtils.AddEvent(EventTriggerType.PointerDown, _ => {
            dragging = true;
            enabled = true;
            OnPointerDownInternal();
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.Drag, _ => OnDragInternal(), trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerUp, _ => {
            dragging = false;
            if(!hovered) {
                enabled = false;
                NativeCursor.Reset();
            }
            if(Panel != null && Panel.sizeDelta != startSize) {
                UICore.SavePanelSize();
            }
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerEnter, _ => {
            hovered = true;
            enabled = true;
            NativeCursor.Apply(Shape);
        }, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerExit, _ => {
            hovered = false;
            if(!dragging) {
                enabled = false;
                NativeCursor.Reset();
            }
        }, trigger);
    }
    private void Update() {
        if(hovered || dragging) NativeCursor.Apply(Shape);
        else enabled = false;
    }
    private void OnDisable() {
        if(hovered || dragging) {
            hovered = false;
            dragging = false;
            enabled = false;
            NativeCursor.Reset();
        }
    }
    private void OnPointerDownInternal() {
        startSize = Panel.sizeDelta;
        startPos = Panel.anchoredPosition;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            PanelParent,
            Input.mousePosition,
            null,
            out startMouse
        );
    }
    public void OnDragInternal() {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            PanelParent,
            Input.mousePosition,
            null,
            out Vector2 currentMouse
        );
        Vector2 delta = currentMouse - startMouse;
        Vector2 newSize = startSize;
        Vector2 newPos = startPos;
        float minW = MIN_WIDTH / MainCore.Conf.UIScale;
        float minH = MIN_HEIGHT / MainCore.Conf.UIScale;
        Vector2 pivot = Panel.pivot;
        if(Type is ResizeHandleType.Right or ResizeHandleType.TopRight or ResizeHandleType.BottomRight) {
            newSize.x = Mathf.Max(minW, startSize.x + delta.x);
        } else if(Type is ResizeHandleType.Left or ResizeHandleType.TopLeft or ResizeHandleType.BottomLeft) {
            newSize.x = Mathf.Max(minW, startSize.x - delta.x);
        }
        if(Type is ResizeHandleType.Top or ResizeHandleType.TopLeft or ResizeHandleType.TopRight) {
            newSize.y = Mathf.Max(minH, startSize.y + delta.y);
        } else if(Type is ResizeHandleType.Bottom or ResizeHandleType.BottomLeft or ResizeHandleType.BottomRight) {
            newSize.y = Mathf.Max(minH, startSize.y - delta.y);
        }
        Vector2 sizeDiff = newSize - startSize;
        if(Type is ResizeHandleType.Right or ResizeHandleType.TopRight or ResizeHandleType.BottomRight) {
            newPos.x = startPos.x + (sizeDiff.x * (1f - pivot.x));
        } else if(Type is ResizeHandleType.Left or ResizeHandleType.TopLeft or ResizeHandleType.BottomLeft) {
            newPos.x = startPos.x - (sizeDiff.x * pivot.x);
        }
        if(Type is ResizeHandleType.Top or ResizeHandleType.TopLeft or ResizeHandleType.TopRight) {
            newPos.y = startPos.y + (sizeDiff.y * (1f - pivot.y));
        } else if(Type is ResizeHandleType.Bottom or ResizeHandleType.BottomLeft or ResizeHandleType.BottomRight) {
            newPos.y = startPos.y - (sizeDiff.y * pivot.y);
        }
        Panel.sizeDelta = newSize;
        Panel.anchoredPosition = newPos;
    }
    private static readonly ResizeHandleType[] HandleOrder = {
        ResizeHandleType.TopLeft,
        ResizeHandleType.Top,
        ResizeHandleType.TopRight,
        ResizeHandleType.Left,
        ResizeHandleType.Right,
        ResizeHandleType.BottomLeft,
        ResizeHandleType.Bottom,
        ResizeHandleType.BottomRight
    };
    private const float RING = 12f;
    private const float CORNER = 20f;
    // The grip's dots sit inside the window, so its corner reaches further in.
    private const float GRIP = 24f;
    private const float GRIP_INSET = 7f;
    private const float GRIP_DOT = 2.5f;
    private const float GRIP_PITCH = 5f;
    public static void CreateResizeHandles(RectTransform panel, RectTransform panelParent) {
        GameObject frameObj = new("ResizeFrame");
        frameObj.transform.SetParent(panelParent, false);
        RectTransform frame = frameObj.AddComponent<RectTransform>();
        frame.anchorMin = panel.anchorMin;
        frame.anchorMax = panel.anchorMax;
        frame.pivot = panel.pivot;
        GameObject handlesObj = new("Handles");
        handlesObj.transform.SetParent(frame, false);
        RectTransform handles = handlesObj.AddComponent<RectTransform>();
        handles.anchorMin = Vector2.zero;
        handles.anchorMax = Vector2.one;
        handles.offsetMin = Vector2.zero;
        handles.offsetMax = Vector2.zero;
        foreach(ResizeHandleType type in HandleOrder) {
            GameObject handle = new($"Resize_{type}");
            handle.transform.SetParent(handles, false);
            RectTransform rect = handle.AddComponent<RectTransform>();
            switch(type) {
                case ResizeHandleType.Top:
                    rect.anchorMin = new(0, 1);
                    rect.anchorMax = new(1, 1);
                    rect.offsetMin = new(CORNER, -RING);
                    rect.offsetMax = new(-CORNER, 0f);
                    break;
                case ResizeHandleType.Bottom:
                    rect.anchorMin = new(0, 0);
                    rect.anchorMax = new(1, 0);
                    rect.offsetMin = new(CORNER, 0f);
                    rect.offsetMax = new(-CORNER, RING);
                    break;
                case ResizeHandleType.Left:
                    rect.anchorMin = new(0, 0);
                    rect.anchorMax = new(0, 1);
                    rect.offsetMin = new(0f, CORNER);
                    rect.offsetMax = new(RING, -CORNER);
                    break;
                case ResizeHandleType.Right:
                    rect.anchorMin = new(1, 0);
                    rect.anchorMax = new(1, 1);
                    rect.offsetMin = new(-RING, CORNER);
                    rect.offsetMax = new(0f, -CORNER);
                    break;
                case ResizeHandleType.TopLeft:
                    rect.anchorMin = rect.anchorMax = new(0, 1);
                    rect.pivot = new(0f, 1f);
                    rect.anchoredPosition = Vector2.zero;
                    rect.sizeDelta = new(CORNER, CORNER);
                    break;
                case ResizeHandleType.TopRight:
                    rect.anchorMin = rect.anchorMax = new(1, 1);
                    rect.pivot = new(1f, 1f);
                    rect.anchoredPosition = Vector2.zero;
                    rect.sizeDelta = new(CORNER, CORNER);
                    break;
                case ResizeHandleType.BottomLeft:
                    rect.anchorMin = rect.anchorMax = new(0, 0);
                    rect.pivot = new(0f, 0f);
                    rect.anchoredPosition = Vector2.zero;
                    rect.sizeDelta = new(CORNER, CORNER);
                    break;
                case ResizeHandleType.BottomRight:
                    rect.anchorMin = rect.anchorMax = new(1, 0);
                    rect.pivot = new(1f, 0f);
                    rect.anchoredPosition = Vector2.zero;
                    rect.sizeDelta = new(RING + GRIP, RING + GRIP);
                    CreateGrip(rect);
                    break;
            }
            Image image = handle.AddComponent<Image>();
            image.color = Color.clear;
            ResizeHandle resize = handle.AddComponent<ResizeHandle>();
            resize.Type = type;
            resize.Panel = panel;
            resize.PanelParent = panelParent;
        }
        ResizeFrame follow = frameObj.AddComponent<ResizeFrame>();
        follow.Panel = panel;
        follow.Self = frame;
        follow.Handles = handlesObj;
        follow.Group = handlesObj.AddComponent<CanvasGroup>();
        follow.Group.alpha = 0f;
        follow.Ring = RING;
    }
    // Six dots in a triangle, in the corner of the window.
    private static void CreateGrip(RectTransform corner) {
        for(int x = 0; x < 3; x++)
            for(int y = 0; x + y < 3; y++) {
                GameObject dot = new("Dot");
                dot.transform.SetParent(corner, false);
                RectTransform rect = dot.AddComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = rect.pivot = new(1f, 0f);
                float edge = RING + GRIP_INSET;
                rect.anchoredPosition = new(-edge - (x * GRIP_PITCH), edge + (y * GRIP_PITCH));
                rect.sizeDelta = new(GRIP_DOT, GRIP_DOT);
                Image image = dot.AddComponent<Image>();
                Color color = UIColors.TextSecondary;
                color.a = 0.6f;
                image.color = color;
                image.raycastTarget = false;
            }
    }
}
public sealed class ResizeFrame : MonoBehaviour {
    public RectTransform Panel;
    public RectTransform Self;
    private const float FadeSeconds = 0.25f;
    public GameObject Handles;
    internal CanvasGroup Group;
    public float Ring;
    private Vector2 lastPanelPos;
    private Vector2 lastPanelSize;
    private bool hasApplied;
    private void LateUpdate() {
        if(Panel == null || Self == null) return;
        Vector2 panelPos = Panel.anchoredPosition;
        Vector2 panelSize = Panel.sizeDelta;
        if(!hasApplied || panelPos != lastPanelPos || panelSize != lastPanelSize) {
            Self.anchoredPosition = panelPos;
            Self.sizeDelta = panelSize + new Vector2(Ring * 2f, Ring * 2f);
            lastPanelPos = panelPos;
            lastPanelSize = panelSize;
            hasApplied = true;
        }
        if(Handles == null || Group == null) return;
        bool active = Panel.gameObject.activeInHierarchy;
        bool show = active && UICore.PanelInteractive;
        // A window that is gone takes them along; one that is only busy lets them fade.
        float nextAlpha = active
            ? Mathf.MoveTowards(Group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime / FadeSeconds)
            : 0f;
        if(Group.alpha != nextAlpha) Group.alpha = nextAlpha;
        if(Group.blocksRaycasts != show) Group.blocksRaycasts = show;
        bool visible = show || nextAlpha > 0f;
        if(Handles.activeSelf != visible) Handles.SetActive(visible);
    }
}
