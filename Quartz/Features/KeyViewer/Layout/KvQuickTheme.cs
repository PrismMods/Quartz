using System.Globalization;
using UnityEngine;
namespace Quartz.Features.KeyViewer.Layout;
internal sealed class KvQuickTheme(
    string id, string name,
    string bg, string bgPressed, string border, string borderPressed,
    string font, string fontPressed, string note, string note2
) {
    internal string Id { get; } = id;
    internal string Name { get; } = name;
    internal string Bg { get; } = bg;
    internal string BgPressed { get; } = bgPressed;
    internal string Border { get; } = border;
    internal string BorderPressed { get; } = borderPressed;
    internal string Font { get; } = font;
    internal string FontPressed { get; } = fontPressed;
    internal string Note { get; } = note;
    internal string Note2 { get; } = note2;
    internal const string QuartzId = "quartz";
    internal const string CustomId = "custom";
    internal static readonly string[] Fields = ["bg", "bgPressed", "border", "borderPressed", "font", "fontPressed", "note", "note2"];
    internal string Get(string field) => field switch {
        "bg" => Bg,
        "bgPressed" => BgPressed,
        "border" => Border,
        "borderPressed" => BorderPressed,
        "font" => Font,
        "fontPressed" => FontPressed,
        "note" => Note,
        "note2" => Note2,
        _ => null,
    };
    internal static KvQuickTheme Custom(Func<string, string> pick) {
        string[] v = new string[Fields.Length];
        for(int i = 0; i < v.Length; i++) v[i] = pick(Fields[i]) ?? All[0].Get(Fields[i]);
        return new(CustomId, "Custom", v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7]);
    }
    internal KvQuickTheme With(string field, string value) =>
        Custom(f => string.Equals(f, field, StringComparison.Ordinal) ? value : Get(f));
    internal static KvQuickTheme FromBase(Color c) {
        string white = "rgba(255, 255, 255, 1)";
        return new(CustomId, "Custom",
            Rgba(c, 0.196f), white, Rgba(c, 1f), white,
            white, "rgba(0, 0, 0, 1)", Hex(c), "#FFFFFF");
    }
    private static int Byte(float v) => (int)Math.Round(Math.Max(0f, Math.Min(1f, v)) * 255f);
    internal static string Rgba(Color c, float alpha) => string.Format(
        CultureInfo.InvariantCulture, "rgba({0}, {1}, {2}, {3})",
        Byte(c.r), Byte(c.g), Byte(c.b), Math.Round(Math.Max(0f, Math.Min(1f, alpha)), 3));
    internal static string Rgba(Color c) => Rgba(c, c.a);
    internal static string Hex(Color c) => string.Format(
        CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", Byte(c.r), Byte(c.g), Byte(c.b));
    internal static readonly KvQuickTheme[] All = [
        new(QuartzId, "Quartz",
            "rgba(255, 60, 60, 0.196)", "rgba(255, 255, 255, 1)", "rgba(255, 0, 0, 1)", "rgba(255, 255, 255, 1)",
            "rgba(255, 255, 255, 1)", "rgba(0, 0, 0, 1)", "#FF0000", "#FFFFFF"),
        new("purple", "Purple",
            "rgba(143, 60, 255, 0.196)", "rgba(255, 255, 255, 1)", "rgba(141, 62, 255, 1)", "rgba(255, 255, 255, 1)",
            "rgba(255, 255, 255, 1)", "rgba(0, 0, 0, 1)", "#8320DB", "#FFFFFF"),
        new("ocean", "Ocean",
            "rgba(40, 140, 255, 0.2)", "rgba(220, 240, 255, 1)", "rgba(60, 160, 255, 1)", "rgba(220, 240, 255, 1)",
            "rgba(255, 255, 255, 1)", "rgba(10, 30, 60, 1)", "#3CA0FF", "#BEE3FF"),
        new("mint", "Mint",
            "rgba(40, 210, 150, 0.2)", "rgba(225, 255, 240, 1)", "rgba(50, 220, 160, 1)", "rgba(225, 255, 240, 1)",
            "rgba(255, 255, 255, 1)", "rgba(10, 50, 35, 1)", "#32DCA0", "#C8FFE8"),
        new("dark", "Dark",
            "rgba(46, 46, 47, 0.9)", "rgba(121, 121, 121, 0.9)", "rgba(113, 113, 113, 0.9)", "rgba(255, 255, 255, 0.9)",
            "rgba(121, 121, 121, 0.9)", "rgba(255, 255, 255, 1)", "#FFFFFF", "#9A9A9A"),
        new("light", "Light",
            "rgba(255, 255, 255, 0.85)", "rgba(40, 40, 40, 1)", "rgba(200, 200, 200, 1)", "rgba(40, 40, 40, 1)",
            "rgba(40, 40, 40, 1)", "rgba(255, 255, 255, 1)", "#FFFFFF", "#D0D0D0"),
    ];
    internal static KvQuickTheme Find(string id) {
        foreach(KvQuickTheme theme in All)
            if(string.Equals(theme.Id, id, StringComparison.Ordinal)) return theme;
        return null;
    }
}
