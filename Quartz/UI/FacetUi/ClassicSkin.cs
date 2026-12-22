#if !IL2CPP
using Facet;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
/// <summary>
/// Quartz's own design system on the new menu: the classic menu's palette (<see cref="UIColors"/>, read when worn, so it
/// follows the accent), its filled rounded rows, round dot switches and larger type. The layout is the new menu's.
/// </summary>
internal static class ClassicSkin {
    internal static Theme Wear(Theme t) {
        // The page sits darker than the sidebar and the title bar around it.
        t[Role.Panel] = UIColors.PanelBG; t[Role.TitleBar] = UIColors.TopBar; t[Role.Rail] = UIColors.MenuBG;
        t[Role.Row] = UIColors.ObjectBG; t[Role.RowHover] = UIColors.MenuHighlight; t[Role.RowAlt] = UIColors.MenuHighlight;
        t[Role.Line] = UIColors.Border; t[Role.PanelBorder] = UIColors.Border; t[Role.Off] = UIColors.ObjectInactive;
        t[Role.Text] = Color.white; t[Role.TextMuted] = UIColors.TextSecondary; t[Role.Danger] = Color.Lerp(UIColors.SoftRed, Color.white, 0.4f);   // 4.5:1 on a button
       
        // Facet has no role for the classic menu's button red. Only a canvas's snap guides wear Guide, and they read in it too.
        t[Role.Guide] = UIColors.ObjectButton;
        Shape(t);
        return t;
    }
    // A plain walk: the CI stubs cannot declare UQueryBuilder (stubs/README.md).
    internal static void Each(VisualElement e, Action<VisualElement> visit) {
        visit(e);
        for(int i = 0; i < e.childCount; i++) Each(e[i], visit);
    }
    /// <summary>Touches the classic skin needs on parts other assemblies build: a gap before a page header's switch,
    /// and a filled Hand/Foot strip in the key viewer editor so it reads as a tab rail.</summary>
    internal static void Polish(VisualElement page) {
        var sz = Theme.For(page).Sizes;
        Each(page, h => {
            if(h.name == "menu-header" && h.childCount > 1) h[h.childCount - 1].style.marginLeft = sz.Pad;
            // The shell starts its own headers where the rows' text does; these pages make theirs.
            if(h.name is "menu-header" or "FXRM_HEADER" or "SECTION_KEY_VIEWER") h.style.paddingLeft = sz.Line + sz.Pad;
        });
        Air(page, page, sz);
        // The sidebar's selected row is filled already, as the classic one is: no bar beside it. The rail is refilled before each page.
        if(page.panel != null && QuartzShell.Window?.Body is { } body)
            Each(body, e => { if(e.name == "indicator" && e.style.width.value.value == sz.Indicator) e.style.display = DisplayStyle.None; });
        // A card's title strip (title, rule, body) sits darker than its rows, as the classic section labels do over theirs.
        Each(page, e => {
            if(e.childCount == 3 && e[1].style.height.value.value == sz.Line && e[0].style.minHeight.value.value == sz.RowHeight) Dark(e[0], sz, true);
        });
        // A run of filled rows reads as one container: round its first row's top corners and its last row's bottom ones.
        // Rows are found by their fill and height, the two things the skin sets on every row.
        Theme t = Theme.For(page);
        Color fill = t[Role.Row];
        var runs = new Dictionary<VisualElement, List<VisualElement>>();
        Each(page, e => {
            if(e.parent == null || e.style.minHeight.value.value != sz.RowHeight) return;
            if(e.style.backgroundColor.keyword != StyleKeyword.Undefined || e.style.backgroundColor.value != fill) return;
            if(!runs.TryGetValue(e.parent, out var list)) runs[e.parent] = list = [];
            list.Add(e);
        });
        foreach(var list in runs.Values) {
            float r = sz.Radius;
            list[0].style.borderTopLeftRadius = list[0].style.borderTopRightRadius = r;
            list[^1].style.borderBottomLeftRadius = list[^1].style.borderBottomRightRadius = r;
        }
#if !QUARTZ_KEYVIEWER
        Each(page, e => { if(e is ScrollView sv) WindowEdge.Bare(sv); });
#endif
        VisualElement strip = page.Q("kle-strip");
        if(strip == null) return;
        Paint.Bg(strip, Role.Row);
        Ui.SetRadius(strip, sz.Radius);
        strip.style.paddingLeft = strip.style.paddingRight = sz.ControlPad;
        // Layouts' text over the first tab's, which the strip's padding moved right: its box reaches back only its border.
        if(page.Q("kle-layouts") is { } layouts) layouts.style.marginLeft = -sz.Line;
    }
    // The shell puts air over a headed card (SuiteChrome.Headings), but not over one without a heading, nor over a page's second
    // element: left alone, cards sit in uneven gaps. A card that starts a wrapper gives its air to the wrapper. Cards hold tiles,
    // which are drawn alike, so the walk stops at a card.
    private static void Air(VisualElement e, VisualElement page, Sizes sz) {
        if(!IsCard(e, sz)) {
            for(int i = 0; i < e.childCount; i++) Air(e[i], page, sz);
            return;
        }
        VisualElement top = e;
        while(top != page && top.parent != page && top.parent.IndexOf(top) == 0) top = top.parent;
        if(top == page || top.parent.style.flexDirection.value == FlexDirection.Row) return;
        int at = top.parent.IndexOf(top);
        if(at > 1 || (at == 1 && IsCard(top.parent[0], sz))) top.style.marginTop = 12f;
    }
    private static bool IsCard(VisualElement e, Sizes sz) =>
        e is not Button && e.childCount > 0 && e.style.marginBottom.value.value == sz.Gap && e.style.borderTopWidth.value == sz.Line;
    /// <summary>The body of a card that holds tiles, a search box or level cards, darker than they are so they still show.</summary>
    internal static void TileCard(VisualElement body, bool titled = true) {
        Sizes sz = Theme.For(body).Sizes;
        Dark(body, sz, false);
        if(!titled) Dark(body, sz, true);
    }
    // Rounded to fit inside the card's border at the end it fills.
    private static void Dark(VisualElement e, Sizes sz, bool top) {
        Paint.Bg(e, Role.Rail);
        float r = sz.Radius - sz.Line;
        if(top) e.style.borderTopLeftRadius = e.style.borderTopRightRadius = r;
        else e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
    }
    private static void Shape(Theme t) {
        var s = t.Sizes;
        s.Radius = 5f; s.Line = 2f;
        s.Pad = 18f; s.Gap = 6f;
        s.ControlPad = 6f; s.FieldPad = 6f;
        s.RowHeight = 44f; s.ListRowHeight = 30f; s.NavRowHeight = 36f; s.TitleBarHeight = 44f; s.ItemHeight = 44f;
        s.Title = 22f; s.Body = 16f; s.Small = 13f; s.Caps = 13f; s.CapsSpacing = 0.5f;
        // The classic toggle: a ring when off, a filled dot when on. A round track with no knob drawn.
        s.SwitchWidth = 16f; s.SwitchHeight = 16f; s.SwitchRadius = 8f; s.KnobRadius = 6f;
        s.Track = 4f; s.ThumbWidth = 10f; s.ThumbHeight = 10f;
        s.SliderWidth = 180f; s.NumberWidth = 80f; s.DropdownWidth = 160f;
        s.Indicator = 3f; s.Icon = 18f;
        s.RowPadY = 6f;
        s.TabGap = s.Gap + s.Pad;
        s.CanvasHandle = 10f; s.CanvasEdgeLong = 18f; s.CanvasEdgeShort = 8f; s.CanvasHit = 18f; s.CanvasOutline = 3f;
        s.DialogMinWidth = 280f; s.DialogMaxWidth = 420f;
        s.CardWidth = 168f;
        var k = t.Looks;
        k.Button = new Look { Bg = Role.RowHover, Text = Role.Text, Border = Role.Line, HoverBg = Role.Off, PressedBg = Role.Panel,
            SelectedBg = Role.Guide, SelectedText = Role.Text, FocusBorder = Role.Focus };
        k.DangerButton = new Look { Bg = Role.RowHover, Text = Role.Danger, Border = Role.Line, HoverBg = Role.Off, PressedBg = Role.Panel,
            SelectedBg = Role.Danger, SelectedText = Role.AccentText, FocusBorder = Role.Focus };
        k.FlatButton = new Look { Text = Role.Text, FocusBorder = Role.Focus };
        k.AccentButton = new Look { Bg = Role.Guide, Text = Role.Text, HoverBg = Role.Accent, HoverText = Role.Panel, FocusBorder = Role.Focus };
        // Rows carry the fill (a fold's rows sit in no card); Polish rounds each run of rows' outer corners.
        k.Row = new Look { Bg = Role.Row, HoverBg = Role.RowHover };
        // The selected page: filled, its name white among muted ones, as the classic sidebar draws it.
        k.RailItem = new Look { Text = Role.TextMuted, HoverBg = Role.Row, HoverText = Role.Text, SelectedBg = Role.Row, SelectedText = Role.Text };
        // The shortcut fields' box: on a row of the row's own colour a field would read as plain text.
        k.Field = new Look { Bg = Role.RowHover, Text = Role.Text, Border = Role.Line, HoverBg = Role.Off, FocusBorder = Role.Focus };
        k.Ring = new Look { FocusBorder = Role.Focus };
        k.Chrome = new Look { Bg = Role.TitleBar };
        k.Card = new Look { Bg = Role.Panel, Border = Role.PanelBorder };
        k.Group = new Look { Bg = Role.Row, Border = Role.Line };   // its rows' fill, so rows without their own (colours, folds) match
        k.Stage = new Look { Bg = Role.Rail, Border = Role.Line };
        k.Switch = new Look { Border = Role.Off, SelectedBg = Role.Accent, SelectedBorder = Role.Accent, FocusBorder = Role.Focus };
        k.Knob = new Look();
        k.Track = new Look { Bg = Role.Panel };   // dark, so the red fill stands out on it
        k.Fill = new Look { Bg = Role.Guide };
        k.Thumb = new Look { Bg = Role.Accent };
        k.Tab = new Look { Text = Role.TextMuted, HoverText = Role.Text, SelectedText = Role.Text, FocusBorder = Role.Focus };
        k.Indicator = new Look { SelectedBg = Role.Accent };
        k.Tile = new Look { Bg = Role.Row, Text = Role.TextMuted, HoverBg = Role.RowHover, SelectedBg = Role.Guide, SelectedText = Role.Text,
            FocusBorder = Role.Focus };
        k.Link = new Look { Text = Role.Accent, HoverText = Role.Text, FocusBorder = Role.Focus };
        k.Rule = new Look { Bg = Role.Line };
        k.Caps = new Look { Text = Role.TextMuted };
    }
}
#endif
