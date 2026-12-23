using UnityEngine;
using UnityEngine.UIElements;
using static Quartz.UI.FacetUi.CreditsReel.ReelKit;
namespace Quartz.UI.FacetUi.CreditsReel;
/// <summary>The lead developer's own page: a dark accent from edge to edge, the crystal alone in the middle, the name small in a corner.</summary>
internal sealed class ReelLead : ReelSection {
    private const int Rows = 6;
    private const string Unit = "Founded by koren   ";
    private const float RowTilt = 11f;
    // The halves of the logo's crystal, drawn as shapes so they stay sharp at any size.
    private static readonly Vector2[] LeftHalf = [new(0.377f, 0.187f), new(0.538f, 0.08f), new(0.375f, 0.915f), new(0.29f, 0.838f)];
    private static readonly Vector2[] RightHalf = [new(0.55f, 0.083f), new(0.711f, 0.33f), new(0.548f, 0.9f), new(0.386f, 0.92f)];
    private VisualElement crystal, rule, scenery, rowsRoot;
    private readonly ReelWipe[] halves = new ReelWipe[2];
    private ReelWipe wipe;
    private ReelClouds clouds;
    private ReelShards field;
    private readonly Label[] rows = new Label[Rows];
    private float rowStep, rowRatio = float.NaN;
    private ReelLetters name;
    private float[] lifts;
    private Label role, index;
    private Vector2 nameAt, lean;
    private float nameSize, posed;
    internal override float Length => 3f;

    protected override void Create() {
        string[] team = ReelTeam.People();
        (string person, string job) = team.Length > 0 ? Pair(team[0]) : ("", "");
        wipe = new ReelWipe("Back", Root, Color.Lerp(UIColors.PanelBG, UIColors.ObjectButton, 0.3f));
        Fill(wipe.Root);
        scenery = Fill(Box("Scenery", Root));
        clouds = new ReelClouds(scenery, 6, 0.13f);
        rowsRoot = Box("Rows", scenery);
        Turn(rowsRoot, RowTilt);
        for(int i = 0; i < Rows; i++) {
            rows[i] = Text("Row", rowsRoot, Hard(Unit), TextAnchor.MiddleLeft);
            rows[i].style.color = Alpha(Color.white, i % 2 == 0 ? 0.035f : 0.018f);
        }
        crystal = Box("Crystal", Root);
        for(int i = 0; i < 2; i++) {
            halves[i] = new ReelWipe("Half", crystal, Alpha(Color.white, i == 0 ? 0.08f : 0.17f), i == 0 ? LeftHalf : RightHalf);
            Fill(halves[i].Root);
        }
        field = new ReelShards(Root);
        name = new ReelLetters(Root, person);
        lifts = new float[name.Items.Count];
        role = Text("Role", Root, job, TextAnchor.MiddleLeft);
        index = Text("Index", Root, "01", TextAnchor.MiddleRight);
        rule = Box("Rule", Root, Alpha(Color.white, 0.22f));
        rule.style.transformOrigin = new TransformOrigin(0f, UnityEngine.UIElements.Length.Percent(50f));
    }

    protected override void Arrange(float width, float view) {
        float k = Scale(width, view), pad = 40f;
        clouds.Arrange(width, view);
        float tall = view * 0.98f;
        Place(crystal, width * 0.5f, view * 0.5f, tall, tall);
        float high = view * 0.27f;
        Place(rowsRoot, width * 0.5f, view * 0.5f, width * 1.4f, high * Rows);
        // One unit's width, measured between repeats so the trailing spaces count.
        if(float.IsNaN(rowRatio)) rowRatio = Measure(rows[0], Hard(Unit + Unit)) - Measure(rows[0], Hard(Unit));
        rowStep = Mathf.Max(60f, rowRatio * high * 0.95f);
        int copies = Mathf.Min(40, Mathf.CeilToInt(width * 1.4f / rowStep) + 2);
        for(int i = 0; i < Rows; i++) {
            rows[i].text = Hard(string.Concat(Enumerable.Repeat(Unit, copies)));
            Set(rows[i], high * 0.95f, rowStep * copies * 0.5f, (i + 0.5f) * high, rowStep * copies, high);
        }
        // A corner of type: the name only a little larger than what they do.
        float small = Mathf.Max(16f, 30f * k);
        nameSize = name.Arrange(Mathf.Max(22f, 46f * k), width * 0.6f, -0.02f);
        float foot = view - Mathf.Max(30f, 48f * k);
        float over = foot - (small * 0.75f) - (nameSize * 0.62f);
        nameAt = new Vector2(pad + (name.Total * 0.5f), over);
        Place(rule, width * 0.5f, over - (nameSize * 0.85f), width - (pad * 2f), 1.5f);
        Set(role, small, pad + (width * 0.3f), foot, width * 0.6f, small * 1.4f);
        Set(index, small, width - pad - (width * 0.1f), foot, width * 0.2f, small * 1.4f);
    }

    internal override void Pose(float t) {
        posed = t;
        float sweep = OutExpo(Part(t, 0f, 1.3f));
        wipe.Cut = t <= 0f ? -1f : sweep >= 1f ? 2f : Mathf.Lerp(0f, 1.02f, sweep);
        scenery.style.opacity = OutExpo(Part(t, 0.35f, 1.6f));
        for(int i = 0; i < 2; i++) {
            float u = OutExpo(Part(t, 0.3f + (i * 0.17f), 1.2f));
            halves[i].Cut = t <= 0.3f + (i * 0.17f) ? -1f : u >= 1f ? 2f : Mathf.Lerp(0f, 1.02f, u);
            // The halves come along the crystal's own axis, from opposite ends.
            float far = (i == 0 ? 1f : -1f) * Height * 0.7f * (1f - u);
            Move(halves[i].Root, 0.2f * far, -far);
        }
        Size(rule, OutExpo(Part(t, 1f, 1.2f)), 1f);
        float foot = OutExpo(Part(t, 1.15f, 1.1f));
        float shift = (1f - foot) * -120f;
        Move(role, shift, 0f);
        Move(index, -shift, 0f);
        role.style.color = index.style.color = Alpha(Color.white, foot * 0.6f);
        PlaceName();
    }
    private void PlaceName() {
        for(int i = 0; i < name.Items.Count; i++) {
            float u = OutExpo(Part(posed, 0.5f + (i * 0.1f), 1.15f));
            float far = (220f + (70f * i)) * (1f - u);
            name.Put(i, nameAt.x + name.Slots[i] - far, nameAt.y - far - (lifts[i] * nameSize * 0.12f), 1f + (lifts[i] * 0.06f));
            name.Items[i].style.opacity = u;
        }
    }

    internal override void Idle() {
        float now = UnityEngine.Time.unscaledTime;
        clouds.Idle(1f);
        field.Step();
        for(int i = 0; i < Rows; i++)
            Move(rows[i], Mathf.Repeat((now * (i % 2 == 0 ? 22f : -16f)) + (rowStep * 0.37f * i), rowStep) - rowStep, 0f);
        Vector2 pointer = Pointer;
        bool inside = Pointed;
        Vector2 want = inside ? new Vector2((pointer.x / Width) - 0.5f, (pointer.y / Height) - 0.5f) : Vector2.zero;
        lean = Vector2.Lerp(lean, want, Follow(5f));
        Move(crystal, lean.x * 70f, lean.y * 70f);
        Turn(crystal, (lean.x * 8f) - (Mathf.Sin(now * 0.35f) * 2.5f));
        Move(rowsRoot, lean.x * -40f, lean.y * -40f);
        // Letters rise toward the pointer.
        for(int i = 0; i < lifts.Length; i++) {
            float away = Vector2.Distance(pointer, new Vector2(nameAt.x + name.Slots[i], nameAt.y));
            float near = inside ? Mathf.Clamp01(1f - (away / (nameSize * 1.4f))) : 0f;
            lifts[i] = Mathf.Lerp(lifts[i], near, Follow(8f));
        }
        PlaceName();
    }
}
