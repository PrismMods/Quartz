using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
namespace Quartz.Features.Optimizer;
public sealed class DecorationEventIndex<TKey, TItem> where TKey : class where TItem : class {
    private readonly Dictionary<TKey, int> indexByKey = new(ReferenceEqualityComparer.Instance);
    private bool clean;
    private int builtCount;
    public void Invalidate() => clean = false;
    public void Clear() {
        indexByKey.Clear();
        clean = false;
        builtCount = 0;
    }
    public int FindIndex(IList<TItem> items, TKey key, Func<TItem, TKey> keyOf) {
        if(items == null || key == null) return -1;
        int count = items.Count;
        if(count == 0) return -1;
        if(indexByKey.TryGetValue(key, out int idx)) {
            if((uint)idx < (uint)count) {
                TItem hit = items[idx];
                if(hit != null && ReferenceEquals(keyOf(hit), key)) return idx;
            }
            Rebuild(items, keyOf);
            return LookupVerified(items, key, keyOf, count);
        }
        if(clean && builtCount == count) return -1;
        Rebuild(items, keyOf);
        return LookupVerified(items, key, keyOf, count);
    }
    public TItem Find(IList<TItem> items, TKey key, Func<TItem, TKey> keyOf) {
        int idx = FindIndex(items, key, keyOf);
        return idx >= 0 ? items[idx] : null;
    }
    private int LookupVerified(IList<TItem> items, TKey key, Func<TItem, TKey> keyOf, int count) {
        if(indexByKey.TryGetValue(key, out int idx) && (uint)idx < (uint)count) {
            TItem hit = items[idx];
            if(hit != null && ReferenceEquals(keyOf(hit), key)) return idx;
        }
        return -1;
    }
    private void Rebuild(IList<TItem> items, Func<TItem, TKey> keyOf) {
        indexByKey.Clear();
        int count = items.Count;
        for(int i = 0; i < count; i++) {
            TItem item = items[i];
            if(item == null) continue;
            TKey k = keyOf(item);
            if(k != null && !indexByKey.ContainsKey(k)) indexByKey[k] = i;
        }
        builtCount = count;
        clean = true;
    }
    private sealed class ReferenceEqualityComparer : IEqualityComparer<TKey> {
        public static readonly ReferenceEqualityComparer Instance = new();
        public bool Equals(TKey x, TKey y) => ReferenceEquals(x, y);
        public int GetHashCode(TKey obj) => RuntimeHelpers.GetHashCode(obj);
    }
}
