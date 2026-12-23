using Quartz.Core;
using Quartz.Resource;
using UnityEngine;
using UnityEngine.UIElements;
using static Quartz.UI.FacetUi.CreditsReel.ReelKit;
namespace Quartz.UI.FacetUi.CreditsReel;
/// <summary>The window's own logo and title leave the title bar and land here.</summary>
internal sealed class ReelHero : ReelSection {
    // A breath before it starts.
    private const float Lead = 0.15f;
    private const float PartDelay = 0.06f;
    private const float Word = Lead + 0.25f;
    private const float WordFlight = 1.5f;
    private const float LetterDelay = 0.07f;
    private const float ParallaxUnits = 14f;
    // The logo is laid out at this size for good and only scaled.
    private const float LogoBox = 256f;
    private readonly List<VisualElement> parts = [];
    private Vector2[] slides;
    private VisualElement logo, wordRoot, arrow;
    // Over the window during the flight: the title bar is outside the page.
    private bool flying;
    private ReelShards field;
    private ReelClouds clouds;
    private ReelLetters word;
    private Label tagline, version;
    private Vector2 logoAt, wordAt, parallax;
    private float logoSize, wordSize, posed;
    internal override float Length => Word + 2.8f;
    // When the last letter is down.
    internal float Landed => Word + WordFlight + (LetterDelay * word.Items.Count);

    protected override void Create() {
        clouds = new ReelClouds(Root, 8, 0.17f);
        field = new ReelShards(Root);
        wordRoot = Fill(Box("Word", Root));
        word = new ReelLetters(wordRoot, Info.DisplayName.ToUpperInvariant(), true);
        logo = Box("Logo", wordRoot);
        if(AprilFools.Active) Layer(UISprite.QuartzLogo, Color.white);
        else {
            // Four stacked white masks tinted from the accent, as the classic logo is.
            Layer(UISprite.QuartzLogoFace, UIColors.LogoFace);
            Layer(UISprite.QuartzLogoShade, UIColors.ObjectButton);
            Layer(UISprite.QuartzLogoTint, UIColors.ObjectActiveBright);
            Layer(UISprite.QuartzLogoShard, Color.white);
        }
        slides = new Vector2[parts.Count];
        tagline = Text("Tagline", Root, QuartzHost.Text("CREDITS_SUBTITLE", "by koren, sbrothers7, and more."), TextAnchor.MiddleLeft);
        version = Text("Version", Root, "v" + Info.DisplayVersion, TextAnchor.MiddleRight);
        arrow = Picture("Arrow", Root, Background.FromSprite(MainCore.Spr.Get(UISprite.ChevronDown128)), Color.white);
        arrow.style.left = arrow.style.top = 0f;
        arrow.style.width = arrow.style.height = 26f;
    }
    private void Layer(UISprite sprite, Color tint) => parts.Add(Fill(Picture(sprite.ToString(), logo, Background.FromSprite(MainCore.Spr.Get(sprite)), tint)));

    protected override void Arrange(float width, float view) {
        float k = Scale(width, view);
        clouds.Arrange(width, view);
        logoSize = Mathf.Min(view * 0.42f, width * 0.3f);
        logoAt = new Vector2(width * 0.5f, view * 0.36f);
        wordSize = word.Arrange(view * 0.288f, width * 0.688f, 0.02f);
        wordAt = new Vector2(width * 0.5f, view * 0.745f);
        Place(logo, 0f, 0f, LogoBox, LogoBox);
        float caption = Mathf.Max(15f, 19f * k);
        Set(tagline, caption, 40f + (width * 0.22f), view - 36f, width * 0.44f, 30f);
        Set(version, caption, width - 40f - (width * 0.22f), view - 36f, width * 0.44f, 30f);
    }

    internal override void Pose(float t) {
        posed = t;
        PoseWord(t);
        PoseLogo(t);
        float captions = OutExpo(Part(t, Word + 1f, 0.8f));
        float lift = (1f - captions) * 26f;
        Move(tagline, 0f, lift);
        Move(version, 0f, lift);
        tagline.style.color = version.style.color = Alpha(Color.white, captions * 0.55f);
    }
    // A point of this section, in the word layer's own coordinates: the same while the layer lies in the section.
    private Vector2 Spot(Vector2 at) => flying ? wordRoot.WorldToLocal(Root.LocalToWorld(at)) : at;

    private void PoseWord(float t) {
        bool fly = t > Lead && t < Landed && ReelTitle.Window != null;
        if(fly != flying) Lift(fly);
        if(t > Lead) ReelTitle.Take(fly);
        wordRoot.style.opacity = t > Lead ? 1f : 0f;
        for(int i = 0; i < word.Items.Count; i++) {
            Vector2 to = Spot(new Vector2(wordAt.x + word.Slots[i], wordAt.y));
            if(!flying) {
                word.Put(i, to.x, to.y);
                continue;
            }
            // Across and down on different clocks, so each letter swings out in a curve.
            float start = Word + (i * LetterDelay);
            float across = InOutExpo(Part(t, start, WordFlight)), down = InOutExpo(Part(t, start, WordFlight * 0.82f));
            Vector2 from = to;
            float size = wordSize;
            if(ReelTitle.Letter(i, out Vector2 world, out float small)) {
                from = wordRoot.WorldToLocal(world);
                size = small;
            }
            word.Put(i, Mathf.Lerp(from.x, to.x, across), Mathf.Lerp(from.y, to.y, down), Mathf.Lerp(size / wordSize, 1f, across));
        }
    }
    private void Lift(bool up) {
        flying = up;
        // Over the shards and under the captions, as built.
        if(up) ReelTitle.Window.Add(wordRoot);
        else Root.Insert(Root.IndexOf(tagline), wordRoot);
    }
    internal override void Left() {
        if(!flying) return;
        Lift(false);
        Time = Length;
        Pose(Length);
    }

    // Its parts leave one after another, so the crystal trails the tile it lands on.
    private void PoseLogo(float t) {
        Vector2 at = Spot(logoAt);
        Move(logo, at.x, at.y);
        Size(logo, logoSize / LogoBox, logoSize / LogoBox);
        bool known = ReelTitle.Logo(out Vector2 world, out float size);
        Vector2 from = known ? wordRoot.WorldToLocal(world) - at : Vector2.zero;
        float small = known ? size / logoSize : 1f;
        for(int i = 0; i < parts.Count; i++) {
            float start = Lead + (i * PartDelay);
            float across = InOutExpo(Part(t, start, WordFlight)), down = InOutExpo(Part(t, start, WordFlight * 0.82f));
            slides[i] = new Vector2(from.x * (1f - across), from.y * (1f - down));
            float scale = Mathf.Lerp(small, 1f, across);
            Size(parts[i], scale, scale);
            Slide(parts[i], slides[i]);
        }
    }

    internal override void Idle() {
        if(Time >= 0f && posed < Landed) ReelIntro.Hold();
        if(posed > Lead) ReelTitle.Take(flying);
        float now = UnityEngine.Time.unscaledTime;
        field.Step();
        clouds.Idle(1f);
        float arrowShown = OutExpo(Part(posed, Word + 1.3f, 0.6f));
        arrow.style.unityBackgroundImageTintColor = Alpha(Color.white, arrowShown * (0.4f + (Mathf.Sin(now * 3f) * 0.2f)));
        Move(arrow, (Width * 0.5f) - 13f, Height - 36f - (Mathf.Sin(now * 3f) * 5f) - 13f);
        Parallax(OutExpo(Part(posed, Lead + 1.5f, 0.8f)));
    }
    // The crystal sits above the tile: its layers lean after the pointer.
    private void Parallax(float landed) {
        Vector2 want = ReelKit.Over ? Vector2.ClampMagnitude((Pointer - logoAt) / Mathf.Max(1f, Width * 0.5f), 1f) : Vector2.zero;
        parallax = Vector2.Lerp(parallax, want * landed, Follow(7f));
        for(int i = 0; i < parts.Count; i++) {
            float depth = i < 2 ? 0.15f * i : 1f;
            Slide(parts[i], slides[i] + (parallax * (ParallaxUnits * depth)));
        }
    }
    // In the section's units: the logo around the part is scaled.
    private void Slide(VisualElement part, Vector2 by) => Move(part, by.x * LogoBox / logoSize, by.y * LogoBox / logoSize);
}
