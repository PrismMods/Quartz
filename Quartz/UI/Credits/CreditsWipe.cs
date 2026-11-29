using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Credits;
// Cuts a plain image along a diagonal that travels from its top-left corner to its bottom-right one.
internal sealed class CreditsWipe : BaseMeshEffect {
    // The cut's soft edge, in the same 0..1 the cut travels.
    private const float Feather = 0.012f;
    private float cut = 2f;
    private readonly List<UIVertex> source = [], solid = [], edge = [];
    private Rect area;
    internal float Cut {
        set {
            if(Mathf.Approximately(cut, value)) return;
            cut = value;
            if(graphic != null) graphic.SetVerticesDirty();
        }
    }
    // 0 at the top-left corner, 1 at the bottom-right.
    private float Along(Vector3 at) =>
        (((at.x - area.xMin) / area.width) + ((area.yMax - at.y) / area.height)) * 0.5f;
    public override void ModifyMesh(VertexHelper vh) {
        if(!IsActive() || cut >= 1f + Feather || vh.currentVertCount != 4) return;
        source.Clear();
        UIVertex vertex = default;
        Vector2 low = new(float.MaxValue, float.MaxValue), high = new(float.MinValue, float.MinValue);
        for(int i = 0; i < 4; i++) {
            vh.PopulateUIVertex(ref vertex, i);
            low = Vector2.Min(low, vertex.position);
            high = Vector2.Max(high, vertex.position);
            source.Add(vertex);
        }
        vh.Clear();
        area = Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        if(area.width <= 0f || area.height <= 0f) return;
        Keep(source, solid, cut - Feather, true);
        Keep(source, edge, cut, true);
        List<UIVertex> band = [];
        Keep(edge, band, cut - Feather, false);
        Emit(vh, solid, false);
        Emit(vh, band, true);
    }
    // The part of a convex polygon on one side of the cut.
    private void Keep(List<UIVertex> polygon, List<UIVertex> result, float at, bool before) {
        result.Clear();
        for(int i = 0; i < polygon.Count; i++) {
            UIVertex a = polygon[i], b = polygon[(i + 1) % polygon.Count];
            float da = Along(a.position) - at, db = Along(b.position) - at;
            if(before) {
                da = -da;
                db = -db;
            }
            if(da >= 0f) result.Add(a);
            if((da > 0f && db < 0f) || (da < 0f && db > 0f)) result.Add(Mix(a, b, da / (da - db)));
        }
    }
    private static UIVertex Mix(UIVertex a, UIVertex b, float t) {
        UIVertex mixed = a;
        mixed.position = Vector3.Lerp(a.position, b.position, t);
        mixed.uv0 = Vector4.Lerp(a.uv0, b.uv0, t);
        return mixed;
    }
    private void Emit(VertexHelper vh, List<UIVertex> polygon, bool fading) {
        int first = vh.currentVertCount;
        foreach(UIVertex vertex in polygon) {
            UIVertex v = vertex;
            if(fading) {
                Color32 c = v.color;
                c.a = (byte)(c.a * Mathf.Clamp01((cut - Along(v.position)) / Feather));
                v.color = c;
            }
            vh.AddVert(v);
        }
        for(int i = 2; i < polygon.Count; i++) vh.AddTriangle(first, first + i - 1, first + i);
    }
}
// The same cut for things made of more than one quad: a stencil over whatever is inside it.
internal sealed class CreditsDiagonal : MaskableGraphic {
    private float cut = 1f;
    internal float Cut {
        set {
            if(Mathf.Approximately(cut, value)) return;
            cut = value;
            SetVerticesDirty();
        }
    }
    internal static CreditsDiagonal Create(Transform parent) {
        CreditsDiagonal cover = CreditsKit.Rect("Cover", parent).gameObject.AddComponent<CreditsDiagonal>();
        cover.raycastTarget = false;
        cover.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        return cover;
    }
    protected override void OnPopulateMesh(VertexHelper vh) {
        vh.Clear();
        if(cut <= 0f) return;
        Rect area = rectTransform.rect;
        // A 45 degree line crossing the box: the box's corner cut off by x + y = reach.
        float reach = (area.width + area.height) * Mathf.Min(1f, cut);
        Vector2 corner = new(area.xMin, area.yMax);
        float right = Mathf.Min(reach, area.width), down = Mathf.Min(reach, area.height);
        vh.AddVert(corner, color, Vector2.zero);
        vh.AddVert(corner + new Vector2(right, 0f), color, Vector2.zero);
        vh.AddVert(corner + new Vector2(right, -Mathf.Min(reach - right, area.height)), color, Vector2.zero);
        vh.AddVert(corner + new Vector2(Mathf.Min(reach - down, area.width), -down), color, Vector2.zero);
        vh.AddVert(corner + new Vector2(0f, -down), color, Vector2.zero);
        for(int i = 2; i < 5; i++) vh.AddTriangle(0, i - 1, i);
    }
}
