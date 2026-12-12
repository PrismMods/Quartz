using Quartz.Addons;
using Quartz.Core;
using Quartz.Features.Tuf;
using Quartz.Net;
using Quartz.Update;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Utility;
// Light running around the window border while something loads; the scroll indicator gives the border up meanwhile.
internal sealed class LoadingBorder : MaskableGraphic {
    private const float Corner = 12f;
    private const float Step = 12f;
    private const int CornerSteps = 8;
    private const float LapSeconds = 2f / 1.8f;
    private const float FadeInSeconds = 0.2f;
    // A check that answers at once still shows as a glow instead of a flicker.
    private const float MinSeconds = 0.6f;
    private const float TailLaps = 0.68f;
    private const float HeadUnits = 36f;
    private const float RestAlpha = 0.16f;
    // Distance inward from the window edge and its alpha: feather, border line, then the glow fading into the page.
    private static readonly float[] depths = [-0.5f, 0.5f, UICore.OUTLINE_WIDTH - 0.5f, UICore.OUTLINE_WIDTH + 0.5f, Corner];
    private static readonly float[] weights = [0f, 1f, 1f, 0.32f, 0f];
    private static LoadingBorder instance;
    private readonly List<(Vector2 Pos, Vector2 Inward, float At)> path = [];
    private Vector2 pathSize;
    // Laps of trail already faded away: all of it at rest, none while loading.
    private float faded = TailLaps;
    private float length, head, holdUntil;
    internal static bool Active { get; private set; }
    internal static void Create(RectTransform window) {
        GameObject obj = new("LoadingBorder");
        obj.transform.SetParent(window, false);
        obj.AddComponent<ThemeExempt>();
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        instance = obj.AddComponent<LoadingBorder>();
        instance.raycastTarget = false;
        Active = false;
        obj.SetActive(false);
    }
    internal static void Tick() {
        if(instance != null) instance.Advance();
    }
    private void Advance() {
        float now = Time.unscaledTime;
        bool loading = Loading();
        if(loading && !Active) holdUntil = now + MinSeconds;
        Active = loading || now < holdUntil;
        if(!Active && faded >= TailLaps) return;
        float dt = Time.unscaledDeltaTime;
        if(Active) {
            faded = Mathf.MoveTowards(faded, 0f, dt * TailLaps / FadeInSeconds);
            head = Mathf.Repeat(head + (dt / LapSeconds), 1f);
        } else {
            // The light stops where it is and its trail runs out behind it at the same speed.
            faded = Mathf.MoveTowards(faded, TailLaps, dt / LapSeconds);
        }
        bool visible = faded < TailLaps;
        if(gameObject.activeSelf != visible) gameObject.SetActive(visible);
        if(visible) SetVerticesDirty();
    }
    private static bool Loading() {
        if(UpdateService.Status is UpdateStatus.Checking or UpdateStatus.Installing) return true;
        if(MainCore.Tr.IsLoading || AddonUpdateCheck.Busy || NetworkCheck.Busy) return true;
        TufService tuf = TufService.Instance;
        if(tuf != null && (tuf.State == TufListState.Loading || tuf.LoadingMore || tuf.IsBusy
            || tuf.CheckingUpdates || tuf.MoveState == TufMoveState.Moving)) return true;
        TufPackService packs = TufPackService.Instance;
        return packs != null && (packs.ListState == TufPackListState.Loading
            || packs.DetailState == TufPackListState.Loading || packs.LoadingMore || packs.IsBusy);
    }
    protected override void OnPopulateMesh(VertexHelper vh) {
        vh.Clear();
        Rect rect = rectTransform.rect;
        if(rect.width <= Corner * 2f || rect.height <= Corner * 2f) return;
        if(rect.size != pathSize) BuildPath(rect);
        int rings = depths.Length;
        float rest = RestAlpha * (1f - (faded / TailLaps));
        foreach((Vector2 pos, Vector2 inward, float at) in path) {
            float light = Light(at);
            Color c = Color.Lerp(UIColors.ObjectActive, UIColors.ObjectActiveBright, light);
            for(int r = 0; r < rings; r++) {
                // The line keeps a faint rest color all the way round; the glow only follows the light.
                float a = r < 3 ? Mathf.Max(light, rest) : light;
                c.a = a * weights[r];
                vh.AddVert(pos + (inward * depths[r]), c, Vector2.zero);
            }
        }
        for(int i = 0; i + 1 < path.Count; i++)
            for(int r = 0; r + 1 < rings; r++) {
                int a = (i * rings) + r, b = a + rings;
                vh.AddTriangle(a, b, b + 1);
                vh.AddTriangle(b + 1, a + 1, a);
            }
    }
    private float Light(float at) {
        float behind = Mathf.Repeat((head * length) - at, length);
        float tail = Mathf.Clamp01(1f - (((behind / length) + faded) / TailLaps));
        float front = Mathf.Clamp01(1f - ((length - behind) / HeadUnits)) * Mathf.Pow(1f - (faded / TailLaps), 2f);
        return Mathf.Max(tail * tail, front);
    }
    // Clockwise from the top-left corner's end, closed by repeating the first point.
    private void BuildPath(Rect rect) {
        pathSize = rect.size;
        path.Clear();
        length = 0f;
        Side(new Vector2(rect.xMin + Corner, rect.yMax), new Vector2(rect.xMax - Corner, rect.yMax), Vector2.down);
        Arc(new Vector2(rect.xMax - Corner, rect.yMax - Corner), 90f);
        Side(new Vector2(rect.xMax, rect.yMax - Corner), new Vector2(rect.xMax, rect.yMin + Corner), Vector2.left);
        Arc(new Vector2(rect.xMax - Corner, rect.yMin + Corner), 0f);
        Side(new Vector2(rect.xMax - Corner, rect.yMin), new Vector2(rect.xMin + Corner, rect.yMin), Vector2.up);
        Arc(new Vector2(rect.xMin + Corner, rect.yMin + Corner), -90f);
        Side(new Vector2(rect.xMin, rect.yMin + Corner), new Vector2(rect.xMin, rect.yMax - Corner), Vector2.right);
        Arc(new Vector2(rect.xMin + Corner, rect.yMax - Corner), 180f);
        path.Add((path[0].Pos, path[0].Inward, length));
    }
    private void Side(Vector2 from, Vector2 to, Vector2 inward) {
        float side = Vector2.Distance(from, to);
        int steps = Mathf.Max(1, Mathf.CeilToInt(side / Step));
        for(int i = 0; i < steps; i++) {
            float t = (float)i / steps;
            path.Add((Vector2.Lerp(from, to, t), inward, length + (side * t)));
        }
        length += side;
    }
    private void Arc(Vector2 center, float startDegrees) {
        float arc = Corner * Mathf.PI * 0.5f;
        for(int i = 0; i < CornerSteps; i++) {
            float t = (float)i / CornerSteps;
            float angle = (startDegrees - (90f * t)) * Mathf.Deg2Rad;
            Vector2 outward = new(Mathf.Cos(angle), Mathf.Sin(angle));
            path.Add((center + (outward * Corner), -outward, length + (arc * t)));
        }
        length += arc;
    }
}
