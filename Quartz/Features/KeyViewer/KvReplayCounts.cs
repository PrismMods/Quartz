#nullable enable
using System.Globalization;

namespace Quartz.Features.KeyViewer;

// The same key can have several counters, each with its own saved starting value.
// Store only the key and ordinal, never a player's labels, images or CSS.
internal sealed class KvReplayCounts {
    // Even 1,024 signed int keys, ordinals and counts fit comfortably under ReplayApi's 64 KiB.
    internal const int MaxSavedBoxes = 1024;
    private readonly Dictionary<int, int> presses = new();
    private readonly HashSet<int> held = new();
    private Dictionary<string, int>? start;

    internal static string NextId(Dictionary<int, int> seen, int key) {
        seen.TryGetValue(key, out int ordinal);
        seen[key] = ordinal + 1;
        string id = key.ToString(CultureInfo.InvariantCulture);
        return ordinal == 0 ? id : id + "." + ordinal.ToString(CultureInfo.InvariantCulture);
    }

    internal void Reset(Dictionary<string, int>? counts) {
        start = counts;
        held.Clear();
        presses.Clear();
    }

    internal void Edge(int key, bool down) {
        if(!down) {
            held.Remove(key);
            return;
        }
        if(!held.Add(key)) return;
        presses.TryGetValue(key, out int previous);
        presses[key] = Add(previous, 1);
    }

    internal void SetHeld(int key, bool down) {
        if(down) held.Add(key);
        else held.Remove(key);
    }

    internal bool IsHeld(int key) => held.Contains(key);

    // ReplayApi reports a total per (Unity key, native key). Several Windows
    // codes can land on the same box, e.g. keypad 5 with Num Lock on and off.
    internal void Restore(int key, int count) {
        presses.TryGetValue(key, out int previous);
        presses[key] = Add(previous, Math.Max(0, count));
    }

    internal int Count(int key, string id) {
        int initial = 0;
        start?.TryGetValue(id, out initial);
        presses.TryGetValue(key, out int extra);
        return Add(Math.Max(0, initial), extra);
    }

    internal static int Add(int count, int extra) => (int)Math.Min(int.MaxValue, (long)count + extra);
}
