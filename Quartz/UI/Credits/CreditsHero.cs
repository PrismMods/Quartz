using Quartz.Core;
using Quartz.Resource;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Quartz.UI.Credits.CreditsKit;
namespace Quartz.UI.Credits;
// The window's own logo and title leave the title bar and land here.
internal sealed class CreditsHero : CreditsSection {
    // A breath before it starts.
    private const float Lead = 0.15f;
    private const float PartDelay = 0.06f;
    private const float Word = Lead + 0.25f;
    private const float WordFlight = 1.5f;
    private const float LetterDelay = 0.07f;
    private const float ParallaxUnits = 14f;
    private sealed class LogoPart {
        public RectTransform Rect;
        public Vector2 Slide;
    }
    private readonly List<LogoPart> parts = [];
    private RectTransform logo, wordRoot;
    private CanvasGroup wordGroup;
    // Over the window during the flight: the title bar is outside the page.
    private bool flying;
    private CreditsField field;
    private CreditsClouds clouds;
    private Image arrow;
    private CreditsLetters word;
    private TextMeshProUGUI tagline, version;
    private Vector2 logoAt, wordAt, parallax;
    private float logoSize, wordSize, posed;
    internal override float Length => Word + 2.8f;
    protected override void Create() {
        clouds = new CreditsClouds(Root, 8, 0.17f);
        RectTransform fieldRect = Fill(Rect("Field", Root));
        fieldRect.gameObject.AddComponent<ThemeExempt>();
        field = fieldRect.gameObject.AddComponent<CreditsField>();
        field.raycastTarget = false;
        field.Scatter();
        wordRoot = Fill(Rect("Word", Root));
        wordGroup = wordRoot.gameObject.AddComponent<CanvasGroup>();
        wordGroup.blocksRaycasts = false;
        word = new CreditsLetters(wordRoot, Info.DisplayName.ToUpperInvariant(), FontManager.GetFont("Gmarket Sans Medium"));
        foreach(TextMeshProUGUI letter in word.Items) {
            letter.gameObject.AddComponent<FontExempt>();
            letter.alignment = TextAlignmentOptions.Midline;
        }
        logo = Rect("Logo", wordRoot);
        logo.gameObject.AddComponent<ThemeExempt>();
        QuartzLogo.Create(logo);
        foreach(Transform layer in logo)
            parts.Add(new LogoPart {
                Rect = (RectTransform)layer,
            });
        tagline = Text("Tagline", Root, MainCore.Tr.Get("CREDITS_SUBTITLE", "by koren, sbrothers7, and more."), TextAlignmentOptions.Left);
        version = Text("Version", Root, "v" + Info.DisplayVersion, TextAlignmentOptions.Right);
        arrow = Picture("Arrow", Root, MainCore.Spr.Get(UISprite.ChevronDown128), Color.white);
    }
    protected override void Arrange(float width, float view) {
        float height = view;
        float k = Scale(width, view);
        clouds.Arrange(width, height);
        logoSize = Mathf.Min(height * 0.42f, width * 0.3f);
        logoAt = new Vector2(width * 0.5f, height * 0.36f);
        wordSize = word.Arrange(height * 0.288f, width * 0.688f, 0.02f);
        wordAt = new Vector2(width * 0.5f, height * 0.745f);
        Place(logo, logoAt.x, logoAt.y, logoSize, logoSize);
        tagline.fontSize = version.fontSize = Mathf.Max(15f, 19f * k);
        Place(tagline.rectTransform, 40f + (width * 0.22f), height - 36f, width * 0.44f, 30f);
        Place(version.rectTransform, width - 40f - (width * 0.22f), height - 36f, width * 0.44f, 30f);
    }
    internal override void Pose(float t) {
        posed = t;
        PoseWord(t);
        PoseLogo(t);
        float captions = OutExpo(Part(t, Word + 1f, 0.8f));
        float lift = (1f - captions) * 26f;
        Vector2 left = tagline.rectTransform.anchoredPosition, right = version.rectTransform.anchoredPosition;
        tagline.rectTransform.anchoredPosition = new Vector2(left.x, -(Height - 36f + lift));
        version.rectTransform.anchoredPosition = new Vector2(right.x, -(Height - 36f + lift));
        tagline.color = version.color = Alpha(Color.white, captions * 0.55f);
    }
    private void PoseWord(float t) {
        bool fly = t > Lead && t < Landed;
        if(fly != flying) Lift(fly);
        if(t > Lead) CreditsTitle.Take(fly);
        wordGroup.alpha = t > Lead ? 1f : 0f;
        for(int i = 0; i < word.Items.Count; i++) {
            RectTransform rect = word.Items[i].rectTransform;
            Vector2 slot = new(wordAt.x + word.Slots[i], -wordAt.y);
            if(!flying) {
                rect.anchoredPosition = slot;
                rect.localScale = Vector3.one;
                continue;
            }
            // Across and down on different clocks, so each letter swings out in a curve.
            float start = Word + (i * LetterDelay);
            float across = InOutExpo(Part(t, start, WordFlight)), down = InOutExpo(Part(t, start, WordFlight * 0.82f));
            Vector3 to = Root.TransformPoint(new Vector3(slot.x - (Width * 0.5f), slot.y));
            if(!CreditsTitle.Letter(i, out Vector3 from, out float size)) {
                from = to;
                size = wordSize;
            }
            rect.position = new Vector3(Mathf.Lerp(from.x, to.x, across), Mathf.Lerp(from.y, to.y, down), to.z);
            float scale = Mathf.Lerp(size / wordSize, 1f, across);
            rect.localScale = new Vector3(scale, scale, 1f);
        }
    }
    private void Lift(bool up) {
        flying = up;
        wordRoot.SetParent(up ? UICore.Panel : Root, false);
        Fill(wordRoot);
        if(up) wordRoot.SetAsLastSibling();
        // Over the shards and under the captions, as built.
        else wordRoot.SetSiblingIndex(tagline.rectTransform.GetSiblingIndex());
    }
    // When the last letter is down.
    private float Landed => Word + WordFlight + (LetterDelay * word.Items.Count);
    internal override void Leaving() {
        if(flying) wordGroup.alpha = Mathf.Lerp(wordGroup.alpha, 0f, Follow(14f));
    }
    internal override void Left() {
        if(!flying || Root == null) return;
        // Hierarchy changes are not allowed while it is being switched off.
        Async.MainThread.Enqueue(() => {
            if(!flying || Root == null || wordRoot == null) return;
            Time = Length;
            Pose(Length);
        });
    }
    // Its parts leave one after another, so the crystal trails the tile it lands on.
    private void PoseLogo(float t) {
        if(flying) logo.position = Root.TransformPoint(new Vector3(logoAt.x - (Width * 0.5f), -logoAt.y));
        else Place(logo, logoAt.x, logoAt.y, logoSize, logoSize);
        bool known = CreditsTitle.Logo(out Vector3 world, out float size);
        Vector2 from = known ? logo.InverseTransformPoint(world) : Vector3.zero;
        float small = known ? size / logoSize : 1f;
        for(int i = 0; i < parts.Count; i++) {
            float start = Lead + (i * PartDelay);
            float across = InOutExpo(Part(t, start, WordFlight)), down = InOutExpo(Part(t, start, WordFlight * 0.82f));
            parts[i].Slide = new Vector2(from.x * (1f - across), from.y * (1f - down));
            float scale = Mathf.Lerp(small, 1f, across);
            parts[i].Rect.localScale = new Vector3(scale, scale, 1f);
            parts[i].Rect.anchoredPosition = parts[i].Slide;
        }
    }
    internal override void Idle() {
        if(Time >= 0f && posed < Landed) CreditsIntro.Hold();
        if(posed > Lead) CreditsTitle.Take(flying);
        float now = UnityEngine.Time.unscaledTime;
        field.Step();
        clouds.Idle(1f);
        float arrowShown = OutExpo(Part(posed, Word + 1.3f, 0.6f));
        arrow.color = Alpha(Color.white, arrowShown * (0.4f + (Mathf.Sin(now * 3f) * 0.2f)));
        Place(arrow.rectTransform, Width * 0.5f, Height - 36f - (Mathf.Sin(now * 3f) * 5f), 26f, 26f);
        Parallax(OutExpo(Part(posed, Lead + 1.5f, 0.8f)));
    }
    // The crystal sits above the tile: its layers lean away from the pointer.
    private void Parallax(float landed) {
        Vector2 want = Vector2.zero;
        if(RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, Input.mousePosition, null, out Vector2 local)) {
            Vector2 from = local - new Vector2(logoAt.x - (Width * 0.5f), Root.rect.yMax - logoAt.y);
            want = Vector2.ClampMagnitude(from / Mathf.Max(1f, Width * 0.5f), 1f);
        }
        parallax = Vector2.Lerp(parallax, want * landed, Follow(7f));
        for(int i = 0; i < parts.Count; i++) {
            float depth = i < 2 ? 0.15f * i : 1f;
            parts[i].Rect.anchoredPosition = parts[i].Slide + (parallax * (ParallaxUnits * depth));
        }
    }
}
