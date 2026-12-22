using Newtonsoft.Json.Linq;
namespace Quartz.Features.KeyViewer.Layout;
internal static partial class KvQuickSetup {
    internal const float OutlineWidth = 2f;
    private const float EdgeTolerance = 0.5f;
    private static readonly string[] ThemeClears = [
        "backgroundGradient", "activeBackgroundGradient", "borderGradient", "activeBorderGradient",
        "fontGradient", "activeFontGradient", "idleTransparent", "activeTransparent",
    ];
    private static bool Boxed(KvElement el) => el.Kind is KvElementKind.Key or KvElementKind.Stat;
    private static void Write(KvElement el, string key, JToken value) {
        el.Raw[key] = value;
        JObject outer = el.Container;
        if(!ReferenceEquals(outer, el.Raw) && outer[key] != null) outer[key] = value.DeepClone();
    }
    private static void Clear(KvElement el, string key) {
        el.Raw.Remove(key);
        JObject outer = el.Container;
        if(!ReferenceEquals(outer, el.Raw)) outer.Remove(key);
    }
    internal static void ApplyTheme(KvDocument doc, string tab, KvQuickTheme theme, bool foot) {
        if(doc == null || theme == null || !doc.HasTab(tab)) return;
        List<KvElement> all = doc.AllElements(tab);
        HashSet<KvElement> firstRow = [];
        if(!foot) {
            List<KvElement> keys = [];
            foreach(KvElement el in all)
                if(el.Kind == KvElementKind.Key && !el.Foot) keys.Add(el);
            List<List<KvElement>> rows = KvArrange.Rows(keys);
            if(rows.Count > 0) firstRow.UnionWith(rows[0]);
        }
        foreach(KvElement el in all) {
            if(!Boxed(el)) continue;
            foreach(string key in ThemeClears) Clear(el, key);
            Write(el, "backgroundColor", theme.Bg);
            Write(el, "activeBackgroundColor", theme.BgPressed);
            Write(el, "borderColor", theme.Border);
            Write(el, "activeBorderColor", theme.BorderPressed);
            Write(el, "fontColor", theme.Font);
            Write(el, "activeFontColor", theme.FontPressed);
            if(el.Raw["counter"] is JObject counter && (counter["fill"] is JObject || el.Kind == KvElementKind.Stat))
                counter["fill"] = new JObject { ["idle"] = theme.Font, ["active"] = theme.FontPressed };
            if(el.Kind != KvElementKind.Key) continue;
            Write(el, "noteColor", firstRow.Contains(el) ? theme.Note : theme.Note2);
            Write(el, "noteOpacity", 100);
        }
    }
    internal static bool OutlineOn(KvDocument doc, string tab) {
        if(doc == null || !doc.HasTab(tab)) return true;
        foreach(KvElement el in doc.AllElements(tab))
            if(Boxed(el) && BorderWidth(el) > 0.01f) return true;
        return false;
    }
    private static float BorderWidth(KvElement el) {
        JToken t = el.Raw["borderWidth"];
        if(t is not JValue { Type: JTokenType.Integer or JTokenType.Float }) return 3f;
        return t.ToObject<float>();
    }
    internal static void SetOutline(KvDocument doc, string tab, bool on) {
        if(doc == null || !doc.HasTab(tab)) return;
        foreach(KvElement el in doc.AllElements(tab))
            if(Boxed(el)) Write(el, "borderWidth", on ? OutlineWidth : 0f);
    }
    internal static bool HasStat(KvDocument doc, string tab, string statType) {
        if(doc == null || !doc.HasTab(tab)) return false;
        foreach(KvElement el in doc.Elements(tab, KvElementKind.Stat))
            if(string.Equals(el.StatType, statType, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
    internal static bool StatShown(KvDocument doc, string tab, string statType) {
        if(doc == null || !doc.HasTab(tab)) return false;
        foreach(KvElement el in doc.Elements(tab, KvElementKind.Stat))
            if(string.Equals(el.StatType, statType, StringComparison.OrdinalIgnoreCase) && !el.Hidden) return true;
        return false;
    }
    internal static void SetStatShown(KvDocument doc, string tab, string statType, bool shown) {
        if(doc == null || !doc.HasTab(tab)) return;
        foreach(KvElement el in doc.Elements(tab, KvElementKind.Stat)) {
            if(!string.Equals(el.StatType, statType, StringComparison.OrdinalIgnoreCase)) continue;
            if(shown) el.Raw.Remove("hidden");
            else el.Hidden = true;
        }
    }
    internal static float? GapOf(KvDocument doc, string tab) =>
        doc == null || !doc.HasTab(tab) ? null : GapOf(GridKeys(doc, tab));
    internal static float? GapOf(IReadOnlyList<KvElement> keys) {
        float best = float.MaxValue;
        // Read once: each of an element's bounds is a JSON lookup, and every pair is compared.
        (float L, float T, float R, float B)[] rects = [.. keys.Select(static k => (k.X, k.Y, k.X + k.W, k.Y + k.H))];
        for(int i = 0; i < rects.Length; i++) {
            (float L, float T, float R, float B) a = rects[i];
            for(int j = 0; j < rects.Length; j++) {
                if(i == j) continue;
                (float L, float T, float R, float B) b = rects[j];
                if(b.L >= a.R - EdgeTolerance && b.T < a.B && a.T < b.B) best = Math.Min(best, b.L - a.R);
                if(b.T >= a.B - EdgeTolerance && b.L < a.R && a.L < b.R) best = Math.Min(best, b.T - a.B);
            }
        }
        return best == float.MaxValue ? null : Math.Max(0f, best);
    }
    internal static void SetGap(KvDocument doc, string tab, float gap) {
        if(doc == null || !doc.HasTab(tab)) return;
        SetGap(GridKeys(doc, tab), doc.AllElements(tab), gap);
    }
    internal static void SetGap(IReadOnlyList<KvElement> grid, IReadOnlyList<KvElement> move, float gap) {
        float? current = GapOf(grid);
        if(current == null) return;
        float delta = Math.Max(0f, gap) - current.Value;
        if(Math.Abs(delta) < 0.001f) return;
        List<float> rights = Edges(grid, static e => e.X + e.W);
        List<float> bottoms = Edges(grid, static e => e.Y + e.H);
        foreach(KvElement el in move) {
            float l = el.X, t = el.Y, r = el.X + el.W, b = el.Y + el.H;
            float nl = l + Before(rights, l + EdgeTolerance) * delta;
            float nt = t + Before(bottoms, t + EdgeTolerance) * delta;
            float nr = r + Before(rights, r - EdgeTolerance) * delta;
            float nb = b + Before(bottoms, b - EdgeTolerance) * delta;
            el.X = (float)Math.Round(nl, 2);
            el.Y = (float)Math.Round(nt, 2);
            el.W = (float)Math.Round(Math.Max(KvElement.MinSize, nr - nl), 2);
            el.H = (float)Math.Round(Math.Max(KvElement.MinSize, nb - nt), 2);
        }
    }
    private static List<KvElement> GridKeys(KvDocument doc, string tab) {
        List<KvElement> keys = [];
        foreach(KvElement el in doc.Elements(tab, KvElementKind.Key))
            if(!el.Hidden) keys.Add(el);
        return keys;
    }
    private static List<float> Edges(IReadOnlyList<KvElement> els, Func<KvElement, float> pick) {
        List<float> edges = [];
        foreach(KvElement el in els) {
            float v = pick(el);
            bool seen = false;
            foreach(float e in edges)
                if(Math.Abs(e - v) < EdgeTolerance) { seen = true; break; }
            if(!seen) edges.Add(v);
        }
        edges.Sort();
        return edges;
    }
    private static int Before(List<float> edges, float limit) {
        int n = 0;
        foreach(float e in edges)
            if(e < limit) n++;
        return n;
    }
}
