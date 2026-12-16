using System.Reflection;
using Newtonsoft.Json.Linq;
using Quartz.Core;
using Quartz.IO;
using Quartz.IO.Interface;
namespace Quartz.Features.Overlay;
public sealed class PositionSource {
    public string Id;
    public Func<string> Name;
    public Func<object> Target;
    public string[] Fields;
    public Action Applied;
    internal JObject Capture() {
        object target = Target?.Invoke();
        if(target == null) return null;
        JObject values = new();
        foreach(string name in Fields) {
            FieldInfo field = target.GetType().GetField(name);
            if(field != null) values[name] = JToken.FromObject(field.GetValue(target));
        }
        return values;
    }
    internal bool Restore(JObject values) {
        object target = Target?.Invoke();
        if(target == null || values == null) return false;
        foreach(string name in Fields) {
            FieldInfo field = target.GetType().GetField(name);
            if(field == null || values[name] is not JToken token) continue;
            try {
                field.SetValue(target, token.ToObject(field.FieldType));
            } catch(Exception e) {
                Diag.Ignore(e);
            }
        }
        Applied?.Invoke();
        return true;
    }
}
public sealed class SavedPosition {
    public string Name = "";
    public string Scope = "";
    public JObject Values = new();
}
public sealed class SavedPositionsSettings : ISettingsFile {
    public List<SavedPosition> Slots = [];
    public JToken Serialize() {
        JArray slots = new();
        foreach(SavedPosition s in Slots)
            slots.Add(new JObject { [nameof(s.Name)] = s.Name, [nameof(s.Scope)] = s.Scope, [nameof(s.Values)] = s.Values });
        return new JObject { [nameof(Slots)] = slots };
    }
    public void Deserialize(JToken token) {
        Slots.Clear();
        if(token?[nameof(Slots)] is not JArray slots) return;
        foreach(JToken s in slots) {
            if(s is not JObject o) continue;
            Slots.Add(new SavedPosition {
                Name = IOUtils.Read(o, nameof(SavedPosition.Name), ""),
                Scope = IOUtils.Read(o, nameof(SavedPosition.Scope), ""),
                Values = o[nameof(SavedPosition.Values)] as JObject ?? new JObject(),
            });
        }
    }
}
public static class SavedPositions {
    public const string All = "";
    private static readonly List<Func<IEnumerable<PositionSource>>> providers = [];
    private static SettingsFile<SavedPositionsSettings> confMgr;
    private static List<SavedPosition> Slots => (confMgr ??= SettingsFile<SavedPositionsSettings>.Loaded("SavedPositions.json")).Data.Slots;
    public static void Register(PositionSource source) => providers.Add(() => [source]);
    public static void Register(Func<IEnumerable<PositionSource>> provider) => providers.Add(provider);
    private static IEnumerable<PositionSource> Sources(string scope) {
        foreach(Func<IEnumerable<PositionSource>> provider in providers) {
            IEnumerable<PositionSource> sources;
            try {
                sources = provider() ?? [];
            } catch(Exception e) {
                Diag.Ignore(e);
                continue;
            }
            foreach(PositionSource s in sources)
                if(s != null && (scope == All || s.Id == scope)) yield return s;
        }
    }
    public static List<PositionSource> Overlays() => [.. Sources(All)];
    public static List<SavedPosition> For(string scope) => Slots.FindAll(s => s.Scope == scope);
    public static SavedPosition Save(string name, string scope) {
        SavedPosition slot = new() { Scope = scope };
        foreach(PositionSource s in Sources(scope))
            if(s.Capture() is JObject values) slot.Values[s.Id] = values;
        if(string.IsNullOrWhiteSpace(name))
            name = string.Format(MainCore.Tr.Get("SAVEDPOS_DEFAULT", "Position {0}"), For(scope).Count + 1);
        slot.Name = name.Trim();
        Slots.Add(slot);
        Commit();
        return slot;
    }
    public static void Load(SavedPosition slot) {
        foreach(PositionSource s in Sources(slot.Scope))
            s.Restore(slot.Values[s.Id] as JObject);
    }
    public static void Rename(SavedPosition slot, string name) {
        if(string.IsNullOrWhiteSpace(name)) return;
        slot.Name = name.Trim();
        Commit();
    }
    public static void Delete(SavedPosition slot) {
        Slots.Remove(slot);
        Commit();
    }
    private static void Commit() => confMgr?.RequestSave();
}
