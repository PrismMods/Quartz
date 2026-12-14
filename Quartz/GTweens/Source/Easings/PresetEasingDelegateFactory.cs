#nullable enable
﻿namespace GTweens.Easings;
public static class PresetEasingDelegateFactory {
    const float C1 = 1.70158f;
    const float C2 = C1 * 1.525f;
    const float C3 = C1 + 1;
    const float C4 = 2 * (float)Math.PI / 3;
    const float C5 = 2 * (float)Math.PI / 4.5f;
    const float N1 = 7.5625f;
    const float D1 = 2.75f;
    static readonly EasingDelegate[] Table = [
        Linear,
        InSine,
        OutSine,
        InOutSine,
        InQuad,
        OutQuad,
        InOutQuad,
        InCubic,
        OutCubic,
        InOutCubic,
        InQuart,
        OutQuart,
        InOutQuart,
        InQuint,
        OutQuint,
        InOutQuint,
        InExpo,
        OutExpo,
        InOutExpo,
        InCirc,
        OutCirc,
        InOutCirc,
        InBack,
        OutBack,
        InOutBack,
        InElastic,
        OutElastic,
        InOutElastic,
        InBounce,
        OutBounce,
        InOutBounce,
    ];
    public static EasingDelegate GetEaseDelegate(Easing easing) {
        uint index = (uint)easing;
        return index < (uint)Table.Length ? Table[index] : Linear;
    }
    static float Linear(float a, float b, float t) => Lerp(a, b, t);
    static float InSine(float a, float b, float t) => Lerp(a, b, 1 - (float)Math.Cos(t * (float)Math.PI / 2f));
    static float OutSine(float a, float b, float t) => Lerp(a, b, (float)Math.Sin(t * (float)Math.PI / 2f));
    static float InOutSine(float a, float b, float t) => Lerp(a, b, -((float)Math.Cos(t * (float)Math.PI) - 1) / 2f);
    static float InQuad(float a, float b, float t) => Lerp(a, b, t * t);
    static float OutQuad(float a, float b, float t) {
        float u = 1f - t;
        return Lerp(a, b, 1f - (u * u));
    }
    static float InOutQuad(float a, float b, float t) {
        if(t < 0.5f) return Lerp(a, b, 2f * t * t);
        float u = (-2f * t) + 2f;
        return Lerp(a, b, 1f - ((u * u) * 0.5f));
    }
    static float InCubic(float a, float b, float t) => Lerp(a, b, t * t * t);
    static float OutCubic(float a, float b, float t) {
        float u = 1f - t;
        return Lerp(a, b, 1f - (u * u * u));
    }
    static float InOutCubic(float a, float b, float t) {
        if(t < 0.5f) return Lerp(a, b, 4f * t * t * t);
        float u = (-2f * t) + 2f;
        return Lerp(a, b, 1f - ((u * u * u) * 0.5f));
    }
    static float InQuart(float a, float b, float t) {
        float t2 = t * t;
        return Lerp(a, b, t2 * t2);
    }
    static float OutQuart(float a, float b, float t) {
        float u = 1f - t;
        float u2 = u * u;
        return Lerp(a, b, 1f - (u2 * u2));
    }
    static float InOutQuart(float a, float b, float t) {
        if(t < 0.5f) {
            float t2 = t * t;
            return Lerp(a, b, 8f * t2 * t2);
        }
        float u = (-2f * t) + 2f;
        float u2 = u * u;
        return Lerp(a, b, 1f - ((u2 * u2) * 0.5f));
    }
    static float InQuint(float a, float b, float t) {
        float t2 = t * t;
        return Lerp(a, b, t2 * t2 * t);
    }
    static float OutQuint(float a, float b, float t) {
        float u = 1f - t;
        float u2 = u * u;
        return Lerp(a, b, 1f - (u2 * u2 * u));
    }
    static float InOutQuint(float a, float b, float t) {
        if(t < 0.5f) {
            float t2 = t * t;
            return Lerp(a, b, 16f * t2 * t2 * t);
        }
        float u = (-2f * t) + 2f;
        float u2 = u * u;
        return Lerp(a, b, 1f - ((u2 * u2 * u) * 0.5f));
    }
    static float InExpo(float a, float b, float t) => Lerp(a, b, t == 0 ? 0 : (float)Math.Pow(2, (10 * t) - 10));
    static float OutExpo(float a, float b, float t) => Lerp(a, b, t == 1 ? 1 : 1 - (float)Math.Pow(2, -10 * t));
    static float InOutExpo(float a, float b, float t) => Lerp(a, b, t == 0 ? 0 : t == 1 ? 1 : t < 0.5f ? (float)Math.Pow(2, (20 * t) - 10) / 2 : (2 - (float)Math.Pow(2, (-20 * t) + 10)) / 2);
    static float InCirc(float a, float b, float t) => Lerp(a, b, 1f - (float)Math.Sqrt(1f - (t * t)));
    static float OutCirc(float a, float b, float t) {
        float u = t - 1f;
        return Lerp(a, b, (float)Math.Sqrt(1f - (u * u)));
    }
    static float InOutCirc(float a, float b, float t) {
        if(t < 0.5f) {
            float u = 2f * t;
            return Lerp(a, b, (1f - (float)Math.Sqrt(1f - (u * u))) * 0.5f);
        }
        float v = (-2f * t) + 2f;
        return Lerp(a, b, ((float)Math.Sqrt(1f - (v * v)) + 1f) * 0.5f);
    }
    static float InBack(float a, float b, float t) => Lerp(a, b, (C3 * t * t * t) - (C1 * t * t));
    static float OutBack(float a, float b, float t) {
        float u = t - 1f;
        float u2 = u * u;
        return Lerp(a, b, 1f + (C3 * u2 * u) + (C1 * u2));
    }
    static float InOutBack(float a, float b, float t) {
        if(t < 0.5f) {
            float u = 2f * t;
            return Lerp(a, b, (u * u) * (((C2 + 1f) * u) - C2) * 0.5f);
        }
        float v = (2f * t) - 2f;
        return Lerp(a, b, (((v * v) * (((C2 + 1f) * v) + C2)) + 2f) * 0.5f);
    }
    static float InElastic(float a, float b, float t) => Lerp(a, b, t == 0 ? 0 : t == 1 ? 1 : -(float)Math.Pow(2, (10 * t) - 10) * (float)Math.Sin(((t * 10) - 10.75f) * C4));
    static float OutElastic(float a, float b, float t) => Lerp(a, b, t == 0 ? 0 : t == 1 ? 1 : ((float)Math.Pow(2, -10 * t) * (float)Math.Sin(((t * 10) - 0.75f) * C4)) + 1);
    static float InOutElastic(float a, float b, float t) => Lerp(a, b, t == 0 ? 0 : t == 1 ? 1 : t < 0.5f ? -((float)Math.Pow(2, (20 * t) - 10) * (float)Math.Sin(((20 * t) - 11.125f) * C5)) / 2 : (float)Math.Pow(2, (-20 * t) + 10) * (float)Math.Sin(((20 * t) - 11.125f) * C5) / +1);
    static float InBounce(float a, float b, float t) => Lerp(a, b, 1 - RawOutBounce(1 - t));
    static float OutBounce(float a, float b, float t) => Lerp(a, b, RawOutBounce(t));
    static float InOutBounce(float a, float b, float t) => Lerp(a, b, t < 0.5f ? (1 - RawOutBounce(1 - (2 * t))) / 2 : (1 + RawOutBounce((2 * t) - 1)) / 2);
    static float RawOutBounce(float t) {
        if(t < 1 / D1) return N1 * t * t;
        if(t < 2 / D1) return (N1 * (t -= 1.5f / D1) * t) + 0.75f;
        if(t < 2.5f / D1) return (N1 * (t -= 2.25f / D1) * t) + 0.9375f;
        return (N1 * (t -= 2.625f / D1) * t) + 0.984375f;
    }
    static float Lerp(float a, float b, float t) => a + ((b - a) * t);
}
