namespace Quartz.UI.Tour;
public interface ITourEntry {
    string Id { get; }
    int Order { get; }
    bool AutoOnVisit { get; }
}
public sealed class TourRegistry<T> where T : class, ITourEntry {
    private readonly List<T> entries = [];
    public void Register(T entry) {
        if(entry == null || string.IsNullOrEmpty(entry.Id)) throw new ArgumentException("a tour needs an Id");
        int at = entries.FindIndex(e => e.Id == entry.Id);
        if(at >= 0) entries[at] = entry;
        else entries.Add(entry);
    }
    public T Get(string id) => id == null ? null : entries.Find(e => e.Id == id);
    public T AutoFor(string pageKey) => Get(pageKey) is { AutoOnVisit: true } entry ? entry : null;
    public IReadOnlyList<T> Ordered() => [.. entries.OrderBy(static e => e.Order)];
}
