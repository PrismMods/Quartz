using Quartz.Core;
using Quartz.Resource;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Quartz.UI.Credits.CreditsKit;
namespace Quartz.UI.Credits;
// A card that fills with the accent under the pointer.
internal sealed class CreditsTile {
    private readonly RectTransform body;
    private readonly CanvasGroup group;
    private readonly Image back, flood;
    private readonly CreditsPattern pattern;
    private readonly TextMeshProUGUI name, detail, index;
    private Vector2 at, size;
    private float hover;
    private bool hovered;
    internal CreditsTile(Transform parent, string title, string caption, string number) {
        body = Rect("Tile " + title, parent);
        group = body.gameObject.AddComponent<CanvasGroup>();
        back = body.gameObject.AddComponent<Image>();
        back.sprite = MainCore.Spr.GetFilled(18f);
        back.type = Image.Type.Sliced;
        body.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        flood = Picture("Flood", body, null, Color.clear);
        RectTransform rise = flood.rectTransform;
        rise.anchorMin = Vector2.zero;
        rise.anchorMax = new Vector2(1f, 0f);
        rise.pivot = new Vector2(0.5f, 0f);
        rise.anchoredPosition = Vector2.zero;
        pattern = CreditsPattern.Create(body, title);
        index = Text("Index", body, number, TextAlignmentOptions.TopLeft);
        name = Text("Name", body, title, TextAlignmentOptions.BottomLeft);
        detail = Text("Detail", body, caption, TextAlignmentOptions.BottomLeft);
        detail.overflowMode = TextOverflowModes.Ellipsis;
        EventTrigger trigger = body.gameObject.AddComponent<EventTrigger>();
        UnityUtils.AddEvent(EventTriggerType.PointerEnter, _ => hovered = true, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerExit, _ => hovered = false, trigger);
    }
    internal void Arrange(float x, float y, float width, float height, float nameSize, float detailSize) {
        size = new Vector2(width, height);
        at = new Vector2(x + (width * 0.5f), -(y + (height * 0.5f)));
        body.sizeDelta = size;
        if(pattern != null) pattern.Arrange(width, height);
        float pad = Mathf.Min(28f, height * 0.16f);
        float inner = width - (pad * 2f);
        // Too short for three lines: the number goes.
        index.enabled = height >= 100f;
        FitSize(name, Mathf.Min(nameSize, height * 0.3f), inner);
        FitSize(detail, detailSize, inner);
        detail.fontSize = Mathf.Max(detail.fontSize, Mathf.Min(13f, detailSize));
        index.fontSize = Mathf.Max(13f, detailSize * 0.9f);
        float detailHigh = detail.fontSize * 1.3f, nameHigh = name.fontSize * 1.2f;
        Place(index.rectTransform, width * 0.5f, pad + 10f, inner, 20f);
        Place(name.rectTransform, width * 0.5f, height - pad - detailHigh - (nameHigh * 0.5f), inner, nameHigh);
        Place(detail.rectTransform, width * 0.5f, height - pad - (detailHigh * 0.5f), inner, detailHigh);
    }
    // Comes at rest from in front of and below the page; u is eased already.
    internal void Pose(float u, float alpha, float side) {
        float depth = Mathf.Lerp(0.42f, 1f, u);
        float scale = 1f / depth;
        body.anchoredPosition = at + new Vector2(side * 90f * (1f - u), -260f * (1f - u) * scale);
        body.localScale = new Vector3(scale, scale, 1f);
        body.localEulerAngles = new Vector3(0f, 0f, side * -9f * (1f - u));
        group.alpha = alpha;
    }
    internal void Idle() {
        if(!body.gameObject.activeInHierarchy) hovered = false;
        hover = Mathf.Lerp(hover, hovered ? 1f : 0f, Follow(9f));
        if(pattern != null) pattern.Idle(Mathf.Lerp(0.07f, 0.16f, hover));
        back.color = Surface;
        flood.color = UIColors.ObjectButton;
        flood.rectTransform.sizeDelta = new Vector2(0f, size.y * hover);
        index.color = Color.Lerp(UIColors.ObjectActive, Color.white, hover);
        detail.color = Alpha(Color.white, Mathf.Lerp(0.5f, 0.95f, hover));
    }
}
// Everyone after the lead, side by side.
internal sealed class CreditsTeam : CreditsSection {
    private const float Gap = 14f;
    private CreditsHeading heading;
    private readonly List<CreditsTile> tiles = [];
    internal override float Length => 1.8f + (tiles.Count * 0.12f);
    // The lead first.
    internal static string[] People() => Lines("CREDITS_TEAM_BODY",
        "koren — Lead Developer\nsbrothers7 — Framework Developer\nkkitut — UI/UX Developer\nsquare3ang — Overlay Developer");
    protected override void Create() {
        heading = new CreditsHeading(Root, MainCore.Tr.Get("CREDITS_TEAM", "Team PrismMods"), "02");
        string[] people = People();
        for(int i = 1; i < people.Length; i++) {
            (string name, string role) = Pair(people[i]);
            tiles.Add(new CreditsTile(Root, name, role, i.ToString("00")));
        }
    }
    protected override void Arrange(float width, float view) {
        float k = Scale(width, view), pad = 40f;
        float inner = width - (pad * 2f);
        float y = heading.Arrange(pad, 56f * k, inner, 92f * k) + (30f * k);
        float high = view - y - (48f * k);
        int columns = Mathf.Max(1, tiles.Count);
        float wide = (inner - (Gap * (columns - 1))) / columns;
        for(int i = 0; i < tiles.Count; i++)
            tiles[i].Arrange(pad + ((wide + Gap) * i), y, wide, high, 64f * k, Mathf.Max(15f, 20f * k));
    }
    internal override void Pose(float t) {
        heading.Pose(t);
        for(int i = 0; i < tiles.Count; i++) {
            float start = 0.15f + (i * 0.13f);
            tiles[i].Pose(OutExpo(Part(t, start, 1.3f)), OutExpo(Part(t, start, 0.6f)), i - ((tiles.Count - 1) * 0.5f));
        }
    }
    internal override void Idle() {
        foreach(CreditsTile tile in tiles) tile.Idle();
    }
}
// Everything the mod was built on.
internal sealed class CreditsWorks : CreditsSection {
    private const float Gap = 12f;
    private CreditsHeading heading;
    private readonly List<CreditsTile> tiles = [];
    private int columns = 3;
    internal override float Length => 1.5f + (tiles.Count * 0.08f);
    protected override void Create() {
        heading = new CreditsHeading(Root, MainCore.Tr.Get("CREDITS_PORTS", "Ported & referenced work"), "03");
        string[] lines = Lines("CREDITS_PORTS_BODY",
            "Overlayer — UI foundation (modlist.org)\n" +
            "O5Kit, Overlayer (modlist.org) — controls, scrolling\n" +
            "DM Note (lee-sihun) — Key Viewer editor icons\n" +
            "DecoPreview (rdzip) — Decoration Preview, GPLv3\n" +
            "FlipAndRotateTiles (tjwogud) — Flip & Rotate Tiles\n" +
            "AdofaiTweaks — editor tile-angle readout\n" +
            "HzHitSoundRenderer — Render All Hit Sounds\n" +
            "JipperKeyViewer — 108-key layout preset\n" +
            "Iridium (Xbodwf) — Tile Arc, Optimizer, LGPLv3");
        for(int i = 0; i < lines.Length; i++) {
            (string name, string detail) = Pair(lines[i]);
            tiles.Add(new CreditsTile(Root, name, detail, (i + 1).ToString("00")));
        }
    }
    protected override void Arrange(float width, float view) {
        float k = Scale(width, view), pad = 40f;
        float inner = width - (pad * 2f);
        float y = heading.Arrange(pad, 50f * k, inner, 76f * k) + (26f * k);
        columns = tiles.Count > 6 || width >= 1000f ? 3 : 2;
        int rows = Mathf.Max(1, (tiles.Count + columns - 1) / columns);
        float wide = (inner - (Gap * (columns - 1))) / columns;
        float high = (view - y - (44f * k) - (Gap * (rows - 1))) / rows;
        for(int i = 0; i < tiles.Count; i++)
            tiles[i].Arrange(pad + ((wide + Gap) * (i % columns)), y + ((high + Gap) * (i / columns)), wide, high,
                Mathf.Max(18f, 30f * k), Mathf.Max(13f, 17f * k));
    }
    internal override void Pose(float t) {
        heading.Pose(t);
        for(int i = 0; i < tiles.Count; i++) {
            float start = 0.15f + (((i % columns) + (i / columns)) * 0.11f);
            tiles[i].Pose(OutExpo(Part(t, start, 1.15f)), OutExpo(Part(t, start, 0.6f)), (i % columns) - ((columns - 1) * 0.5f));
        }
    }
    internal override void Idle() {
        foreach(CreditsTile tile in tiles) tile.Idle();
    }
}
