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
        t[Role.Text] = Color.white; t[Role.TextMuted] = UIColors.TextSecondary; t[Role.Danger] = UIColors.SoftRed;
        // Facet has no role for the classic menu's button red. Only a canvas's snap guides wear Guide, and they read in it too.
        t[Role.Guide] = UIColors.ObjectButton;
        Shape(t);
        return t;
    }
    private static VisualElement foot, feedback, bar;
    private static VisualElement[] words;
    private static bool folded;

    /// <summary>The window's own parts, once per window: the title bar's contents in its middle, and out of it into the
    /// sidebar's foot the sidebar button and the version (where the classic menu shows its version) and, over them, Suggest
    /// and Report. The title bar keeps the search box and Close.</summary>
    private const float Strip = 12f, TitleGap = 18f;

    internal static void Chrome(VisualElement root) {
        // The suite's title bar keeps room over its contents only.
        if(root.childCount > 0) root[0].style.paddingTop = 0f;
        // One strip of the window's own colour around its contents. It was 10 at the left, 18 at the right and 30 under them:
        // the page's scroll gutter, and a footer with nothing in it. The resize grip keeps its corner over the strip.
        if(root.childCount > 2) {
            VisualElement body = root[1], footer = root[2];
            body.style.paddingLeft = body.style.paddingRight = body.style.paddingBottom = Strip;
            if(body.childCount > 0) body[0].style.marginLeft = body[0].style.marginRight = body[0].style.marginBottom = 0f;
            footer.style.height = footer.style.minHeight = 0f;
            footer.style.paddingTop = footer.style.paddingBottom = 0f;
            footer.style.borderTopWidth = 0f;
            footer.style.overflow = Overflow.Hidden;
        }
        VisualElement toggle = root.Q("sidebar-toggle"), version = root.Q("menu-version"), power = root.Q("menu-master");
        VisualElement suggest = root.Q("suggest"), report = root.Q("report");
        (foot, feedback, bar, words, folded) = (null, null, root.Q("close")?.parent, null, false);
        Sizes sz = Theme.For(root).Sizes;
        // The search box at the right, before the buttons, as the classic bar has it.
        if(bar?.parent is { } whole)
            for(int i = 0; i < whole.childCount; i++) {
                if(whole[i] == bar || whole[i].Q<TextField>() == null) continue;
                VisualElement search = whole[i];
                bar.Insert(0, search);
                search.style.marginLeft = 0f;
                search.style.marginRight = sz.Pad;
                search.style.width = 260f;   // it took the bar's free width where it was
                search.style.flexShrink = 0f;
                break;
            }
        if(power?.parent == null || toggle == null) return;
        VisualElement rail = power.parent;
        ClassicRows.Rail = rail;
        // A panel like the rows and cards beside it, not a square slab: its corners are theirs.
        Ui.SetRadius(rail, sz.Radius);
        rail.style.overflow = Overflow.Hidden;
        int rows = 0;
        VisualElement Row(string name) {
            VisualElement row = Ui.Row(null);
            row.name = name;
            row.style.position = Position.Absolute;
            row.style.left = row.style.right = 0f;
            row.style.bottom = power.style.height.value.value + (rows++ * sz.NavRowHeight);
            row.style.height = sz.NavRowHeight;
            row.style.paddingLeft = sz.Gap;
            row.style.paddingRight = sz.Gap / 2f;
            row.style.overflow = Overflow.Hidden;
            rail.hierarchy.Insert(rail.hierarchy.IndexOf(power), row);
            return row;
        }
        foot = Row("menu-foot");
        if(version != null) {
            foot.Add(version);
            // Gives way first: a folded sidebar is as wide as the button alone.
            version.style.flexGrow = version.style.flexShrink = 1f;
            version.style.minWidth = 0f;
            version.style.marginLeft = version.style.marginRight = version.style.marginTop = 0f;
            version.style.overflow = Overflow.Hidden;
            version.style.opacity = 0.7f;
        }
        foot.Add(toggle);
        toggle.style.marginLeft = toggle.style.marginRight = 0f;
        toggle.style.flexShrink = 0f;
        // Its mark in the sidebar's own muted tone, lit under the pointer, as the entries' icons are: full white, it was the
        // brightest thing in the sidebar.
        if(toggle.childCount > 0) {
            VisualElement mark = toggle[0];
            Paint.Tint(mark, Role.TextMuted);
            toggle.RegisterCallback<MouseEnterEvent>(_ => Paint.Tint(mark, Role.Text));
            toggle.RegisterCallback<MouseLeaveEvent>(_ => Paint.Tint(mark, Role.TextMuted));
        }
        if(suggest != null && report != null) {
            words = [suggest, report];
            feedback = Row("menu-feedback");
            feedback.style.paddingRight = sz.Gap;
            foreach(VisualElement b in new[] { suggest, report }) {
                feedback.Add(b);
                Paint.Look(b, Theme.For(root).Looks.Button);
                Ui.SetBorderWidth(b, 0f);
                b.style.flexGrow = 1f;
                b.style.flexBasis = 0f;
                b.style.height = sz.NavRowHeight - sz.Gap;
                b.style.paddingLeft = b.style.paddingRight = 0f;
                b.style.marginLeft = 0f;
                b.style.marginRight = b == suggest ? sz.Gap / 2f : 0f;
                b.style.fontSize = sz.Small;
            }
        }
        // The list scrolls clear of what is pinned under it.
        if(rail is ScrollView list) list.contentContainer.style.paddingBottom = power.style.height.value.value + (rows * sz.NavRowHeight);
    }

    /// <summary>Per frame while the window shows: a folded sidebar is too narrow for Suggest and Report, which go back to the
    /// title bar until it is opened again.</summary>
    internal static void ChromeTick() {
        if(foot == null || feedback == null || bar == null || !(foot.layout.width > 0f)) return;
        bool now = foot.layout.width < 110f;
        if(now == folded) return;
        folded = now;
        Sizes sz = Theme.For(foot).Sizes;
        feedback.style.display = now ? DisplayStyle.None : DisplayStyle.Flex;
        for(int i = 0; i < words.Length; i++) {
            VisualElement b = words[i];
            (now ? bar : feedback).Insert(i, b);
            b.style.flexGrow = now ? 0f : 1f;
            b.style.flexBasis = now ? StyleKeyword.Auto : 0f;
            b.style.paddingLeft = b.style.paddingRight = now ? sz.Pad * 0.75f : 0f;
            b.style.marginRight = now ? sz.Gap : i == 0 ? sz.Gap / 2f : 0f;
        }
    }
    // Page headers sit outside the key viewer's editor, whose keys by the hundred are not worth the walk.
    private static void Headers(VisualElement e, Action<VisualElement> visit) {
        if(e.name == ClassicRows.Canvas) return;
        visit(e);
        for(int i = 0; i < e.childCount; i++) Headers(e[i], visit);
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
        Headers(page, h => {
            if(h.name == "menu-header" && h.childCount > 1) h[h.childCount - 1].style.marginLeft = sz.Pad;
            // The shell starts its own headers where the rows' text does; these pages make theirs.
            if(h.name is "menu-header" or "FXRM_HEADER" or "SECTION_KEY_VIEWER") h.style.paddingLeft = sz.Line + sz.Pad;
            // A title stands as far under what is over it as its first group stands under it (TitleGap). Left alone it had 6
            // under the window's bar, 24 under a tab row's rule and 6 under the page's switch (whose card keeps 7.5 under itself).
            if((h.name == "menu-header" || h.ClassListContains(Head)) && h.parent != null)
                h.style.marginTop = h.parent.IndexOf(h) > 0 ? TitleGap - 7.5f : QuartzShell.TabRow != null ? TitleGap - 24f : TitleGap - 6f;
        });
        Air(page, page, sz);
        ClassicRows.Forget();
        ClassicRows.Dress(page);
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
        if(e.name == ClassicRows.Canvas) return;
        if(!IsCard(e, sz)) {
            for(int i = 0; i < e.childCount; i++) Air(e[i], page, sz);
            return;
        }
        VisualElement top = e;
        while(top != page && top.parent != page && top.parent.IndexOf(top) == 0) top = top.parent;
        if(top == page || top.parent.style.flexDirection.value == FlexDirection.Row) return;
        // Only after another card: a header keeps its own gap under it, and a status line between them takes no room while empty.
        // The page's title ends the look back: the switch over it (a feature page's first row) is a card, and the first group
        // under a title sits as close to it on every page.
        bool after = false;
        for(int i = top.parent.IndexOf(top) - 1; i >= 0 && !after && !top.parent[i].ClassListContains(Head); i--)
            Each(top.parent[i], x => after |= IsCard(x, sz));
        if(after) top.style.marginTop = 12f;
    }
    /// <summary>On a page's title block.</summary>
    internal const string Head = "qz-head";
    internal static bool IsCard(VisualElement e, Sizes sz) =>
        e is not Button && e.childCount > 0 && e.style.marginBottom.value.value == sz.Gap && e.style.borderTopWidth.value == sz.Line;
    /// <summary>The body of a card that holds tiles, a search box or level cards, darker than they are so they still show.</summary>
    internal static void TileCard(VisualElement body, bool titled = true) => body.AddToClassList(ClassicRows.Panel);
    private static void Shape(Theme t) {
        var s = t.Sizes;
        s.Radius = 7f; s.Line = 2f;
        s.Pad = 18f; s.Gap = 6f;
        s.ControlPad = 6f; s.FieldPad = 6f;
        // A row is a little over twice its text, as the classic menu's is (50 to 24): more rows to a screen.
        s.RowHeight = 36f; s.ListRowHeight = 30f; s.NavRowHeight = 36f; s.TitleBarHeight = 44f; s.ItemHeight = 36f;
        s.Title = 22f; s.Body = 16f; s.Small = 13f; s.Caps = 13f; s.CapsSpacing = 0.5f;
        // The classic toggle: a ring when off, a filled dot when on. A round track with no knob drawn.
        s.SwitchWidth = 20f; s.SwitchHeight = 20f; s.SwitchRadius = 10f; s.KnobRadius = 6f;
        s.Track = 4f; s.ThumbWidth = 10f; s.ThumbHeight = 10f;
        s.SliderWidth = 180f; s.NumberWidth = 80f; s.DropdownWidth = 160f;
        s.Indicator = 3f; s.Icon = 18f;
        s.RowPadY = 6f;
        s.TabGap = s.Gap + s.Pad;
        s.CanvasHandle = 10f; s.CanvasEdgeLong = 18f; s.CanvasEdgeShort = 8f; s.CanvasHit = 18f; s.CanvasOutline = 3f;
        s.DialogMinWidth = 280f; s.DialogMaxWidth = 420f;
        s.CardWidth = 168f;
        var k = t.Looks;
        // Flat blocks, as the classic buttons are: no outline.
        k.Button = new Look { Bg = Role.RowHover, Text = Role.Text, HoverBg = Role.Off, PressedBg = Role.Panel,
            SelectedBg = Role.Guide, SelectedText = Role.Text, FocusBorder = Role.Focus };
        // Outlined in the classic danger orange, and filled with it only under the pointer and while armed: a page's loudest
        // block should not be the one that deletes. Dark words on the fill, which read where white ones do not.
        k.DangerButton = new Look { Bg = Role.RowHover, Text = Role.Text, Border = Role.Danger, HoverBg = Role.Danger, HoverText = Role.Panel,
            PressedBg = Role.Off, SelectedBg = Role.Danger, SelectedText = Role.Panel, FocusBorder = Role.Focus };
        k.FlatButton = new Look { Text = Role.Text, FocusBorder = Role.Focus };
        k.AccentButton = new Look { Bg = Role.Guide, Text = Role.Text, HoverBg = Role.Accent, HoverText = Role.Panel, FocusBorder = Role.Focus };
        // Rows carry the fill (a fold's rows sit in no card); Polish rounds each run of rows' outer corners.
        k.Row = new Look { Bg = Role.Row, HoverBg = Role.RowHover };
        // The selected page: filled, its name white among muted ones, as the classic sidebar draws it.
        k.RailItem = new Look { Text = Role.TextMuted, HoverBg = Role.Row, HoverText = Role.Text, SelectedBg = Role.Row, SelectedText = Role.Text, FocusBorder = Role.Focus };
        // The shortcut fields' box: on a row of the row's own colour a field would read as plain text.
        k.Field = new Look { Bg = Role.RowHover, Text = Role.Text, HoverBg = Role.Off, FocusBorder = Role.Focus };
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
        // The open tab sits on a pill over its underline, as the classic strip's does.
        k.Tab = new Look { Text = Role.TextMuted, HoverText = Role.Text, SelectedBg = Role.Row, SelectedText = Role.Text, FocusBorder = Role.Focus };
        k.Indicator = new Look { SelectedBg = Role.Accent };
        k.Tile = new Look { Bg = Role.Row, Text = Role.TextMuted, HoverBg = Role.RowHover, SelectedBg = Role.Guide, SelectedText = Role.Text,
            FocusBorder = Role.Focus };
        k.Link = new Look { Text = Role.Accent, HoverText = Role.Text, FocusBorder = Role.Focus };
        k.Rule = new Look { Bg = Role.Line };
        k.Caps = new Look { Text = Role.TextMuted };
    }
}
#endif
