using System.Globalization;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace Quartz.Features.KeyViewer.Layout;
internal static partial class KvQuickSetup {
    internal const string RecordKey = "quartzQuickSetup";
    internal const string StashKey = "quartzCountStash";
    internal const int NoStyle = int.MinValue;
    private const string TabsKey = "tabs";
    private const string StyleKey = "style";
    private const string PrintKey = "print";
    private const string ThemeKey = "theme";
    private const string OutlineKey = "outline";
    private const string GapKey = "gap";
    private const string CustomKey = "custom";
    private const string BaseKey = "base";
    private static JObject Record(KvDocument doc, bool create) {
        if(doc?.Root == null) return null;
        if(doc.Root[RecordKey] is JObject record) return record;
        if(!create) return null;
        record = [];
        doc.Root[RecordKey] = record;
        return record;
    }
    private static JObject TabRecord(KvDocument doc, string tab, bool create) {
        JObject record = Record(doc, create);
        if(record == null || string.IsNullOrEmpty(tab)) return null;
        if(record[TabsKey] is not JObject tabs) {
            if(!create) return null;
            record[TabsKey] = tabs = [];
        }
        if(tabs[tab] is JObject entry) return entry;
        if(!create) return null;
        entry = [];
        tabs[tab] = entry;
        return entry;
    }
    internal static string Fingerprint(KvDocument doc, string tab) {
        if(doc == null || !doc.HasTab(tab)) return "";
        StringBuilder sb = new();
        foreach(KvElement el in doc.AllElements(tab)) {
            JObject copy = (JObject)el.Container.DeepClone();
            copy.Remove("count");
            if(copy["position"] is JObject inner) inner.Remove("count");
            sb.Append(copy.ToString(Formatting.None)).Append('\n');
        }
        ulong hash = 14695981039346656037UL;
        foreach(char c in sb.ToString()) {
            hash ^= c;
            hash *= 1099511628211UL;
        }
        return hash.ToString("x16", CultureInfo.InvariantCulture);
    }
    internal static void Stamp(KvDocument doc, string tab, int style) {
        JObject entry = TabRecord(doc, tab, true);
        if(entry == null) return;
        if(style != NoStyle) entry[StyleKey] = style;
        entry[PrintKey] = Fingerprint(doc, tab);
    }
    internal static void RestampAfter(KvDocument doc, string tab, bool wasUntouched) {
        if(!wasUntouched) return;
        JObject entry = TabRecord(doc, tab, false);
        if(entry != null) entry[PrintKey] = Fingerprint(doc, tab);
    }
    internal static int StyleOf(KvDocument doc, string tab) {
        JObject entry = TabRecord(doc, tab, false);
        return entry != null && Untouched(doc, tab, entry, out int style) ? style : NoStyle;
    }
    internal static bool IsUntouched(KvDocument doc, string tab) {
        JObject entry = TabRecord(doc, tab, false);
        return entry != null && Untouched(doc, tab, entry, out _);
    }
    internal static bool IsCustomized(KvDocument doc, string tab) =>
        doc != null && doc.HasTab(tab) && doc.AllElements(tab).Count > 0 && !IsUntouched(doc, tab);
    private static bool Untouched(KvDocument doc, string tab, JObject entry, out int style) {
        style = NoStyle;
        string print = entry[PrintKey]?.ToString();
        if(string.IsNullOrEmpty(print) || print != Fingerprint(doc, tab)) return false;
        if(entry[StyleKey] is JValue { Type: JTokenType.Integer } s) style = s.ToObject<int>();
        return true;
    }
    internal static string Theme(KvDocument doc) => Record(doc, false)?[ThemeKey]?.ToString();
    internal static bool? Outline(KvDocument doc) =>
        Record(doc, false)?[OutlineKey] is JValue { Type: JTokenType.Boolean } v ? v.ToObject<bool>() : null;
    internal static float? Gap(KvDocument doc) =>
        Record(doc, false)?[GapKey] is JValue { Type: JTokenType.Integer or JTokenType.Float } v ? v.ToObject<float>() : null;
    internal static void RememberTheme(KvDocument doc, string id) {
        if(Record(doc, true) is JObject r) r[ThemeKey] = id;
    }
    internal static void RememberOutline(KvDocument doc, bool on) {
        if(Record(doc, true) is JObject r) r[OutlineKey] = on;
    }
    internal static void RememberGap(KvDocument doc, float gap) {
        if(Record(doc, true) is JObject r) r[GapKey] = Math.Round(gap, 2);
    }
    internal static KvQuickTheme CustomTheme(KvDocument doc) =>
        Record(doc, false)?[CustomKey] is JObject custom ? KvQuickTheme.Custom(f => custom[f]?.ToString()) : null;
    internal static KvQuickTheme ActiveTheme(KvDocument doc) {
        string id = Theme(doc);
        return id == KvQuickTheme.CustomId ? CustomTheme(doc) : KvQuickTheme.Find(id);
    }
    internal static string BaseColor(KvDocument doc) => Record(doc, false)?[BaseKey]?.ToString();
    internal static void RememberCustom(KvDocument doc, KvQuickTheme theme, string baseColor) {
        if(theme == null || Record(doc, true) is not JObject r) return;
        JObject custom = [];
        foreach(string f in KvQuickTheme.Fields) custom[f] = theme.Get(f);
        r[CustomKey] = custom;
        r[ThemeKey] = KvQuickTheme.CustomId;
        if(baseColor != null) r[BaseKey] = baseColor;
    }
    internal static int BoundKeyCount(KvDocument doc, string tab, Func<KvElement, bool> bound = null) {
        if(doc == null || !doc.HasTab(tab)) return 0;
        int n = 0;
        foreach(KvElement el in doc.BoundKeyElements(tab))
            if(bound == null || bound(el)) n++;
        return n;
    }
    internal static string AddLayoutTab(KvDocument doc, string name, Action<string> generate) {
        if(doc == null || doc.CustomTabCount >= KvDocument.MaxCustomTabs) return null;
        string tab = doc.NewTabId();
        doc.EnsureTab(tab, doc.UniqueTabName(name));
        generate(tab);
        doc.SelectedTab = tab;
        return tab;
    }
    internal static string PickLayout(KvDocument doc, string name, Action<string> generate) {
        if(doc == null) return null;
        string current = doc.SelectedTab;
        if(IsCustomized(doc, current)) return AddLayoutTab(doc, name, generate);
        generate(current);
        return current;
    }
    internal static int Stashed(KvDocument doc, string globalKey) {
        if(string.IsNullOrEmpty(globalKey) || doc?.Root?[StashKey] is not JObject stash) return 0;
        return stash[globalKey] is JValue { Type: JTokenType.Integer } v ? Math.Max(0, v.ToObject<int>()) : 0;
    }
    private static void Stash(KvDocument doc, string globalKey, int count) {
        if(count <= 0 || string.IsNullOrEmpty(globalKey) || doc?.Root == null) return;
        if(doc.Root[StashKey] is not JObject stash) doc.Root[StashKey] = stash = [];
        stash[globalKey] = Stashed(doc, globalKey) + count;
    }
    private static int Unstash(KvDocument doc, string globalKey) {
        int count = Stashed(doc, globalKey);
        if(count <= 0 || doc.Root[StashKey] is not JObject stash) return 0;
        stash.Remove(globalKey);
        if(stash.Count == 0) doc.Root.Remove(StashKey);
        return count;
    }
    internal static void CarryOver(KvDocument doc, IReadOnlyList<KvElement> before, IReadOnlyList<KvElement> after, bool byOrder) {
        List<KvElement> oldKeys = KvArrange.ReadingOrder(Keys(before));
        List<KvElement> newKeys = KvArrange.ReadingOrder(Keys(after));
        bool[] used = new bool[oldKeys.Count];
        if(byOrder) {
            int n = Math.Min(oldKeys.Count, newKeys.Count);
            for(int i = 0; i < n; i++) {
                KvElement from = oldKeys[i], to = newKeys[i];
                to.GlobalKey = from.GlobalKey;
                to.GhostKey = from.GhostKey;
                to.DisplayText = from.DisplayText;
                to.Count = from.Count;
                used[i] = true;
            }
        } else {
            foreach(KvElement to in newKeys) {
                to.Count = 0;
                for(int i = 0; i < oldKeys.Count; i++) {
                    if(used[i] || !string.Equals(oldKeys[i].GlobalKey, to.GlobalKey, StringComparison.Ordinal)) continue;
                    to.Count = oldKeys[i].Count;
                    used[i] = true;
                    break;
                }
            }
        }
        for(int i = 0; i < oldKeys.Count; i++)
            if(!used[i]) Stash(doc, oldKeys[i].GlobalKey, oldKeys[i].Count);
        foreach(KvElement to in newKeys)
            if(to.Count == 0) to.Count = Unstash(doc, to.GlobalKey);
    }
    private static List<KvElement> Keys(IReadOnlyList<KvElement> els) {
        List<KvElement> keys = [];
        if(els == null) return keys;
        foreach(KvElement el in els)
            if(el.Kind == KvElementKind.Key) keys.Add(el);
        return keys;
    }
    internal static List<KvElement> BindOrder(KvDocument doc, string tab, string footTab) {
        List<KvElement> order = [];
        if(doc == null) return order;
        if(doc.HasTab(tab)) order.AddRange(KvArrange.ReadingOrder(Visible(doc.Elements(tab, KvElementKind.Key))));
        if(doc.HasTab(footTab) && !string.Equals(footTab, tab, StringComparison.Ordinal))
            order.AddRange(KvArrange.ReadingOrder(Visible(doc.Elements(footTab, KvElementKind.Key))));
        return order;
    }
    private static List<KvElement> Visible(IReadOnlyList<KvElement> els) {
        List<KvElement> shown = [];
        foreach(KvElement el in els)
            if(!el.Hidden) shown.Add(el);
        return shown;
    }
}
