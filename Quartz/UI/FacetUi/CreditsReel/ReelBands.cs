using UnityEngine;
using UnityEngine.UIElements;
using static Quartz.UI.FacetUi.CreditsReel.ReelKit;
namespace Quartz.UI.FacetUi.CreditsReel;
/// <summary>A page of slanted bands running against each other: what they are, and who.</summary>
internal sealed class ReelMarquee : ReelSection {
    private const string Separator = "   /   ";
    private sealed class Band {
        public VisualElement Box;
        public Label Text;
        public string Unit;
        public float Y, Step, Speed, Run, From, Ratio = float.NaN;
    }
    private const float Tilt = 7f;
    private readonly List<Band> bands = [];
    private ReelClouds clouds;
    private float entering;
    internal override float Length => 2.1f;
    protected override void Create() {
        string names = string.Join(Separator, Lines("CREDITS_TESTERS_BODY", "Refreshin\nJeulGemi\nYul")) + Separator;
        string title = QuartzHost.Text("CREDITS_TESTERS", "Mod Testers").ToUpperInvariant() + Separator;
        clouds = new ReelClouds(Root, 5, 0.12f);
        for(int i = 0; i < 5; i++) {
            float way = i % 2 == 0 ? 1f : -1f;
            bool who = i % 2 == 1;
            VisualElement box = Box("Band", Root, who ? UIColors.ObjectButton : Surface);
            Turn(box, Tilt);
            Label text = Text("Text", box, Hard(who ? names : title), TextAnchor.MiddleLeft);
            text.style.color = Alpha(Color.white, who ? 1f : 0.28f);
            bands.Add(new Band { Box = box, Text = text, Unit = who ? names : title, Speed = way * (who ? 74f : 40f), From = way });
        }
    }
    protected override void Arrange(float width, float view) {
        clouds.Arrange(width, view);
        float y = -view * 0.04f;
        for(int i = 0; i < bands.Count; i++) {
            Band band = bands[i];
            float high = view * (i % 2 == 0 ? 0.17f : 0.25f);
            band.Y = y + (high * 0.5f);
            y += high + (view * 0.018f);
            // One unit's width, measured between repeats so the trailing spaces count.
            if(float.IsNaN(band.Ratio)) band.Ratio = Measure(band.Text, Hard(band.Unit + band.Unit)) - Measure(band.Text, Hard(band.Unit));
            band.Step = Mathf.Max(40f, band.Ratio * high * 0.6f);
            float wide = width * 1.25f;
            int copies = Mathf.Min(60, Mathf.CeilToInt(wide / band.Step) + 2);
            band.Text.text = Hard(string.Concat(Enumerable.Repeat(band.Unit, copies)));
            Set(band.Text, high * 0.6f, band.Step * copies * 0.5f, high * 0.5f, band.Step * copies, high);
            Place(band.Box, width * 0.5f, band.Y, wide, high);
        }
    }
    internal override void Pose(float t) {
        entering = 1f - OutExpo(Part(t, 0f, 1.6f));
        for(int i = 0; i < bands.Count; i++) {
            float off = 1f - OutExpo(Part(t, i * 0.12f, 1.2f));
            Move(bands[i].Box, bands[i].From * off * Width * 1.5f, 0f);
        }
    }
    internal override void Idle() {
        clouds.Idle(1f);
        foreach(Band band in bands) {
            band.Run = Mathf.Repeat(band.Run + (band.Speed * (1f + (entering * 14f)) * UnityEngine.Time.unscaledDeltaTime), band.Step);
            Move(band.Text, band.Run - band.Step, 0f);
        }
    }
}
/// <summary>Shared letter fly-in and idle colour wave for the closing sections.</summary>
internal static class ReelClosing {
    internal static void Pose(ReelLetters letters, Vector2 center, float t, float start, float step) {
        for(int i = 0; i < letters.Items.Count; i++) {
            float u = Part(t, start + (i * step), 1f);
            float scale = 1f / Mathf.Lerp(0.16f, 1f, OutExpo(u));
            float climb = 1f - OutExpo(u);
            letters.Put(i, center.x + (letters.Slots[i] * Mathf.Lerp(1f, 1.5f, climb)), center.y + (climb * 70f * scale), scale);
            letters.Items[i].style.opacity = OutExpo(Part(u, 0f, 0.6f));
        }
    }
    internal static void Wave(ReelLetters letters, float now) {
        for(int i = 0; i < letters.Items.Count; i++) {
            float wave = (Mathf.Sin((now * 2f) - (i * 0.5f)) * 0.5f) + 0.5f;
            letters.Items[i].style.color = Color.Lerp(Color.white, UIColors.ObjectActiveBright, wave);
        }
    }
}
/// <summary>The donor's name, letter by letter out of the foreground.</summary>
internal sealed class ReelDonors : ReelSection {
    private VisualElement glowClip, body;
    private Label caption;
    private ReelLetters name;
    private ReelClouds clouds;
    private Vector2 nameAt;
    private float posed;
    // Its glow runs on into the closing section under it.
    protected override bool Clip => false;
    internal override float Length => 1.8f;
    protected override void Create() {
        glowClip = Box("GlowClip", Root);
        glowClip.style.overflow = Overflow.Hidden;
        clouds = new ReelClouds(glowClip, 6, 0.15f);
        body = Box("Body", Root);
        body.style.overflow = Overflow.Hidden;
        caption = Text("Caption", body, QuartzHost.Text("CREDITS_DONORS", "Special Donor").ToUpperInvariant(), TextAnchor.MiddleCenter);
        name = new ReelLetters(body, QuartzHost.Text("CREDITS_DONORS_BODY", "Refreshin"));
    }
    protected override void Arrange(float width, float view) {
        float k = Scale(width, view);
        Place(glowClip, width * 0.5f, view, width, view * 2f);
        Place(body, width * 0.5f, view * 0.5f, width, view);
        nameAt = new Vector2(width * 0.5f, view * 0.52f);
        float size = name.Arrange(Mathf.Min(210f * k, view * 0.3f), width * 0.82f, -0.02f);
        Set(caption, Mathf.Max(15f, 20f * k), width * 0.5f, nameAt.y - (size * 0.72f) - 14f, width * 0.9f, 34f);
        clouds.Arrange(width, view);
    }
    internal override void Pose(float t) {
        posed = t;
        float head = OutExpo(Part(t, 0f, 0.8f));
        caption.style.color = Alpha(UIColors.ObjectActive, head);
        // Spread wide, drawing together: the classic page's 70 and 18 hundredths of the size.
        caption.style.letterSpacing = Ref * Mathf.Lerp(0.7f, 0.18f, head);
        ReelClosing.Pose(name, nameAt, t, 0.15f, 0.07f);
    }
    internal override void Idle() {
        clouds.Idle(OutExpo(Part(posed, 0.4f, 1.4f)));
        ReelClosing.Wave(name, UnityEngine.Time.unscaledTime);
    }
}
/// <summary>"and you!" followed by the closing thanks and licence.</summary>
internal sealed class ReelFinale : ReelSection {
    private const float Thanks = 1.1f;
    private Label thanks, license;
    private VisualElement cover;
    private ReelLetters you;
    private Vector2 youAt;
    private float thanksSize, thanksRatio = float.NaN;
    internal override float Length => Thanks + 1.5f;
    protected override void Create() {
        you = new ReelLetters(Root, QuartzHost.Text("CREDITS_AND_YOU", "and you!"));
        // ponytail: the classic page uncovers the thanks along a diagonal; UI Toolkit clips to a box only, so here the line
        // slides into its box and fades in. A stencil shape would bring the diagonal back.
        cover = Box("Cover", Root);
        cover.style.overflow = Overflow.Hidden;
        thanks = Text("Thanks", cover, QuartzHost.Text("CREDITS_THANKS", "Thank you for using Quartz."), TextAnchor.MiddleCenter);
        license = Text("License", Root, QuartzHost.Text("CREDITS_LICENSE", "Licensed under GPLv3"), TextAnchor.MiddleCenter);
    }
    protected override void Arrange(float width, float view) {
        float k = Scale(width, view);
        youAt = new Vector2(width * 0.5f, view * 0.38f);
        you.Arrange(Mathf.Min(160f * k, view * 0.25f), width * 0.82f, -0.02f);
        thanksSize = ReelKit.Fit(thanks, ref thanksRatio, 56f * k, width * 0.86f);
        float wide = (thanksRatio * thanksSize) + 20f, high = thanksSize * 1.4f;
        Place(cover, width * 0.5f, view * 0.72f, wide, high);
        Set(thanks, thanksSize, wide * 0.5f, high * 0.5f, wide, high);
        Set(license, 14f, width * 0.5f, view - 44f, width * 0.9f, 24f);
    }
    internal override void Pose(float t) {
        ReelClosing.Pose(you, youAt, t, 0.05f, 0.06f);
        float end = OutExpo(Part(t, Thanks, 1.2f));
        float far = thanksSize * 1.6f * (1f - end);
        Move(thanks, -far, -far);
        thanks.style.opacity = t <= Thanks ? 0f : end;
        license.style.color = Alpha(Color.white, OutExpo(Part(t, Thanks + 0.55f, 0.8f)) * 0.28f);
    }
    internal override void Idle() => ReelClosing.Wave(you, UnityEngine.Time.unscaledTime);
}
