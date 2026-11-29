using Quartz.Core;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Quartz.UI.Credits.CreditsKit;
namespace Quartz.UI.Credits;
// One half of the logo's crystal, drawn as a shape so it stays sharp at any size. Its rect is the logo's.
internal sealed class CreditsCrystal : MaskableGraphic {
    internal static readonly Vector2[] Left = [new(0.377f, 0.187f), new(0.538f, 0.08f), new(0.375f, 0.915f), new(0.29f, 0.838f)];
    internal static readonly Vector2[] Right = [new(0.55f, 0.083f), new(0.711f, 0.33f), new(0.548f, 0.9f), new(0.386f, 0.92f)];
    internal Vector2[] Shape;
    protected override void OnPopulateMesh(VertexHelper vh) {
        vh.Clear();
        if(Shape == null) return;
        Rect area = rectTransform.rect;
        foreach(Vector2 point in Shape)
            vh.AddVert(new Vector3(area.xMin + (point.x * area.width), area.yMax - (point.y * area.height)), color, Vector2.zero);
        vh.AddTriangle(0, 1, 2);
        vh.AddTriangle(2, 3, 0);
    }
}
// The lead developer's own page: a dark accent from edge to edge, the crystal alone in the middle, the name small in a corner.
internal sealed class CreditsLead : CreditsSection {
    private const int Rows = 6;
    private const string Unit = "Founded by koren   ";
    private const float RowTilt = -11f;
    private RectTransform crystal, rule;
    private readonly RectTransform[] halves = new RectTransform[2];
    private readonly CreditsWipe[] halfWipes = new CreditsWipe[2];
    private CreditsWipe wipe;
    private CanvasGroup scenery;
    private CreditsClouds clouds;
    private CreditsField field;
    private RectTransform rowsRoot;
    private readonly TextMeshProUGUI[] rows = new TextMeshProUGUI[Rows];
    private float rowStep;
    private CreditsLetters name;
    private float[] lifts;
    private TextMeshProUGUI role, index;
    private Vector2 nameAt, lean;
    private float nameSize, posed;
    internal override float Length => 3f;
    protected override void Create() {
        string[] team = CreditsTeam.People();
        (string person, string job) = team.Length > 0 ? Pair(team[0]) : ("", "");
        Image back = Picture("Back", Root, null, Color.Lerp(UIColors.PanelBG, UIColors.ObjectButton, 0.3f));
        Fill(back.rectTransform);
        wipe = back.gameObject.AddComponent<CreditsWipe>();
        RectTransform behind = Fill(Rect("Scenery", Root));
        scenery = behind.gameObject.AddComponent<CanvasGroup>();
        scenery.blocksRaycasts = false;
        clouds = new CreditsClouds(behind, 6, 0.13f);
        rowsRoot = Rect("Rows", behind);
        rowsRoot.localEulerAngles = new Vector3(0f, 0f, RowTilt);
        for(int i = 0; i < Rows; i++) {
            rows[i] = Text("Row", rowsRoot, Unit, TextAlignmentOptions.Left);
            rows[i].color = Alpha(Color.white, i % 2 == 0 ? 0.035f : 0.018f);
            rows[i].rectTransform.anchorMin = rows[i].rectTransform.anchorMax = rows[i].rectTransform.pivot = new Vector2(0f, 0.5f);
        }
        crystal = Rect("Crystal", Root);
        for(int i = 0; i < 2; i++) {
            halves[i] = Fill(Rect("Half", crystal));
            CreditsCrystal shape = halves[i].gameObject.AddComponent<CreditsCrystal>();
            shape.Shape = i == 0 ? CreditsCrystal.Left : CreditsCrystal.Right;
            shape.color = Alpha(Color.white, i == 0 ? 0.08f : 0.17f);
            shape.raycastTarget = false;
            halfWipes[i] = halves[i].gameObject.AddComponent<CreditsWipe>();
        }
        RectTransform fieldRect = Fill(Rect("Field", Root));
        fieldRect.gameObject.AddComponent<ThemeExempt>();
        field = fieldRect.gameObject.AddComponent<CreditsField>();
        field.raycastTarget = false;
        field.Scatter();
        name = new CreditsLetters(Root, person);
        lifts = new float[name.Items.Count];
        role = Text("Role", Root, job, TextAlignmentOptions.Left);
        index = Text("Index", Root, "01", TextAlignmentOptions.Right);
        rule = Picture("Rule", Root, null, Alpha(Color.white, 0.22f)).rectTransform;
        rule.pivot = new Vector2(0f, 0.5f);
    }
    protected override void Arrange(float width, float view) {
        float k = Scale(width, view), pad = 40f;
        float height = view;
        clouds.Arrange(width, height);
        float tall = height * 0.98f;
        Place(crystal, width * 0.5f, height * 0.5f, tall, tall);
        float high = height * 0.27f;
        Place(rowsRoot, width * 0.5f, height * 0.5f, width * 1.4f, high * Rows);
        for(int i = 0; i < Rows; i++) {
            rows[i].fontSize = high * 0.95f;
            rowStep = Mathf.Max(60f, rows[i].GetPreferredValues(Unit + Unit).x - rows[i].GetPreferredValues(Unit).x);
            int copies = Mathf.Min(40, Mathf.CeilToInt(width * 1.4f / rowStep) + 2);
            rows[i].text = string.Concat(Enumerable.Repeat(Unit, copies));
            rows[i].rectTransform.sizeDelta = new Vector2(rowStep * copies, high);
        }
        // A corner of type: the name only a little larger than what they do.
        role.fontSize = index.fontSize = Mathf.Max(16f, 30f * k);
        nameSize = name.Arrange(Mathf.Max(22f, 46f * k), width * 0.6f, -0.02f);
        float foot = height - Mathf.Max(30f, 48f * k);
        float over = foot - (role.fontSize * 0.75f) - (nameSize * 0.62f);
        nameAt = new Vector2(pad + (name.Total * 0.5f), over);
        Place(rule, pad, over - (nameSize * 0.85f), width - (pad * 2f), 1.5f);
        Place(role.rectTransform, pad + (width * 0.3f), foot, width * 0.6f, role.fontSize * 1.4f);
        Place(index.rectTransform, width - pad - (width * 0.1f), foot, width * 0.2f, index.fontSize * 1.4f);
    }
    internal override void Pose(float t) {
        posed = t;
        float sweep = OutExpo(Part(t, 0f, 1.3f));
        wipe.Cut = t <= 0f ? -1f : sweep >= 1f ? 2f : Mathf.Lerp(0f, 1.02f, sweep);
        scenery.alpha = OutExpo(Part(t, 0.35f, 1.6f));
        for(int i = 0; i < 2; i++) {
            float u = OutExpo(Part(t, 0.3f + (i * 0.17f), 1.2f));
            halfWipes[i].Cut = t <= 0.3f + (i * 0.17f) ? -1f : u >= 1f ? 2f : Mathf.Lerp(0f, 1.02f, u);
            // The halves come along the crystal's own axis, from opposite ends.
            float side = i == 0 ? 1f : -1f;
            halves[i].anchoredPosition = new Vector2(0.2f, 1f) * (side * Height * 0.7f * (1f - u));
        }
        rule.localScale = new Vector3(OutExpo(Part(t, 1f, 1.2f)), 1f, 1f);
        float foot = OutExpo(Part(t, 1.15f, 1.1f));
        float shift = (1f - foot) * -120f;
        role.rectTransform.anchoredPosition = new Vector2(40f + (Width * 0.3f) + shift, role.rectTransform.anchoredPosition.y);
        index.rectTransform.anchoredPosition = new Vector2(Width - 40f - (Width * 0.1f) - shift, index.rectTransform.anchoredPosition.y);
        role.color = index.color = Alpha(Color.white, foot * 0.6f);
        PlaceName();
    }
    private void PlaceName() {
        for(int i = 0; i < name.Items.Count; i++) {
            float u = OutExpo(Part(posed, 0.5f + (i * 0.1f), 1.15f));
            float far = (220f + (70f * i)) * (1f - u);
            RectTransform rect = name.Items[i].rectTransform;
            rect.anchoredPosition = new Vector2(nameAt.x + name.Slots[i] - far, -nameAt.y + far + (lifts[i] * nameSize * 0.12f));
            float scale = 1f + (lifts[i] * 0.06f);
            rect.localScale = new Vector3(scale, scale, 1f);
            name.Items[i].alpha = u;
        }
    }
    internal override void Idle() {
        float now = UnityEngine.Time.unscaledTime;
        clouds.Idle(1f);
        field.Step();
        for(int i = 0; i < Rows; i++) {
            float run = Mathf.Repeat((now * (i % 2 == 0 ? 22f : -16f)) + (rowStep * 0.37f * i), rowStep);
            float y = (((Rows - 1) * 0.5f) - i) * (rowsRoot.sizeDelta.y / Rows);
            rows[i].rectTransform.anchoredPosition = new Vector2(run - rowStep, y);
        }
        Vector2 pointer = default;
        bool over = RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, Input.mousePosition, null, out pointer);
        // From the section's top-left corner, like everything placed in it.
        pointer.x += Width * 0.5f;
        bool inside = over && pointer.x >= 0f && pointer.x <= Width && pointer.y <= 0f && pointer.y >= -Height;
        Vector2 want = inside ? new Vector2((pointer.x / Width) - 0.5f, (pointer.y / Height) + 0.5f) : Vector2.zero;
        lean = Vector2.Lerp(lean, want, Follow(5f));
        crystal.anchoredPosition = new Vector2(Width * 0.5f, -Height * 0.5f) + (lean * 70f);
        crystal.localEulerAngles = new Vector3(0f, 0f, (Mathf.Sin(now * 0.35f) * 2.5f) - (lean.x * 8f));
        rowsRoot.anchoredPosition = new Vector2(Width * 0.5f, -Height * 0.5f) - (lean * 40f);
        // Letters rise toward the pointer.
        for(int i = 0; i < lifts.Length; i++) {
            float away = Vector2.Distance(pointer, new Vector2(nameAt.x + name.Slots[i], -nameAt.y));
            float near = inside ? Mathf.Clamp01(1f - (away / (nameSize * 1.4f))) : 0f;
            lifts[i] = Mathf.Lerp(lifts[i], near, Follow(8f));
        }
        PlaceName();
    }
}
