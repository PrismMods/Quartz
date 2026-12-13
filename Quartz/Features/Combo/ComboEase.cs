using UnityEngine;
namespace Quartz.Features.Combo;
internal static class ComboEase {
    private static readonly string[] Kinds = ["Sine", "Quad", "Cubic", "Quart", "Quint", "Expo", "Circ", "Back", "Elastic", "Bounce"];
    internal static readonly string[] Names = BuildNames();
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
    internal static float Evaluate(string name, float t) {
        t = Mathf.Clamp01(t);
        int index = System.Array.IndexOf(Names, name);
        if(index <= 0) return t;
        string kind = Kinds[(index - 1) / 3];
        return ((index - 1) % 3) switch {
            0 => In(kind, t),
            1 => 1f - In(kind, 1f - t),
            _ => t < 0.5f ? In(kind, t * 2f) * 0.5f : 1f - In(kind, 2f - t * 2f) * 0.5f,
        };
    }
    private static float In(string kind, float t) {
        const float back = 1.70158f;
        switch(kind) {
            case "Sine": return 1f - Mathf.Cos(t * Mathf.PI * 0.5f);
            case "Quad": return t * t;
            case "Cubic": return t * t * t;
            case "Quart": return t * t * t * t;
            case "Quint": return t * t * t * t * t;
            case "Expo": return t <= 0f ? 0f : Mathf.Pow(2f, 10f * t - 10f);
            case "Circ": return 1f - Mathf.Sqrt(1f - t * t);
            case "Back": return (back + 1f) * t * t * t - back * t * t;
            case "Elastic":
                return t <= 0f ? 0f : t >= 1f ? 1f
                    : -Mathf.Pow(2f, 10f * t - 10f) * Mathf.Sin((10f * t - 10.75f) * (2f * Mathf.PI / 3f));
            case "Bounce": return 1f - BounceOut(1f - t);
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
