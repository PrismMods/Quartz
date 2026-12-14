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
