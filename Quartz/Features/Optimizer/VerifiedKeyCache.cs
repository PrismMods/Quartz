using System;
using System.Collections.Generic;
namespace Quartz.Features.Optimizer;
public sealed class VerifiedKeyCache {
    private readonly HashSet<string> keys = new(StringComparer.Ordinal);
    public int Count => keys.Count;
    public bool Contains(string key) => !string.IsNullOrEmpty(key) && keys.Contains(key);
    public void Mark(string key) {
        if(!string.IsNullOrEmpty(key)) keys.Add(key);
    }
    public void Clear() => keys.Clear();
}
