using GTweens.Easings;
using GTweens.Extensions;
using GTweens.Tweens;
using Quartz.Core;
using Quartz.Prism;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Utility;
// Drag, fling and clamping ported from O5Kit's UIScrollController (LGPLv3, see THIRD-PARTY-NOTICES.md).
public class UIScrollController : MonoBehaviour {
    private const float FlingFriction = 2.2f;
    // Content units per second.
    private const float FlingMinVelocity = 250f;
    private const float FlingStopVelocity = 15f;
    private const float FlingMaxVelocity = 9000f;
    // A pointer held still this long before release does not fling.
    private const float FlingStillTime = 0.06f;
    public RectTransform content;
    public RectTransform viewport;
    public float scrollDuration = 0.2f;
    public Easing scrollEase = Easing.OutCirc;
    // Empty padding around the viewport that still belongs to this view; a left press in its right strip drags like a right press.
    public float gutter;
    private bool dragging;
    private int dragButton = 1;
    private bool shiftDrag;
    private float shiftY;
    private float lastLocalY;
    private float dragVelocity;
    private float lastMoveTime;
    private float flingVelocity;
    private float targetY;
    private GTween scrollTween;
    private float tweenedTo = float.NaN;
    private void Awake() {
        if(content != null) targetY = content.anchoredPosition.y;
    }
    private void OnDisable() {
        dragging = false;
        flingVelocity = 0f;
    }
    private void Update() {
        if(content == null || viewport == null) return;
        ClampPosition();
        HandleWheel();
        HandleDrag();
        HandleFling();
        // Content that shrank under the offset (an open section deleted at the page's end) left the view past its end, blank,
        // until the next wheel notch. Checked here, a frame on: a deleted row is destroyed and laid out only after the frame.
        float max = MaxOffset;
        if(targetY > max) {
            targetY = max;
            SnapToTarget();
        }
    }
    public float Offset => targetY;
    public float MaxOffset =>
        content == null || viewport == null ? 0f : Mathf.Max(0f, content.rect.height - viewport.rect.height);
    internal bool DragScrolling => dragging;
    private bool Gliding => scrollTween != null && scrollTween.IsPlaying;
    internal bool ContainsPointer() {
        if(!PointerLocal(out Vector2 local)) return false;
        Rect rect = viewport.rect;
        return local.x >= rect.xMin - gutter && local.x <= rect.xMax + gutter
            && local.y >= rect.yMin - gutter && local.y <= rect.yMax + gutter;
    }
    private bool PointerOverRightGutter() {
        if(gutter <= 0f || !PointerLocal(out Vector2 local)) return false;
        Rect rect = viewport.rect;
        return local.x >= rect.xMax && local.x <= rect.xMax + gutter && local.y >= rect.yMin && local.y <= rect.yMax;
    }
    private bool PointerLocal(out Vector2 local) {
        local = default;
        return viewport != null
            && RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, Input.mousePosition, null, out local);
    }
    private static readonly List<RectTransform> captures = [];
    public static void AddInputCapture(RectTransform region) {
        if(region != null && !captures.Contains(region)) captures.Add(region);
    }
    public static void RemoveInputCapture(RectTransform region) => captures.Remove(region);
    private static bool PointerOverCapture(RectTransform self) {
        for(int i = captures.Count - 1; i >= 0; i--) {
            RectTransform region = captures[i];
            if(region == null) {
                captures.RemoveAt(i);
                continue;
            }
            // A view inside a captured region is what the region captures for.
            if(self.IsChildOf(region)) continue;
            if(region.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(region, Input.mousePosition, null)) return true;
        }
        return false;
    }
    // Content that shrank under the view would otherwise leave blank space and a stale target.
    private void ClampPosition() {
        float max = MaxOffset;
        if(targetY < 0f || targetY > max) {
            targetY = Mathf.Clamp(targetY, 0f, max);
            if(Gliding) MoveToTarget();
        }
        if(Gliding) return;
        float y = content.anchoredPosition.y;
        float clamped = Mathf.Clamp(y, 0f, max);
        if(Mathf.Abs(y - clamped) > 0.01f) {
            targetY = clamped;
            SnapToTarget();
        } else if(!dragging && Mathf.Abs(y - targetY) > 0.5f) {
            // Moved from outside: the visible position wins, or the next notch jumps.
            targetY = y;
        }
    }
    private void HandleWheel() {
        float wheel = Input.mouseScrollDelta.y;
        if(Mathf.Abs(wheel) <= 0.0001f) return;
        if(!ContainsPointer() || PointerOverCapture(viewport)) return;
        float max = MaxOffset;
        if(max <= 0f) return;
        flingVelocity = 0f;
        targetY = Mathf.Clamp(targetY - (wheel * MainCore.Conf.ScrollSpeed), 0f, max);
        MoveToTarget();
    }
    private void HandleDrag() {
        if(!dragging) TryBeginDrag();
        if(!dragging) return;
        // Held state, not the up edge: focus loss or a rebuild can swallow the edge.
        if(!Input.GetMouseButton(dragButton)) {
            EndDrag();
            return;
        }
        float max = MaxOffset;
        if(max <= 0f) return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, Input.mousePosition, null, out Vector2 local);
        float delta = local.y - lastLocalY;
        lastLocalY = local.y;
        // Both candidates are tracked for the whole drag, so Shift can switch between them at any moment.
        float previous = shiftY;
        shiftY = Mathf.Clamp(shiftY + (delta * MainCore.Conf.ScrollSensitivity), 0f, max);
        float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
        dragVelocity += (((shiftY - previous) / dt) - dragVelocity) * (1f - Mathf.Exp(-dt / 0.05f));
        if(Mathf.Abs(delta) > 0.0001f) lastMoveTime = Time.unscaledTime;
        shiftDrag = ShiftHeld();
        float next = shiftDrag
            ? shiftY
            : Mathf.Clamp01((viewport.rect.yMax - local.y) / viewport.rect.height) * max;
        if(Mathf.Abs(next - targetY) <= 0.0001f) return;
        targetY = next;
        MoveToTarget();
    }
    private void TryBeginDrag() {
        bool right = Input.GetMouseButtonDown(1) && ContainsPointer();
        bool left = !right && Input.GetMouseButtonDown(0) && PointerOverRightGutter() && UIPointer.IsOver(transform);
        if((!right && !left) || PointerOverCapture(viewport)) return;
        dragging = true;
        dragButton = right ? 1 : 0;
        shiftY = content.anchoredPosition.y;
        shiftDrag = false;
        dragVelocity = 0f;
        flingVelocity = 0f;
        lastMoveTime = Time.unscaledTime;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, Input.mousePosition, null, out Vector2 local);
        lastLocalY = local.y;
    }
    private void EndDrag() {
        dragging = false;
        if(!shiftDrag || Time.unscaledTime - lastMoveTime > FlingStillTime) return;
        if(Mathf.Abs(dragVelocity) < FlingMinVelocity) return;
        flingVelocity = Mathf.Clamp(dragVelocity, -FlingMaxVelocity, FlingMaxVelocity);
        targetY = content.anchoredPosition.y;
        SnapToTarget();
    }
    private static bool ShiftHeld() => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    private void HandleFling() {
        if(flingVelocity == 0f) return;
        float dt = Time.unscaledDeltaTime;
        float max = MaxOffset;
        float next = targetY + (flingVelocity * dt);
        flingVelocity *= Mathf.Exp(-FlingFriction * dt);
        if(next <= 0f || next >= max || Mathf.Abs(flingVelocity) < FlingStopVelocity) flingVelocity = 0f;
        targetY = Mathf.Clamp(next, 0f, max);
        SnapToTarget();
    }
    private void MoveToTarget() {
        if(!MainCore.Conf.ScrollEasing || !PrismBridge.SmoothScroll) {
            SnapToTarget();
            return;
        }
        if(Gliding ? tweenedTo.Equals(targetY) : Mathf.Abs(content.anchoredPosition.y - targetY) <= 0.01f) return;
        tweenedTo = targetY;
        scrollTween?.Kill();
        RectTransform moved = content;
        scrollTween = GTweenExtensions.Tween(
            () => moved == null ? 0f : moved.anchoredPosition.y,
            y => { if(moved != null) moved.anchoredPosition = new Vector2(moved.anchoredPosition.x, y); },
            targetY,
            scrollDuration
        )
        .SetEasing(scrollEase);
        MainCore.TC.Play(scrollTween);
    }
    private void SnapToTarget() {
        scrollTween?.Kill();
        scrollTween = null;
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, targetY);
    }
    public void JumpTo(float y) {
        if(content == null || viewport == null) return;
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        flingVelocity = 0f;
        targetY = Mathf.Clamp(y, 0f, MaxOffset);
        SnapToTarget();
    }
    public void ScrollTo(float y) {
        if(content == null || viewport == null) return;
        flingVelocity = 0f;
        targetY = Mathf.Clamp(y, 0f, MaxOffset);
        MoveToTarget();
    }
    public void SetContent(RectTransform content, RectTransform viewport) {
        scrollTween?.Kill();
        scrollTween = null;
        flingVelocity = 0f;
        this.content = content;
        this.viewport = viewport;
        if(content != null) targetY = content.anchoredPosition.y;
    }
}
