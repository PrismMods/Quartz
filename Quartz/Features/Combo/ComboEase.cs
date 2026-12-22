using System;
using System.Collections.Generic;
namespace Quartz.Features.Combo;
internal static class ComboEase {
    private static readonly string[] Kinds = ["Sine", "Quad", "Cubic", "Quart", "Quint", "Expo", "Circ", "Back", "Elastic", "Bounce"];
    internal static readonly string[] Names = BuildNames();
    private static readonly Dictionary<string, int> NameIndex = BuildIndex();
    private static string[] BuildNames() {
        string[] names = new string[1 + Kinds.Length * 3];
        names[0] = "Linear";
        for(int i = 0; i < Kinds.Length; i++) {
            names[1 + i * 3] = "In" + Kinds[i];
            names[2 + i * 3] = "Out" + Kinds[i];
            names[3 + i * 3] = "InOut" + Kinds[i];
        }
        return names;
    }
    private static Dictionary<string, int> BuildIndex() {
        Dictionary<string, int> map = new(Names.Length, StringComparer.Ordinal);
        for(int i = 0; i < Names.Length; i++) map[Names[i]] = i;
        return map;
    }
    internal static int Resolve(string name) =>
        name != null && NameIndex.TryGetValue(name, out int index) ? index : 0;
    internal static float Evaluate(string name, float t) => Evaluate(Resolve(name), t);
    internal static float Evaluate(int index, float t) {
        if(t < 0f) t = 0f;
        else if(t > 1f) t = 1f;
        if(index <= 0 || index >= Names.Length) return t;
        int kind = (index - 1) / 3;
        return ((index - 1) % 3) switch {
            0 => In(kind, t),
            1 => 1f - In(kind, 1f - t),
            _ => t < 0.5f ? In(kind, t * 2f) * 0.5f : 1f - In(kind, 2f - t * 2f) * 0.5f,
        };
    }
    private static float In(int kind, float t) {
        const float back = 1.70158f;
        switch(kind) {
            case 0: return 1f - MathF.Cos(t * MathF.PI * 0.5f);
            case 1: return t * t;
            case 2: return t * t * t;
            case 3: return t * t * t * t;
            case 4: return t * t * t * t * t;
            case 5: return t <= 0f ? 0f : MathF.Pow(2f, 10f * t - 10f);
            case 6: return 1f - MathF.Sqrt(1f - t * t);
            case 7: return (back + 1f) * t * t * t - back * t * t;
            case 8:
                return t <= 0f ? 0f : t >= 1f ? 1f
                    : -MathF.Pow(2f, 10f * t - 10f) * MathF.Sin((10f * t - 10.75f) * (2f * MathF.PI / 3f));
            case 9: return 1f - BounceOut(1f - t);
            default: return t;
        }
    }
    private static float BounceOut(float t) {
        const float n = 7.5625f, d = 2.75f;
        if(t < 1f / d) return n * t * t;
        if(t < 2f / d) return n * (t -= 1.5f / d) * t + 0.75f;
        if(t < 2.5f / d) return n * (t -= 2.25f / d) * t + 0.9375f;
        return n * (t -= 2.625f / d) * t + 0.984375f;
    }
}
