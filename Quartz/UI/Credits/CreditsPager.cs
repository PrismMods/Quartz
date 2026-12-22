using Quartz.UI.Generator;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Quartz.UI.Credits;
// Scrolls one whole page at a time. Scrolling leans on the page; enough weight tips it over to the next, less lets it fall back.
internal sealed class CreditsPager {
    // Weight of one wheel notch; a page tips at 1.
    private const float NotchWeight = 0.4f;
    // Dragging this share of the view weighs 1.
    private const float DragShare = 0.22f;
    // How far a page leans, in views, just before it tips; and at the ends, where it cannot.
    private const float Lean = 0.14f;
    private const float EndLean = 0.05f;
    private const float HoldSeconds = 0.16f;
    private const float TurnSeconds = 1.15f;
    // The rest of a wheel spin must not tip the next page too.
    private const float LockSeconds = 0.5f;
    private readonly RectTransform content, viewport;
    private readonly UIScrollController scroll;
    private readonly int count;
    private readonly List<Image> dots = [];
    private readonly CanvasGroup dotsGroup;
    private int page;
    private float weight, leaning, lastPush, from, turn = 1f, locked;
    private bool dragging;
    private float dragFrom;
    internal float Position { get; private set; }
    internal CreditsPager(RectTransform content, UIScrollController scroll, int count) {
        this.content = content;
        this.scroll = scroll;
        this.count = count;
        viewport = scroll.viewport;
        // Takes over from it; only its geometry is used.
        scroll.enabled = false;
        RectTransform holder = CreditsKit.Fill(CreditsKit.Rect("Dots", viewport));
        dotsGroup = holder.gameObject.AddComponent<CanvasGroup>();
        dotsGroup.alpha = 0f;
        for(int i = 0; i < count; i++) dots.Add(Dot(i, holder));
    }
    private Image Dot(int index, Transform holder) {
        GameObject hit = new("Dot");
        hit.transform.SetParent(holder, false);
        RectTransform rect = hit.AddComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0.5f);
        rect.sizeDelta = new Vector2(26f, 30f);
        rect.anchoredPosition = new Vector2(-6f, (((count - 1) * 0.5f) - index) * 30f);
        hit.AddComponent<EmptyGraphic>().raycastTarget = true;
        hit.AddComponent<ThemeExempt>();
        GenerateUI.AddPress(hit, button => {
            if(button == PointerEventData.InputButton.Left) Go(index);
        }, false);
        Image dot = CreditsKit.Picture("Mark", hit.transform, Quartz.Core.MainCore.Spr.GetFilled(2f), Color.white, true);
        dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        return dot;
    }
    internal void Dispose() {
        if(dotsGroup != null) UnityEngine.Object.Destroy(dotsGroup.gameObject);
    }
    private void Go(int to) {
        to = Mathf.Clamp(to, 0, count - 1);
        weight = 0f;
        if(to == page) return;
        page = to;
        from = Position / Mathf.Max(1f, viewport.rect.height);
        turn = 0f;
        leaning = 0f;
        locked = Time.unscaledTime + LockSeconds;
    }
    // The dots wait for the opening animation; the pages themselves do too.
    internal bool Ready;
    private float shown;
    internal void Tick() {
        shown = Mathf.MoveTowards(shown, Ready ? 1f : 0f, Time.unscaledDeltaTime / 0.8f);
        dotsGroup.alpha = CreditsKit.OutExpo(shown);
        dotsGroup.blocksRaycasts = Ready;
        float view = viewport.rect.height;
        if(Ready) Push(view);
        bool end = (weight < 0f && page == 0) || (weight > 0f && page == count - 1);
        if(Mathf.Abs(weight) >= 1f) {
            if(end) weight = Mathf.Sign(weight);
            else Go(page + (int)Mathf.Sign(weight));
        }
        if(!dragging && Time.unscaledTime - lastPush > HoldSeconds) weight = Mathf.Lerp(weight, 0f, CreditsKit.Follow(9f));
        leaning = Mathf.Lerp(leaning, weight * (end ? EndLean : Lean), CreditsKit.Follow(16f));
        turn = Mathf.Min(1f, turn + (Time.unscaledDeltaTime / TurnSeconds));
        Position = (Mathf.Lerp(from, page, CreditsKit.OutExpo(turn)) + leaning) * view;
        if(content.anchoredPosition.y != Position) content.anchoredPosition = new Vector2(content.anchoredPosition.x, Position);
        for(int i = 0; i < dots.Count; i++) {
            Vector2 want = i == page ? new Vector2(4f, 24f) : new Vector2(4f, 8f);
            dots[i].rectTransform.sizeDelta = Vector2.Lerp(dots[i].rectTransform.sizeDelta, want, CreditsKit.Follow(10f));
            dots[i].color = CreditsKit.Alpha(Color.white, Mathf.Lerp(dots[i].color.a, i == page ? 0.95f : 0.3f, CreditsKit.Follow(10f)));
        }
    }
    private void Push(float view) {
        // Right drag, as on every other page.
        if(!dragging && Input.GetMouseButtonDown(1) && Over()) {
            dragging = true;
            dragFrom = Input.mousePosition.y;
        }
        if(dragging && !Input.GetMouseButton(1)) dragging = false;
        if(Time.unscaledTime < locked) {
            dragFrom = Input.mousePosition.y;
            return;
        }
        if(dragging) {
            float scale = Mathf.Max(0.01f, viewport.lossyScale.y);
            weight = (Input.mousePosition.y - dragFrom) / scale / (view * DragShare);
            return;
        }
        float wheel = Input.mouseScrollDelta.y;
        if(Mathf.Abs(wheel) <= 0.0001f || !Over()) return;
        // Turning back drops what was built up the other way.
        if(weight * wheel > 0f) weight = 0f;
        weight -= wheel * NotchWeight;
        lastPush = Time.unscaledTime;
    }
    // Nothing from outside the page, like the search results, is drawn over the pointer.
    private bool Over() {
        if(!scroll.ContainsPointer()) return false;
        Transform top = UIPointer.TopHit();
        return top != null && top.IsChildOf(viewport);
    }
}
