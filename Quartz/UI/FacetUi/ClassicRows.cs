#if !IL2CPP
using Facet;
using Quartz.Core;
using Quartz.Resource;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
/// <summary>
/// The classic menu's elements on the new menu's pages: every setting is a rounded block of its own with a gap under it, a
/// group is a plain heading over its blocks with no box around them, and a group of tiles is a flat panel. The pages build
/// cards of ruled rows (Facet's); this redraws them once built. The layout stays the new menu's.
/// </summary>
internal static partial class ClassicRows {
    /// <summary>The class on a card body that holds tiles: a flat panel, not blocks.</summary>
    internal const string Panel = "qz-panel";
    /// <summary>The key viewer's editor: keys by the hundred and no rows, so no walk goes into it.</summary>
    internal const string Canvas = "kle-root";
    /// <summary>The class on what was a card: a heading and its blocks, or a panel.</summary>
    internal const string Group = "qz-card";
    // What has been looked at, since the last page was built. Not a class on each element: adding one restyles it, which
    // took the key viewer's page from 50 ms to 80.
    private static readonly HashSet<VisualElement> seen = [];

    // The page's title blocks. The shell gives a headed group air above it once the page is laid out, counting from the page's
    // top: under a title that follows the page's switch that is one group too early, and the first group sat lower than on
    // every other page.
    private static readonly List<VisualElement> heads = [];

    /// <summary>A page is being built: what the last one held can go.</summary>
    internal static void Forget() {
        seen.Clear();
        heads.Clear();
    }
    internal const float RowGap = 8f;

    /// <summary>The fill of a panel of tiles: between the page and a row, as the classic menu's cards are.</summary>
    internal static Color PanelFill => Color.Lerp(UIColors.PanelBG, UIColors.ObjectBG, 0.45f);

    /// <summary>Dresses what is under root and not yet dressed. Safe to call again: a page's later rows come through here too.</summary>
    internal static void Dress(VisualElement root) {
        Theme t = Theme.For(root);
        Sizes sz = t.Sizes;
        Color fill = t[Role.Row];
        Walk(root, sz, fill, Grouped(root), false);
        foreach(VisualElement h in heads) {
            if(h.parent is not { } p || p.IndexOf(h) + 1 >= p.childCount) continue;
            VisualElement next = p[p.IndexOf(h) + 1];
            if(next.style.marginTop.value.value == 12f) next.style.marginTop = 0f;
        }
    }

    // Whether e lies in what was a card: its blocks reach the card's edges, over the room its border took.
    private static bool Grouped(VisualElement e) {
        for(; e != null; e = e.parent) if(e.ClassListContains(Group)) return !e[e.childCount - 1].ClassListContains(Panel);
        return false;
    }

    /// <summary>The sidebar's list: its items are as tall as a row and filled like one when open, and are not rows.</summary>
    internal static VisualElement Rail;

    private static void Walk(VisualElement e, Sizes sz, Color fill, bool grouped, bool rail) {
        rail |= e == Rail;
        // Once each: an element is styled as it is built, so what it is does not change after its first look.
        if(seen.Add(e)) {
            if(e.ClassListContains(ClassicSkin.Head)) heads.Add(e);
            if(rail) {
                // No width, not hidden: Facet shows and hides it itself as pages are picked. The open page is filled already.
                if(e.name == "indicator" && e.style.width.value.value == sz.Indicator) {
                    e.style.width = 0f;
                    e.style.marginLeft = e.style.marginRight = 0f;
                }
            }
            else if(IsCard(e, sz)) Card(e, sz);
            else if(IsRow(e, sz, fill)) Row(e, sz, grouped);
            else if(e.name == "facet-picker" && e.parent?.parent is { } colour) {
                Block(colour, sz, grouped);
                Swatch(colour, e, sz);
            }
            else if(IsFold(e, sz)) Fold(e, sz, grouped);
#if !QUARTZ_KEYVIEWER
            else if(e is ScrollView view) WindowEdge.Bare(view);   // the window's border shows its place
#endif
            // A fold's rule over its head, drawn between a card's rows: blocks keep apart by their gaps.
            else if(e is not Button && e.style.borderTopWidth.value == sz.Line && e.style.borderBottomWidth.value != sz.Line) e.style.borderTopWidth = 0f;
        }
        // A panel's tiles are drawn alike and stay as they are; the key viewer's editor holds keys, not rows.
        if(e.ClassListContains(Panel) || e.name == Canvas) return;
        grouped |= e.ClassListContains(Group);
        for(int i = 0; i < e.childCount; i++) Walk(e[i], sz, fill, grouped, rail);
    }

    // Facet's card: a box of (title strip, rule, body) or of the body alone. A tile is bordered alike, but holds its parts.
    private static bool IsCard(VisualElement e, Sizes sz) =>
        ClassicSkin.IsCard(e, sz) && ((e.childCount == 3 && e[1].style.height.value.value == sz.Line)
            || (e.childCount == 1 && e[0] is not TextElement && e[0].style.flexDirection.value != FlexDirection.Row));

    // A row is known by its fill and height, the two things the skin sets on every row.
    private static bool IsRow(VisualElement e, Sizes sz, Color fill) =>
        e.style.minHeight.value.value == sz.RowHeight && e.style.backgroundColor.keyword == StyleKeyword.Undefined
        && e.style.backgroundColor.value == fill;

    // Text that is a value, not a box: lighter under the pointer, as the classic slider's number is, on a fill that says it
    // can be typed into.
    private static readonly Look Value = new() { Text = Role.Text, HoverText = Role.Accent, HoverBg = Role.RowHover, FocusBorder = Role.Focus };
    private static readonly Look Bare = new();
    private const int MaxDashes = 40;
    /// <summary>With Panel: a panel with no fill or padding of its own (a list the page shows bare).</summary>
    internal const string FlatPanel = "qz-flat";

    // A row with no fill of its own (a colour) took the card's; the card has none now.
    private static void Block(VisualElement row, Sizes sz, bool grouped) {
        Paint.Bg(row, Role.Row);
        Shape(row, sz, grouped);
        for(int i = 0; i < row.childCount; i++) if(row[i].name == "changed") Corner(row[i]);
    }

    // The classic colour row: a bar of the colour across half the block with its name on it, its hex at the end.
    private static void Swatch(VisualElement row, VisualElement picker, Sizes sz) {
        if(picker.childCount == 0) return;
        VisualElement head = picker[0], bar = null;
        seen.Add(head);   // not a fold, though it opens
        Label name = null, hex = null;
        for(int i = 0; i < head.childCount; i++) {
            if(head[i] is Label l) {
                if(l.style.width.value.value == 18f) continue;   // its arrow
                if(name == null) name = l;
                else hex ??= l;
            }
            else if(head[i].name != null && head[i].name.EndsWith("-swatch", StringComparison.Ordinal)) bar = head[i];
        }
        if(name == null || bar == null) return;
        row.style.paddingLeft = sz.Gap;
        head.Insert(0, bar);
        bar.style.width = Length.Percent(48f);
        bar.style.height = sz.RowHeight - (2f * sz.Gap);
        bar.style.marginLeft = 0f;
        bar.style.marginRight = sz.Gap;
        bar.style.flexShrink = 0f;
        Ui.SetRadius(bar, sz.Radius - 2f);
        name.style.position = Position.Absolute;
        name.style.left = name.style.top = name.style.bottom = 0f;
        name.style.width = Length.Percent(48f);
        name.style.unityTextAlign = TextAnchor.MiddleCenter;
        name.style.fontSize = sz.Small;
        head.Add(name);   // over the bar
        if(hex == null) return;
        hex.style.marginLeft = StyleKeyword.Auto;
        // Readable on any colour: dark on a light one, light on a dark one, by the hex the row shows (which changes as the colour does).
        Paint.Forget(name);
        void Tone() {
            bool light = ColorUtility.TryParseHtmlString(hex.text, out Color c) && c.a > 0.5f && (0.299f * c.r) + (0.587f * c.g) + (0.114f * c.b) > 0.6f;
            name.style.color = light ? new Color(0.08f, 0.07f, 0.07f) : Color.white;
            name.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 2f, color = light ? Color.clear : new Color(0f, 0f, 0f, 0.85f) };
        }
        hex.RegisterCallback<ChangeEvent<string>>(_ => Tone());
        Tone();
    }

    // Facet's fold head: its arrow (a fixed 18 wide), then its name. The classic one is a block with its arrow at the end.
    private static bool IsFold(VisualElement e, Sizes sz) =>
        e.childCount >= 2 && e[0] is Label arrow && e[1] is Label && arrow.style.width.value.value == 18f;

    private static void Fold(VisualElement head, Sizes sz, bool grouped) {
        var arrow = (Label)head[0];
        var name = (Label)head[1];
        Block(head, sz, grouped);
        head.style.minHeight = sz.RowHeight;
        head.style.marginTop = 0f;
        head.Add(arrow);   // to the end
        // Its rows start under its name: the room kept for them beside the arrow (ShellRows.Section) goes.
        if(head.parent is { } box && box.IndexOf(head) + 1 < box.childCount) box[box.IndexOf(head) + 1].style.paddingLeft = 0f;
        arrow.style.width = StyleKeyword.Auto;
        arrow.style.fontSize = sz.Body;
        Paint.Fg(arrow, Role.Off);
        name.style.flexGrow = 1f;
        name.style.unityFontStyleAndWeight = FontStyle.Normal;
        Paint.Fg(name, Role.Text);
    }

    // A block. In what was a card it reaches the card's edges, while its words stay where the card's border put them, in one
    // column with the headings and notes around it. Outside one (an inspector's row) Facet left only a hairline inset.
    private static void Shape(VisualElement row, Sizes sz, bool grouped) {
        Ui.SetRadius(row, sz.Radius);
        row.style.borderTopWidth = 0f;
        row.style.marginBottom = RowGap;
        // Blocks side by side (a row of tiles) keep their own places.
        if(row.parent?.style.flexDirection.value == FlexDirection.Row) return;
        row.style.marginLeft = row.style.marginRight = grouped ? -sz.Line : 0f;
        row.style.paddingLeft = row.style.paddingRight = grouped ? sz.Line + sz.Pad : sz.Pad;
    }

    private static void Row(VisualElement row, Sizes sz, bool grouped) {
        Shape(row, sz, grouped);
        VisualElement cell = null;
        Label label = null;
        for(int i = 0; i < row.childCount; i++) {
            VisualElement c = row[i];
            if(c.name == "control") cell = c;
            else if(c.name == "changed") Corner(c);
            else if(label == null && c is Label l) label = l;
        }
        if(cell == null) return;
        VisualElement slider = null, track = null;
        TextField field = null;
        Label arrow = null;
        for(int i = 0; i < cell.childCount; i++) {
            VisualElement k = cell[i];
            if(k.name != null && k.name.EndsWith("-track", StringComparison.Ordinal)) track = k;
            if(k is Slider or SliderInt) slider = k;
            else if(k is TextField f) field = f;
            else if(k.childCount == 2 && k[0] is Button && k[1] is Label { text: "\u25be" } a) arrow = a;
        }
        if(track != null) Scale(row, label, cell, track, sz);
        else if(slider != null) Bar(row, label, slider, field, sz);
        else if(arrow != null) Drop(row, label, cell, arrow, sz);
        // A field with no name beside it is the row's own box (a toolbar's): it keeps it.
        else if(field != null) {
            if(label is not { text.Length: > 0 }) return;
            Flat(field, sz, TextAnchor.MiddleRight);
            if(field.name == null || !field.name.EndsWith("-number", StringComparison.Ordinal)) Editable(cell, field, sz);
        }
        else if(label is { text: "" } && Only<Button>(cell, out int buttons) && buttons > 0) Blocks(row, label, cell, sz);
        else if(Only<Label>(cell, out int texts)) Note(row, label, cell, texts, sz);
        else Inline(cell);
    }

    // Whether everything under e is a T, or a box that holds only them (a row joined into this one keeps its own cell), or empty text.
    private static bool Only<T>(VisualElement e, out int count) where T : VisualElement {
        count = 0;
        for(int i = 0; i < e.childCount; i++) {
            VisualElement k = e[i];
            if(k is T) count++;
            else if(k is Label { text: "" }) continue;
            else if(k is TextElement || k.childCount == 0 || !Only<T>(k, out int inner)) return false;
            else count += inner;
        }
        return true;
    }

    // Words with nothing to set are a line on the page, as the classic menu's notes are, not a block.
    private static void Note(VisualElement row, Label label, VisualElement cell, int texts, Sizes sz) {
        Paint.Look(row, Bare);
        row.style.minHeight = sz.ListRowHeight;
        if(label is not { text: "" } || texts == 0) {
            cell.style.flexShrink = 0f;   // a short value keeps its line; Facet caps it at 65% of the row, where it wraps
            return;
        }
        label.style.display = DisplayStyle.None;
        cell.style.marginLeft = 0f;
        cell.style.maxWidth = StyleKeyword.None;
        cell.style.flexGrow = 1f;
        // One look for every note on a page: small, as a description under a title is. A note with a tone keeps its colour.
        ClassicSkin.Each(cell, e => {
            if(e is not Label l) return;
            l.style.unityTextAlign = TextAnchor.MiddleLeft;
            l.style.fontSize = sz.Small;
        });
    }

    // The changed dot sits in the block's top left corner, as the classic one does, out of the label's way.
    private static void Corner(VisualElement dot) {
        dot.style.position = Position.Absolute;
        dot.style.left = dot.style.top = 5f;
        dot.style.marginLeft = dot.style.marginRight = dot.style.marginTop = 0f;
    }

    // The classic slider: the whole block is the control. Its fill runs behind the label, and its number is plain text at the end.
    private static void Bar(VisualElement row, Label label, VisualElement slider, TextField number, Sizes sz) {
        row.style.overflow = Overflow.Hidden;
        slider.RemoveFromHierarchy();
        row.Insert(0, slider);
        slider.style.position = Position.Absolute;
        slider.style.left = slider.style.top = slider.style.right = slider.style.bottom = 0f;
        slider.style.width = StyleKeyword.Auto;
        slider.style.maxWidth = StyleKeyword.None;   // ShellRows.Fit caps the track
        slider.style.minWidth = 0f;
        Ui.SetBorderWidth(slider, 0f);
        Ui.SetPadding(slider, 0f);
        slider.style.flexDirection = FlexDirection.Row;
        Ui.SetMargin(slider, 0f);
        if(slider.Q(className: "unity-base-field__input") is { } input) {
            input.style.flexGrow = 1f;
            Ui.SetMargin(input, 0f);
        }
        if(slider.Q(className: "unity-base-slider__drag-container") is { } drag) {
            drag.style.flexGrow = 1f;
            drag.style.height = StyleKeyword.Auto;
        }
        if(slider.Q(className: "unity-base-slider__tracker") is { } track) {
            Paint.Look(track, Bare);
            track.style.top = track.style.bottom = 0f;
            track.style.height = StyleKeyword.Auto;
            track.style.marginTop = 0f;
            Ui.SetRadius(track, 0f);
            if(track.childCount > 0) {
                VisualElement fill = track[track.childCount - 1];
                Ui.SetRadius(fill, sz.Radius);
                // A grip at the fill's end: a full bar would otherwise read as a red button.
                var grip = new VisualElement { name = "grip", pickingMode = PickingMode.Ignore };
                grip.style.position = Position.Absolute;
                grip.style.right = 3f;
                grip.style.top = grip.style.bottom = Length.Percent(28f);
                grip.style.width = 2f;
                Ui.SetRadius(grip, 1f);
                Paint.Bg(grip, Role.Accent);
                fill.Add(grip);
                // At its least the bar still shows an end to take hold of: with no fill it reads as a line of text.
                fill.style.minWidth = 6f;
                // The grip gives way while the fill ends under the name: a line between two letters reads as one of them.
                if(label != null) fill.RegisterCallback<GeometryChangedEvent>(_ => {
                    float end = label.WorldToLocal(new Vector2(fill.worldBound.xMax, 0f)).x, from = label.contentRect.xMin;
                    float to = from + label.MeasureTextSize(label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;
                    grip.style.opacity = end > from - 4f && end < to + 4f ? 0f : 1f;
                });
            }
        }
        if(slider.Q(className: "unity-base-slider__dragger") is { } thumb) {
            thumb.style.width = 0f;
            thumb.style.opacity = 0f;
        }
        if(slider.Q(className: "unity-base-slider__dragger-border") is { } edge) edge.style.display = DisplayStyle.None;
        if(number == null) return;
        Flat(number, sz, TextAnchor.MiddleRight);
        number.style.fontSize = sz.Body;
    }

    // Words typed into the row, which may be empty: the field takes the row's free width, so a click anywhere beside the
    // name starts typing, and the classic menu's "A" stands at the end to say so.
    private static void Editable(VisualElement cell, TextField field, Sizes sz) {
        cell.style.flexGrow = 1f;
        field.style.flexGrow = 1f;
        field.style.width = StyleKeyword.Auto;
        var mark = new VisualElement { name = "editable", pickingMode = PickingMode.Ignore };
        mark.style.width = mark.style.height = sz.Icon;
        mark.style.marginLeft = sz.Gap;
        mark.style.flexShrink = 0f;
        mark.style.alignSelf = Align.Center;
        mark.style.backgroundImage = Background.FromSprite(MainCore.Spr.Get(UISprite.Text128));
        mark.style.unityBackgroundImageTintColor = UIColors.ObjectInactive;
        cell.Add(mark);
    }

    // Buttons beside a name read as blocks of their own: none narrower than a short word, their words in the middle.
    private static void Inline(VisualElement cell) {
        for(int i = 0; i < cell.childCount; i++) {
            if(cell[i] is not Button b) continue;
            b.style.minWidth = 88f;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
        }
    }

    private static void Flat(TextField field, Sizes sz, TextAnchor align) {
        VisualElement input = field.Q(className: "unity-base-text-field__input") ?? field.Q("unity-text-input");
        if(input == null) return;
        Paint.Look(input, Value);
        input.style.unityTextAlign = align;
        input.style.paddingRight = 0f;
        field.style.fontSize = sz.Body;   // a value, as a bar's number is
        // In a narrow row the value gives way before the name does.
        field.style.flexShrink = 1000f;
        field.style.minWidth = 0f;
        if(field.parent is { name: "control" } cell) {
            cell.style.flexShrink = 1000f;
            cell.style.minWidth = 0f;
        }
    }

    // The classic dropdown: "Name: Choice" across the block, a triangle at its end. Dashes mark the choice (Dashes).
    private static void Drop(VisualElement row, Label label, VisualElement cell, Label arrow, Sizes sz) {
        VisualElement box = arrow.parent;
        var pick = (Button)box[0];
        if(label is { text.Length: > 0 }) {
            label.style.flexGrow = 0f;
            Label colon = Ui.Text(null, ":", sz.Body, Role.Text, true);
            colon.pickingMode = PickingMode.Ignore;
            row.Insert(row.IndexOf(label) + 1, colon);
        }
        cell.style.flexGrow = 1f;
        cell.style.flexShrink = 1f;
        cell.style.marginLeft = label is { text.Length: > 0 } ? sz.Gap : 0f;
        box.style.flexGrow = 1f;
        box.style.flexShrink = 1f;
        Paint.Look(pick, Value);
        Ui.SetBorderWidth(pick, 0f);
        pick.style.paddingLeft = 0f;
        pick.style.minWidth = 0f;
        pick.style.fontSize = sz.Body;
        for(int i = 0; i < row.childCount; i++) if(row[i].name == "dashes") row[i].style.left = row.style.paddingLeft;
        arrow.text = "\u25bc";
        arrow.style.fontSize = sz.Body;
        arrow.style.right = 0f;
        Paint.Fg(arrow, Role.Off);
    }

    // Buttons with no name beside them are the blocks themselves, side by side across the row, as the classic menu's are.
    private static void Blocks(VisualElement row, Label label, VisualElement cell, Sizes sz) {
        Paint.Look(row, Bare);
        row.style.paddingLeft = row.style.paddingRight = 0f;
        for(int i = 0; i < row.childCount; i++) if(row[i] != cell && row[i].name != "changed") row[i].style.display = DisplayStyle.None;
        Stretch(cell, sz, true);
    }

    // Every button takes an equal share of the row, whatever boxes it came in (a button joined to another's row arrives in
    // its own row and cell). Each box and button grows from nothing, by the number of buttons it holds, and the gap is the
    // left margin of every part of a box but its first: no margin or padding of its own tips the shares, and the last button
    // ends on the row's edge.
    private static void Stretch(VisualElement box, Sizes sz, bool last) {
        Stretch(box, sz);
        box.style.marginLeft = 0f;
        box.style.flexGrow = 1f;
    }

    private static int Stretch(VisualElement box, Sizes sz) {
        int held = 0, parts = 0;
        box.style.flexBasis = 0f;
        box.style.minWidth = 0f;
        box.style.width = StyleKeyword.Auto;
        box.style.paddingLeft = box.style.paddingRight = 0f;
        for(int i = 0; i < box.childCount; i++) {
            VisualElement k = box[i];
            if(k is Label) {
                k.style.display = DisplayStyle.None;
                continue;
            }
            int n = 1;
            if(k is not Button) n = Stretch(k, sz);
            else {
                k.style.flexBasis = 0f;
                k.style.minWidth = 0f;
                k.style.paddingLeft = k.style.paddingRight = 0f;   // its words are centred: padding would only widen its share
                k.style.minHeight = sz.RowHeight;
                k.style.unityTextAlign = TextAnchor.MiddleCenter;
                k.style.fontSize = sz.Body;
            }
            if(n == 0) continue;
            k.style.marginLeft = parts++ == 0 ? 0f : sz.Gap;
            k.style.marginRight = 0f;
            k.style.flexGrow = n;
            // More than a button's border, which is the least a button can be: from nothing, a bare button started that much
            // wider than one in a box.
            k.style.flexBasis = 4f * sz.Line * n;
            held += n;
        }
        return held;
    }

    private static void Card(VisualElement card, Sizes sz) {
        bool titled = card.childCount == 3 && card[1].style.height.value.value == sz.Line;
        VisualElement body = card[card.childCount - 1];
        card.AddToClassList(Group);
        Ui.SetBorderWidth(card, 0f);
        if(titled) seen.Add(card[0]);   // a heading, not a row
        if(titled) for(int i = 1; i < card[0].childCount; i++) if(card[0][i] is Label note) {
            note.style.whiteSpace = WhiteSpace.NoWrap;   // a count beside the heading stays on its line
            note.style.flexShrink = 0f;
        }
        if(body.ClassListContains(FlatPanel)) {
            card.style.backgroundColor = Color.clear;
            card.style.marginBottom = 0f;
            return;
        }
        if(body.ClassListContains(Panel)) {
            card.style.backgroundColor = PanelFill;
            card.style.marginBottom = RowGap;   // as much under a panel as under a block
            body.style.paddingBottom = sz.Pad - sz.Gap;   // with the gap under its tiles, as far from the edge as they are at the sides
            if(!titled) return;
            card[1].style.display = DisplayStyle.None;
            // A chip for a heading sits as far from the top as the tiles do from the sides, near enough; plain words need less.
            if(card[0].childCount > 0 && card[0][0] is Button) {
                card[0].style.paddingTop = 2f * sz.Gap;
                card[0].style.paddingBottom = sz.Gap;
            }
            else {
                card[0].style.minHeight = sz.ListRowHeight;
                card[0].style.paddingTop = sz.Gap;
            }
            return;
        }
        card.style.backgroundColor = Color.clear;
        card.style.marginBottom = 0f;
        body.style.paddingLeft = body.style.paddingRight = sz.Line;   // the border's room: what is inside keeps its place
        if(!titled) return;
        card[1].style.display = DisplayStyle.None;
        VisualElement head = card[0];
        head.style.paddingLeft = sz.Line + sz.Pad;   // where it was inside the border: the rows' text column
        if(head.childCount > 0 && head[0] is Label title) {
            title.style.fontSize = sz.Title;
            title.style.unityFontStyleAndWeight = FontStyle.Normal;
            title.style.letterSpacing = 0f;
            Paint.Fg(title, Role.Text);
        }
    }
}
#endif
