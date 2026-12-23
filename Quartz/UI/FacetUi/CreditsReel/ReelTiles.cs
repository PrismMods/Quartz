using UnityEngine;
using UnityEngine.UIElements;
using static Quartz.UI.FacetUi.CreditsReel.ReelKit;
namespace Quartz.UI.FacetUi.CreditsReel;
/// <summary>A card that fills with the accent under the pointer.</summary>
internal sealed class ReelTile {
    private readonly VisualElement body, flood;
    private readonly ReelPattern pattern;
    private readonly Label name, detail, index;
    private float hover, nameRatio = float.NaN, detailRatio = float.NaN;
    internal ReelTile(VisualElement parent, string title, string caption, string number) {
        body = Box("Tile " + title, parent);
        body.style.overflow = Overflow.Hidden;
        body.style.borderTopLeftRadius = body.style.borderTopRightRadius = 18f;
        body.style.borderBottomLeftRadius = body.style.borderBottomRightRadius = 18f;
        // Rises from the tile's foot: full size for good, scaled, so nothing is laid out again.
        flood = Fill(Box("Flood", body));
        flood.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(100f));
        pattern = ReelPattern.Create(body, title);
        index = Text("Index", body, number, TextAnchor.UpperLeft);
        name = Text("Name", body, title, TextAnchor.LowerLeft);
        detail = Text("Detail", body, caption, TextAnchor.LowerLeft);
        detail.style.overflow = Overflow.Hidden;
        detail.style.textOverflow = TextOverflow.Ellipsis;
    }
    internal void Arrange(float x, float y, float width, float height, float nameSize, float detailSize) {
        Place(body, x + (width * 0.5f), y + (height * 0.5f), width, height);
        pattern?.Arrange(width, height);
        float pad = Mathf.Min(28f, height * 0.16f);
        float inner = width - (pad * 2f);
        // Too short for three lines: the number goes.
        index.style.display = height >= 100f ? DisplayStyle.Flex : DisplayStyle.None;
        float big = Fit(name, ref nameRatio, Mathf.Min(nameSize, height * 0.3f), inner), nameHigh = big * 1.2f;
        float small = Mathf.Max(Fit(detail, ref detailRatio, detailSize, inner), Mathf.Min(13f, detailSize));
        float detailHigh = small * 1.3f;
        Set(index, Mathf.Max(13f, detailSize * 0.9f), width * 0.5f, pad + 10f, inner, 20f);
        Set(name, big, width * 0.5f, height - pad - detailHigh - (nameHigh * 0.5f), inner, nameHigh);
        Set(detail, small, width * 0.5f, height - pad - (detailHigh * 0.5f), inner, detailHigh);
    }
    // Comes to rest from in front of and below the page; u is eased already.
    internal void Pose(float u, float alpha, float side) {
        float scale = 1f / Mathf.Lerp(0.42f, 1f, u);
        Move(body, side * 90f * (1f - u), 260f * (1f - u) * scale);
        Size(body, scale, scale);
        Turn(body, side * 9f * (1f - u));
        body.style.opacity = alpha;
    }
    internal void Idle() {
        bool hovered = ReelKit.Over && body.worldBound.Contains(ReelKit.Pointer);
        hover = Mathf.Lerp(hover, hovered ? 1f : 0f, Follow(9f));
        pattern?.Idle(Mathf.Lerp(0.07f, 0.16f, hover));
        body.style.backgroundColor = Surface;
        flood.style.backgroundColor = UIColors.ObjectButton;
        Size(flood, 1f, hover);
        index.style.color = Color.Lerp(UIColors.ObjectActive, Color.white, hover);
        detail.style.color = Alpha(Color.white, Mathf.Lerp(0.5f, 0.95f, hover));
    }
}
/// <summary>Everyone after the lead, side by side.</summary>
internal sealed class ReelTeam : ReelSection {
    private const float Gap = 14f;
    private ReelHeading heading;
    private readonly List<ReelTile> tiles = [];
    internal override float Length => 1.8f + (tiles.Count * 0.12f);
    // The lead first.
    internal static string[] People() => Lines("CREDITS_TEAM_BODY",
        "koren — Lead Developer\nsbrothers7 — Framework Developer\nkkitut — UI/UX Developer\nsquare3ang — Overlay Developer");
    protected override void Create() {
        heading = new ReelHeading(Root, QuartzHost.Text("CREDITS_TEAM", "Team PrismMods"), "02");
        string[] people = People();
        for(int i = 1; i < people.Length; i++) {
            (string name, string role) = Pair(people[i]);
            tiles.Add(new ReelTile(Root, name, role, i.ToString("00")));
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
        foreach(ReelTile tile in tiles) tile.Idle();
    }
}
/// <summary>Everything the mod was built on.</summary>
internal sealed class ReelWorks : ReelSection {
    private const float Gap = 12f;
    private ReelHeading heading;
    private readonly List<ReelTile> tiles = [];
    private int columns = 3;
    internal override float Length => 1.5f + (tiles.Count * 0.08f);
    protected override void Create() {
        heading = new ReelHeading(Root, QuartzHost.Text("CREDITS_PORTS", "Ported & referenced work"), "03");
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
            tiles.Add(new ReelTile(Root, name, detail, (i + 1).ToString("00")));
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
        foreach(ReelTile tile in tiles) tile.Idle();
    }
}
