using Quartz.Compat.Game;
using Quartz.Core;
using Quartz.Resource;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Credits;
// Shared by the credits sections: eases on 0..1 time, and children placed from their parent's top-left corner.
internal static class CreditsKit {
    private static Sprite glow;
    internal static Sprite Glow => glow != null ? glow : glow = SpriteManager.Create(ProceduralTexture.Glow(128));
    internal static Color Surface => Color.Lerp(UIColors.PanelBG, UIColors.ObjectBG, 0.55f);
    internal static float Part(float t, float start, float length) => Mathf.Clamp01((t - start) / length);
    // Stretched to really start at 0 and end at 1; the plain curves jump the last thousandth.
    private const float ExpoRest = 1f / 1024f;
    internal static float OutExpo(float u) => (1f - Mathf.Pow(2f, -10f * u)) / (1f - ExpoRest);
    internal static float InExpo(float u) => (Mathf.Pow(2f, (10f * u) - 10f) - ExpoRest) / (1f - ExpoRest);
    internal static float InOutExpo(float u) => u <= 0f ? 0f : u >= 1f ? 1f
        : u < 0.5f ? Mathf.Pow(2f, (20f * u) - 10f) * 0.5f
        : 1f - (Mathf.Pow(2f, 10f - (20f * u)) * 0.5f);
    internal static Color Alpha(Color color, float alpha) {
        color.a = alpha;
        return color;
    }
    // Frame-rate independent approach.
    internal static float Follow(float rate) => 1f - Mathf.Exp(-rate * Time.unscaledDeltaTime);
    internal static RectTransform Rect(string name, Transform parent) {
        GameObject obj = new(name);
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        return rect;
    }
    internal static RectTransform Fill(RectTransform rect) {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }
    internal static void Place(RectTransform rect, float centerX, float centerY, float width, float height) {
        rect.anchoredPosition = new Vector2(centerX, -centerY);
        rect.sizeDelta = new Vector2(width, height);
    }
    internal static Image Picture(string name, Transform parent, Sprite sprite, Color color, bool sliced = false) {
        Image image = Rect(name, parent).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }
    internal static TextMeshProUGUI Text(string name, Transform parent, string value, TextAlignmentOptions align) {
        TextMeshProUGUI text = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = FontManager.MenuFontAsset;
        text.text = value;
        text.alignment = align;
        text.color = Color.white;
        text.characterSpacing = -3f;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        text.richText = false;
        TextCompat.NoWrap(text);
        return text;
    }
    // Largest size up to max at which the text fits the width.
    internal static void FitSize(TMP_Text text, float max, float width) {
        text.fontSize = max;
        float wide = text.GetPreferredValues(text.text).x;
        if(wide > width && wide > 1f) text.fontSize = max * width / wide;
    }
    internal static string[] Lines(string key, string fallback) =>
        MainCore.Tr.Get(key, fallback).Split(['\n'], StringSplitOptions.RemoveEmptyEntries);
    // "name — detail"
    internal static (string Name, string Detail) Pair(string line) {
        int dash = line.IndexOf(" — ", StringComparison.Ordinal);
        return dash < 0 ? (line.Trim(), "") : (line[..dash].Trim(), line[(dash + 3)..].Trim());
    }
}
// One section of the page. Pose is a pure function of its own time, so skipping to the end is just another time.
internal abstract class CreditsSection {
    internal RectTransform Root;
    internal LayoutElement Size;
    internal float Time = -1f;
    internal float Top, Height;
    protected float Width;
    internal abstract float Length { get; }
    protected virtual bool Clip => true;
    internal void Build(Transform parent) {
        Root = CreditsKit.Rect(GetType().Name, parent);
        Root.pivot = new Vector2(0.5f, 1f);
        Size = Root.gameObject.AddComponent<LayoutElement>();
        if(Clip) Root.gameObject.AddComponent<RectMask2D>();
        Create();
    }
    internal Vector2 Fitted;
    internal void SetHeight(float view) {
        if(Size.preferredHeight != view) Size.minHeight = Size.preferredHeight = view;
    }
    internal void Fit(Vector2 size) {
        Fitted = size;
        Width = size.x;
        Height = size.y;
        Arrange(size.x, size.y);
    }
    protected abstract void Create();
    // Places everything at rest. Every section is exactly one view high.
    protected abstract void Arrange(float width, float view);
    internal abstract void Pose(float t);
    internal virtual void Idle() { }
    // Every frame while another page is taking over, and once this one is gone.
    internal virtual void Leaving() { }
    internal virtual void Left() { }
    protected static float Scale(float width, float view) => Mathf.Clamp(Mathf.Min(width / 1400f, view / 780f), 0.35f, 1.4f);
}
// Text whose letters move on their own.
internal sealed class CreditsLetters {
    internal readonly List<TextMeshProUGUI> Items = [];
    internal readonly List<float> Slots = [];
    internal float Total { get; private set; }
    private readonly string value;
    internal CreditsLetters(Transform parent, string value, TMP_FontAsset font = null) {
        this.value = value;
        foreach(char c in value) {
            TextMeshProUGUI letter = CreditsKit.Text("Letter", parent, c.ToString(), TextAlignmentOptions.Center);
            if(font != null) letter.font = font;
            Items.Add(letter);
        }
    }
    // Fits the word into the box; Slots get each letter's center, relative to the word's.
    internal float Arrange(float maxSize, float maxWidth, float tracking) {
        float size = maxSize;
        float total = Measure(size, tracking);
        if(total > maxWidth) {
            size *= maxWidth / total;
            total = Measure(size, tracking);
        }
        Total = total;
        float x = -total * 0.5f;
        for(int i = 0; i < Items.Count; i++) {
            float wide = Slots[i];
            Slots[i] = x + (wide * 0.5f);
            Items[i].rectTransform.sizeDelta = new Vector2(wide + size, size * 1.4f);
            x += wide + (size * tracking);
        }
        return size;
    }
    private float Measure(float size, float tracking) {
        Slots.Clear();
        float total = 0f;
        for(int i = 0; i < Items.Count; i++) {
            Items[i].fontSize = size;
            float wide = char.IsWhiteSpace(value[i]) ? size * 0.3f : Items[i].GetPreferredValues(Items[i].text).x;
            Slots.Add(wide);
            total += wide + (i > 0 ? size * tracking : 0f);
        }
        return total;
    }
}
// A headline rising out of its own baseline, with a rule drawn under it.
internal sealed class CreditsHeading {
    private readonly RectTransform clip, text, line;
    private readonly TextMeshProUGUI label, index;
    private float size;
    internal CreditsHeading(Transform parent, string title, string number) {
        clip = CreditsKit.Rect("Heading", parent);
        clip.pivot = new Vector2(0f, 1f);
        clip.gameObject.AddComponent<RectMask2D>();
        label = CreditsKit.Text("Title", clip, title, TextAlignmentOptions.Left);
        text = CreditsKit.Fill(label.rectTransform);
        index = CreditsKit.Text("Index", clip, number, TextAlignmentOptions.Right);
        index.color = UIColors.ObjectActive;
        CreditsKit.Fill(index.rectTransform);
        Image rule = CreditsKit.Picture("Rule", parent, null, CreditsKit.Alpha(Color.white, 0.16f));
        line = rule.rectTransform;
        line.pivot = new Vector2(0f, 0.5f);
    }
    // Returns where the content below may start.
    internal float Arrange(float x, float y, float width, float max) {
        CreditsKit.FitSize(label, max, width * 0.8f);
        size = label.fontSize;
        index.fontSize = size * 0.28f;
        CreditsKit.Place(clip, x, y, width, size * 1.35f);
        CreditsKit.Place(line, x, y + (size * 1.35f) + 10f, width, 2f);
        return y + (size * 1.35f) + 10f;
    }
    internal void Pose(float t) {
        float rise = CreditsKit.OutExpo(CreditsKit.Part(t, 0f, 0.9f));
        Vector2 shift = new(0f, -(1f - rise) * size * 1.5f);
        text.anchoredPosition = shift;
        index.rectTransform.anchoredPosition = shift * 0.6f;
        index.alpha = rise;
        line.localScale = new Vector3(CreditsKit.OutExpo(CreditsKit.Part(t, 0.1f, 1.1f)), 1f, 1f);
    }
}
