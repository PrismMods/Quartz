using Quartz.Core;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Quartz.UI.Credits.CreditsKit;
namespace Quartz.UI.Credits;
// A page of slanted bands running against each other: what they are, and who.
internal sealed class CreditsMarquee : CreditsSection {
    private const string Separator = "   /   ";
    private sealed class Band {
        public RectTransform Rect;
        public TextMeshProUGUI Text;
        public string Unit;
        public float Y, Step, Speed, Run, From;
    }
    private const float Tilt = -7f;
    private readonly List<Band> bands = [];
    private CreditsClouds clouds;
    private float entering;
    internal override float Length => 2.1f;
    protected override void Create() {
        string names = string.Join(Separator, Lines("CREDITS_TESTERS_BODY", "Refreshin\nJeulGemi\nYul")) + Separator;
        string title = MainCore.Tr.Get("CREDITS_TESTERS", "Mod Testers").ToUpperInvariant() + Separator;
        clouds = new CreditsClouds(Root, 5, 0.12f);
        for(int i = 0; i < 5; i++) {
            float way = i % 2 == 0 ? 1f : -1f;
            bool who = i % 2 == 1;
            bands.Add(Make(who ? names : title, who ? UIColors.ObjectButton : Surface,
                Alpha(Color.white, who ? 1f : 0.28f), way * (who ? 74f : 40f), way));
        }
    }
    private Band Make(string unit, Color back, Color ink, float speed, float from) {
        Image image = Picture("Band", Root, null, back);
        TextMeshProUGUI text = Text("Text", image.rectTransform, unit, TextAlignmentOptions.Left);
        text.color = ink;
        text.rectTransform.anchorMin = text.rectTransform.anchorMax = text.rectTransform.pivot = new Vector2(0f, 0.5f);
        return new Band { Rect = image.rectTransform, Text = text, Unit = unit, Speed = speed, From = from };
    }
    protected override void Arrange(float width, float view) {
        clouds.Arrange(width, view);
        float y = -view * 0.04f;
        for(int i = 0; i < bands.Count; i++) {
            Band band = bands[i];
            float high = view * (i % 2 == 0 ? 0.17f : 0.25f);
            band.Y = y + (high * 0.5f);
            y += high + (view * 0.018f);
            band.Text.fontSize = high * 0.6f;
            // One unit's width, measured between repeats so the trailing spaces count.
            band.Step = Mathf.Max(40f, band.Text.GetPreferredValues(band.Unit + band.Unit).x - band.Text.GetPreferredValues(band.Unit).x);
            float wide = width * 1.25f;
            int copies = Mathf.Min(60, Mathf.CeilToInt(wide / band.Step) + 2);
            band.Text.text = string.Concat(Enumerable.Repeat(band.Unit, copies));
            band.Text.rectTransform.sizeDelta = new Vector2(band.Step * copies, high);
            band.Rect.sizeDelta = new Vector2(wide, high);
            band.Rect.localEulerAngles = new Vector3(0f, 0f, Tilt);
        }
    }
    internal override void Pose(float t) {
        entering = 1f - OutExpo(Part(t, 0f, 1.6f));
        for(int i = 0; i < bands.Count; i++) {
            Band band = bands[i];
            float off = 1f - OutExpo(Part(t, i * 0.12f, 1.2f));
            band.Rect.anchoredPosition = new Vector2((Width * 0.5f) + (band.From * off * Width * 1.5f), -band.Y);
        }
    }
    internal override void Idle() {
        clouds.Idle(1f);
        foreach(Band band in bands) {
            band.Run = Mathf.Repeat(band.Run + (band.Speed * (1f + (entering * 14f)) * UnityEngine.Time.unscaledDeltaTime), band.Step);
            band.Text.rectTransform.anchoredPosition = new Vector2(band.Run - band.Step, 0f);
        }
    }
}
// The donor's name, letter by letter out of the foreground, then thanks.
internal sealed class CreditsFinale : CreditsSection {
    private const float Thanks = 1.5f;
    private TextMeshProUGUI caption, thanks, license;
    private CreditsDiagonal cover;
    private CreditsLetters name;
    private CreditsClouds clouds;
    private Vector2 nameAt, thanksAt;
    private float posed;
    internal override float Length => Thanks + 1.6f;
    protected override void Create() {
        clouds = new CreditsClouds(Root, 6, 0.15f);
        caption = Text("Caption", Root, MainCore.Tr.Get("CREDITS_DONORS", "Special Donor").ToUpperInvariant(), TextAlignmentOptions.Center);
        caption.characterSpacing = 18f;
        name = new CreditsLetters(Root, MainCore.Tr.Get("CREDITS_DONORS_BODY", "Refreshin"));
        cover = CreditsDiagonal.Create(Root);
        thanks = Text("Thanks", cover.transform, MainCore.Tr.Get("CREDITS_THANKS", "Thank you for using Quartz."), TextAlignmentOptions.Center);
        license = Text("License", Root, MainCore.Tr.Get("CREDITS_LICENSE", "Licensed under GPLv3"), TextAlignmentOptions.Center);
    }
    protected override void Arrange(float width, float view) {
        float k = Scale(width, view);
        float height = view;
        nameAt = new Vector2(width * 0.5f, height * 0.36f);
        float size = name.Arrange(Mathf.Min(210f * k, view * 0.3f), width * 0.82f, -0.02f);
        caption.fontSize = Mathf.Max(15f, 20f * k);
        Place(caption.rectTransform, width * 0.5f, nameAt.y - (size * 0.72f) - 14f, width * 0.9f, 34f);
        clouds.Arrange(width, height);
        FitSize(thanks, 62f * k, width * 0.86f);
        float thanksHigh = thanks.fontSize * 1.4f;
        float thanksWide = thanks.GetPreferredValues(thanks.text).x + 20f;
        Place(cover.rectTransform, width * 0.5f, height * 0.75f, thanksWide, thanksHigh);
        Place(thanks.rectTransform, thanksWide * 0.5f, thanksHigh * 0.5f, thanksWide, thanksHigh);
        thanksAt = thanks.rectTransform.anchoredPosition;
        license.fontSize = 14f;
        Place(license.rectTransform, width * 0.5f, height - 44f, width * 0.9f, 24f);
    }
    internal override void Pose(float t) {
        posed = t;
        float head = OutExpo(Part(t, 0f, 0.8f));
        caption.color = Alpha(UIColors.ObjectActive, head);
        caption.characterSpacing = Mathf.Lerp(70f, 18f, head);
        for(int i = 0; i < name.Items.Count; i++) {
            float u = Part(t, 0.15f + (i * 0.07f), 1f);
            float scale = 1f / Mathf.Lerp(0.16f, 1f, OutExpo(u));
            float climb = 1f - OutExpo(u);
            RectTransform rect = name.Items[i].rectTransform;
            rect.anchoredPosition = new Vector2(nameAt.x + (name.Slots[i] * Mathf.Lerp(1f, 1.5f, climb)), -nameAt.y - (climb * 70f * scale));
            rect.localScale = new Vector3(scale, scale, 1f);
            name.Items[i].alpha = OutExpo(Part(u, 0f, 0.6f));
        }
        float end = OutExpo(Part(t, Thanks, 1.3f));
        cover.Cut = t <= Thanks ? -1f : end;
        thanks.rectTransform.anchoredPosition = thanksAt + (new Vector2(-1f, 1f) * (thanks.fontSize * 1.6f * (1f - end)));
        license.color = Alpha(Color.white, OutExpo(Part(t, Thanks + 0.6f, 0.8f)) * 0.28f);
    }
    internal override void Idle() {
        float now = UnityEngine.Time.unscaledTime;
        float lit = OutExpo(Part(posed, 0.4f, 1.6f));
        clouds.Idle(lit);
        for(int i = 0; i < name.Items.Count; i++) {
            float wave = (Mathf.Sin((now * 2f) - (i * 0.5f)) * 0.5f) + 0.5f;
            name.Items[i].color = Alpha(Color.Lerp(Color.white, UIColors.ObjectActiveBright, wave), name.Items[i].alpha);
        }
    }
}
