using Quartz.Core;
using Quartz.Resource;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Credits;
// A grid of one shape that keeps sliding one way. The mesh is built once; only its rect moves, by less than a cell.
internal sealed class CreditsPattern : MaskableGraphic {
    private const float Cell = 46.4f;
    private const float Radius = 7.2f;
    // Soft rim in place of antialiasing.
    private const float Rim = 1.2f;
    private const int CircleSides = 24;
    private Vector2[] shape;
    // Stamped instead of the drawn shape when set.
    private Sprite stamp;
    public override Texture mainTexture => stamp != null ? stamp.texture : base.mainTexture;
    // Units per second.
    private Vector2 drift;
    private Vector2 size;
    internal static CreditsPattern Create(Transform parent, string person) {
        // Off the diagonal on purpose: each at its own slant.
        (int sides, float turn, Vector2 drift) = person.ToLowerInvariant() switch {
            "sbrothers7" => (CircleSides, 0f, new Vector2(-13f, -7.5f)),
            "kkitut" => (4, 0f, new Vector2(13f, 7.5f)),
            "square3ang" => (4, 45f, new Vector2(-7.5f, -13f)),
            _ => (0, 0f, Vector2.zero),
        };
        if(sides == 0) return null;
        CreditsPattern pattern = CreditsKit.Rect("Pattern", parent).gameObject.AddComponent<CreditsPattern>();
        pattern.raycastTarget = false;
        pattern.drift = drift;
        if(person.Equals("kkitut", StringComparison.OrdinalIgnoreCase))
            pattern.stamp = MainCore.Spr.Get(UISprite.Triangle128, Radius * 2f);
        pattern.shape = new Vector2[sides];
        for(int i = 0; i < sides; i++) {
            float angle = (turn + (i * 360f / sides)) * Mathf.Deg2Rad;
            pattern.shape[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
        return pattern;
    }
    internal void Arrange(float width, float height) {
        // A cell to spare on every side, so sliding never shows an end.
        size = new Vector2((Mathf.Ceil(width / Cell) + 2f) * Cell, (Mathf.Ceil(height / Cell) + 2f) * Cell);
        rectTransform.pivot = new Vector2(0f, 1f);
        rectTransform.sizeDelta = size;
        SetVerticesDirty();
    }
    internal void Idle(float alpha) {
        float now = Time.unscaledTime;
        rectTransform.anchoredPosition = new Vector2(
            Mathf.Repeat(drift.x * now, Cell) - Cell, Cell - Mathf.Repeat(-drift.y * now, Cell));
        canvasRenderer.SetAlpha(alpha);
    }
    protected override void OnPopulateMesh(VertexHelper vh) {
        vh.Clear();
        if(shape == null) return;
        Rect area = rectTransform.rect;
        Color32 ink = color, none = CreditsKit.Alpha(color, 0f);
        for(float x = Cell * 0.5f; x < size.x; x += Cell)
            for(float y = Cell * 0.5f; y < size.y; y += Cell) {
                Vector2 at = new(area.xMin + x, area.yMax - y);
                if(stamp != null) {
                    Stamp(vh, at, ink);
                    continue;
                }
                int first = vh.currentVertCount, sides = shape.Length;
                foreach(Vector2 corner in shape) {
                    vh.AddVert(at + (corner * Radius), ink, Vector2.zero);
                    vh.AddVert(at + (corner * (Radius + Rim)), none, Vector2.zero);
                }
                for(int i = 0; i < sides; i++) {
                    int a = first + (i * 2), b = first + ((i + 1) % sides * 2);
                    if(i > 0 && i < sides - 1) vh.AddTriangle(first, a, b);
                    vh.AddTriangle(a, a + 1, b + 1);
                    vh.AddTriangle(b + 1, b, a);
                }
            }
    }
    // Upside down: the texture points down.
    private static void Stamp(VertexHelper vh, Vector2 at, Color32 ink) {
        int i = vh.currentVertCount;
        vh.AddVert(at + new Vector2(-Radius, -Radius), ink, new Vector2(0f, 1f));
        vh.AddVert(at + new Vector2(-Radius, Radius), ink, new Vector2(0f, 0f));
        vh.AddVert(at + new Vector2(Radius, Radius), ink, new Vector2(1f, 0f));
        vh.AddVert(at + new Vector2(Radius, -Radius), ink, new Vector2(1f, 1f));
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i + 2, i + 3, i);
    }
}
