using Quartz.Compat.Game;
using Quartz.Core;
using Quartz.Resource;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Tour;
internal sealed class TourView {
    private const float CardPreferredWidth = 420f;
    private const float HolePad = 6f;
    private const float FadeSpeed = 6f;
    private static readonly Color Shade = new(0f, 0f, 0f, 0.62f);
    private readonly GameObject root;
    private readonly RectTransform rootRect;
    private readonly CanvasGroup group;
    private readonly RectTransform[] shades = new RectTransform[4];
    private readonly RectTransform frame;
    private readonly RectTransform card;
    private readonly TextMeshProUGUI title;
    private readonly TextMeshProUGUI body;
    private readonly TextMeshProUGUI counter;
    private readonly UIButton back;
    private readonly UIButton next;
    private readonly UIButton skip;
    private static readonly Vector3[] corners = new Vector3[4];
    private bool cardShown;
    private bool dirty;
    public bool Alive => root != null;
    public TourView(Transform canvas, Action onBack, Action onNext, Action onSkip) {
        root = new GameObject("QuartzTour");
        root.transform.SetParent(canvas, false);
        rootRect = root.AddComponent<RectTransform>();
        Stretch(rootRect);
        group = root.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        for(int i = 0; i < shades.Length; i++) {
            GameObject shade = new("Shade");
            shade.transform.SetParent(rootRect, false);
            Image image = shade.AddComponent<Image>();
            image.color = Shade;
            image.raycastTarget = false;
            shades[i] = image.rectTransform;
            Center(shades[i]);
        }
        GameObject blocker = new("Blocker");
        blocker.transform.SetParent(rootRect, false);
        blocker.AddComponent<EmptyGraphic>().raycastTarget = true;
        Stretch(blocker.GetComponent<RectTransform>());
        GameObject frameObj = new("Frame");
        frameObj.transform.SetParent(rootRect, false);
        Image frameImage = frameObj.AddComponent<Image>();
        frameImage.sprite = MainCore.Spr.Get(UISliceSprite.CircleOutline256P2048);
        frameImage.type = Image.Type.Sliced;
        frameImage.color = UIColors.ObjectActive;
        frameImage.raycastTarget = false;
        frame = frameImage.rectTransform;
        frameObj.SetActive(false);
        GameObject cardObj = new("Card");
        cardObj.transform.SetParent(rootRect, false);
        card = cardObj.AddComponent<RectTransform>();
        Center(card);
        Image cardBg = cardObj.AddComponent<Image>();
        cardBg.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        cardBg.type = Image.Type.Sliced;
        cardBg.color = UIColors.PanelBG;
        VerticalLayoutGroup layout = GenerateUI.FitVertical(cardObj, 10f);
        layout.padding = new RectOffset(22, 22, 18, 16);
        Accent(card);
        title = Text(card, 24f, Color.white);
        body = Text(card, 18f, new Color(1f, 1f, 1f, 0.85f));
        RectTransform footer = GenerateUI.Row(card, 44f);
        HorizontalLayoutGroup row = GenerateUI.ButtonRow(footer, 8f);
        row.padding = new RectOffset(0, 0, 0, 0);
        counter = Text(footer, 16f, UIColors.TextSecondary);
        counter.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        TextCompat.NoWrap(counter);
        skip = GenerateUI.Button(footer, onSkip, "Skip", "tour_skip", 0f).SetSecondary();
        back = GenerateUI.Button(footer, onBack, "Back", "tour_back", 0f).SetSecondary();
        next = GenerateUI.Button(footer, onNext, "Next", "tour_next", 0f);
        GenerateUI.FixWidth(skip, 84f);
        GenerateUI.FixWidth(back, 84f);
        GenerateUI.FixWidth(next, 104f);
        UnityEngine.Object.Destroy(next.Label.GetComponent<Quartz.Localization.TextLocalization>());
        cardObj.SetActive(false);
        Cover(null, Bounds());
    }
    public void Wait() {
        cardShown = false;
        if(card != null) card.gameObject.SetActive(false);
        if(frame != null) frame.gameObject.SetActive(false);
    }
    public void Show(string heading, string text, int position, int total, bool first, bool last) {
        if(!Alive) return;
        title.text = heading;
        body.text = text;
        counter.text = string.Format(MainCore.Tr.Get("TOUR_COUNTER", "{0} / {1}"), position, total);
        back.SetBlocked(first, true);
        next.Label.text = last ? MainCore.Tr.Get("TOUR_FINISH", "Finish") : MainCore.Tr.Get("TOUR_NEXT", "Next");
        card.gameObject.SetActive(true);
        cardShown = true;
        dirty = true;
    }
    public void Track(RectTransform target) {
        if(!Alive) return;
        if(root.transform.GetSiblingIndex() != root.transform.parent.childCount - 1) root.transform.SetAsLastSibling();
        group.alpha = Mathf.MoveTowards(group.alpha, 1f, Time.unscaledDeltaTime * FadeSpeed);
        TourBox bounds = Bounds();
        TourBox? hole = Hole(target, bounds);
        Cover(hole, bounds);
        frame.gameObject.SetActive(cardShown && hole.HasValue);
        if(hole is TourBox h) Place(frame, new TourBox(h.X, h.Y, h.W + 4f, h.H + 4f));
        if(!cardShown) return;
        float width = TourPlacement.CardWidth(bounds.W, CardPreferredWidth);
        if(dirty || !Mathf.Approximately(card.sizeDelta.x, width)) {
            dirty = false;
            card.sizeDelta = new Vector2(width, card.sizeDelta.y);
            LayoutRebuilder.ForceRebuildLayoutImmediate(card);
            LayoutRebuilder.ForceRebuildLayoutImmediate(card);
        }
        TourBox placed = TourPlacement.Place(bounds, hole, width, card.rect.height);
        card.anchoredPosition = new Vector2(placed.X, placed.Y);
    }
    public void Destroy() {
        skip?.Dispose();
        back?.Dispose();
        next?.Dispose();
        if(root != null) UnityEngine.Object.Destroy(root);
    }
    private TourBox Bounds() {
        Rect r = rootRect.rect;
        return new TourBox(r.center.x, r.center.y, r.width, r.height);
    }
    private TourBox? Hole(RectTransform target, TourBox bounds) {
        if(target == null || !target.gameObject.activeInHierarchy) return null;
        target.GetWorldCorners(corners);
        Vector2 min = new(float.MaxValue, float.MaxValue);
        Vector2 max = new(float.MinValue, float.MinValue);
        foreach(Vector3 corner in corners) {
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, corner);
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect, screen, null, out Vector2 local)) return null;
            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
        }
        min = Vector2.Max(min - Vector2.one * HolePad, new Vector2(bounds.Left, bounds.Bottom));
        max = Vector2.Min(max + Vector2.one * HolePad, new Vector2(bounds.Right, bounds.Top));
        if(max.x - min.x < 2f || max.y - min.y < 2f) return null;
        return new TourBox((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, max.x - min.x, max.y - min.y);
    }
    private void Cover(TourBox? hole, TourBox bounds) {
        if(hole is not TourBox h) {
            Place(shades[0], bounds);
            for(int i = 1; i < shades.Length; i++) Place(shades[i], new TourBox(bounds.X, bounds.Y, 0f, 0f));
            return;
        }
        Place(shades[0], Span(bounds.Left, h.Top, bounds.Right, bounds.Top));
        Place(shades[1], Span(bounds.Left, bounds.Bottom, bounds.Right, h.Bottom));
        Place(shades[2], Span(bounds.Left, h.Bottom, h.Left, h.Top));
        Place(shades[3], Span(h.Right, h.Bottom, bounds.Right, h.Top));
    }
    private static TourBox Span(float left, float bottom, float right, float top) =>
        new((left + right) * 0.5f, (bottom + top) * 0.5f, right - left, top - bottom);
    private static void Place(RectTransform rect, TourBox box) {
        rect.anchoredPosition = new Vector2(box.X, box.Y);
        rect.sizeDelta = new Vector2(box.W, box.H);
    }
    private static void Center(RectTransform rect) {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
    }
    private static void Stretch(RectTransform rect) {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
    private static void Accent(RectTransform parent) {
        GameObject obj = new("Accent");
        obj.transform.SetParent(parent, false);
        obj.AddComponent<LayoutElement>().ignoreLayout = true;
        Image image = obj.AddComponent<Image>();
        image.color = UIColors.ObjectActive;
        image.raycastTarget = false;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(18f, -4f);
        rect.offsetMax = new Vector2(-18f, 0f);
    }
    private static TextMeshProUGUI Text(Transform parent, float size, Color color) {
        GameObject obj = new("Text");
        obj.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        tmp.font = FontManager.MenuFontAsset;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.MidlineLeft;
        tmp.raycastTarget = false;
        TextCompat.Wrap(tmp);
        return tmp;
    }
}
