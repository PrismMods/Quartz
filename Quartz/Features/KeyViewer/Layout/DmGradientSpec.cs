using Newtonsoft.Json.Linq;

namespace Quartz.Features.KeyViewer.Layout;

internal readonly struct DmGradientStop {
    internal string Color { get; }
    internal float Position { get; }

    internal DmGradientStop(string color, float position) {
        Color = color;
        Position = position;
    }
}

// DM Note v2 gradient, free of Unity types so validation and rendering share one parser.
internal sealed class DmGradientSpec {
    internal const int MinStops = 2;
    internal const int MaxStops = 8;
    internal float Angle { get; }
    internal DmGradientStop[] Stops { get; }

    private DmGradientSpec(float angle, DmGradientStop[] stops) {
        Angle = angle;
        Stops = stops;
    }

    internal static DmGradientSpec Create(float angle, params DmGradientStop[] stops) {
        if(stops == null || stops.Length < MinStops)
            throw new ArgumentException($"A gradient needs at least {MinStops} stops.", nameof(stops));
        float normalizedAngle = NormalizeAngle(angle);
        int count = Math.Min(stops.Length, MaxStops);
        List<(DmGradientStop stop, int order)> ordered = new(count);
        for(int i = 0; i < count; i++) {
            string color = stops[i].Color;
            float position = stops[i].Position;
            if(string.IsNullOrWhiteSpace(color) || !float.IsFinite(position))
                throw new ArgumentException("Gradient stop color and position must be valid.", nameof(stops));
            ordered.Add((new DmGradientStop(color.Trim(), Math.Clamp(position, 0f, 1f)), i));
        }
        ordered.Sort((a, b) => {
            int byPosition = a.stop.Position.CompareTo(b.stop.Position);
            return byPosition != 0 ? byPosition : a.order.CompareTo(b.order);
        });
        return new DmGradientSpec(normalizedAngle, [.. ordered.Select(p => p.stop)]);
    }

    internal DmGradientSpec WithAngle(float angle) =>
        new(NormalizeAngle(angle), [.. Stops]);

    internal DmGradientSpec WithStopColor(int index, string color) {
        if(index < 0 || index >= Stops.Length || string.IsNullOrWhiteSpace(color)) return this;
        DmGradientStop[] next = [.. Stops];
        next[index] = new DmGradientStop(color.Trim(), next[index].Position);
        return new DmGradientSpec(Angle, next);
    }

    internal JObject ToJObject() {
        JArray rawStops = [];
        for(int i = 0; i < Stops.Length; i++) {
            rawStops.Add(new JObject {
                ["color"] = Stops[i].Color,
                ["pos"] = (float)Math.Round(Stops[i].Position, 4),
            });
        }
        return new JObject {
            ["angle"] = (float)Math.Round(Angle, 2),
            ["stops"] = rawStops,
        };
    }

    internal static float NormalizeAngle(float angle) {
        if(!float.IsFinite(angle)) return 90f;
        angle %= 360f;
        if(angle < 0f) angle += 360f;
        return angle;
    }

    internal static bool TryParse(JToken token, out DmGradientSpec gradient) {
        gradient = null;
        if(token is not JObject obj || obj["stops"] is not JArray rawStops
            || rawStops.Count < MinStops) return false;
        float angle = Number(obj["angle"], 90f);
        if(!float.IsFinite(angle)) return false;
        angle = NormalizeAngle(angle);
        List<(DmGradientStop stop, int order)> parsed = [];
        int count = Math.Min(rawStops.Count, MaxStops);
        for(int i = 0; i < count; i++) {
            if(rawStops[i] is not JObject raw) return false;
            string color = raw["color"]?.Type == JTokenType.String ? raw["color"]?.ToString() : null;
            float position = Number(raw["pos"], float.NaN);
            if(string.IsNullOrWhiteSpace(color) || !float.IsFinite(position)) return false;
            parsed.Add((new DmGradientStop(color, Math.Clamp(position, 0f, 1f)), i));
        }
        parsed.Sort((a, b) => {
            int byPosition = a.stop.Position.CompareTo(b.stop.Position);
            return byPosition != 0 ? byPosition : a.order.CompareTo(b.order);
        });
        gradient = new DmGradientSpec(angle, [.. parsed.Select(p => p.stop)]);
        return true;
    }

    private static float Number(JToken token, float fallback) {
        if(token == null || token.Type == JTokenType.Null) return fallback;
        try { return token.ToObject<float>(); }
        catch(Exception e) { Quartz.Core.Diag.Ignore(e); return fallback; }
    }
}
