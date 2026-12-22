#if !IL2CPP
using Facet;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
/// <summary>
/// The classic menu's elements on the new menu's pages: every setting is a rounded block of its own with a gap under it, a
/// group is a plain heading over its blocks with no box around them, and a group of tiles is a flat panel. The pages build
/// cards of ruled rows (Facet's); this redraws them once built. The layout stays the new menu's.
/// </summary>
internal static class ClassicRows {
    /// <summary>The class on a card body that holds tiles: a flat panel, not blocks.</summary>
    internal const string Panel = "qz-panel";
    /// <summary>The class on what was a card: a heading and its blocks, or a panel.</summary>
    internal const string Group = "qz-card";
    // What has been looked at, since the last page was built. Not a class on each element: adding one restyles it, which
    // took the key viewer's page from 50 ms to 80.
    private static readonly HashSet<VisualElement> seen = [];

    /// <summary>A page is being built: what the last one held can go.</summary>
    internal static void Forget() => seen.Clear();
    internal const float RowGap = 8f;

    /// <summary>The fill of a panel of tiles: between the page and a row, as the classic menu's cards are.</summary>
    internal static Color PanelFill => Color.Lerp(UIColors.PanelBG, UIColors.ObjectBG, 0.45f);

    /// <summary>Dresses what is under root and not yet dressed. Safe to call again: a page's later rows come through here too.</summary>
    internal static void Dress(VisualElement root) {
        Theme t = Theme.For(root);
        Sizes sz = t.Sizes;
        Color fill = t[Role.Row];
        Walk(root, sz, fill, Grouped(root));
    }

    // Whether e lies in what was a card: its blocks reach the card's edges, over the room its border took.
    private static bool Grouped(VisualElement e) {
        for(; e != null; e = e.parent) if(e.ClassListContains(Group)) return !e[e.childCount - 1].ClassListContains(Panel);
        return false;
    }

    private static void Walk(VisualElement e, Sizes sz, Color fill, bool grouped) {
        // Once each: an element is styled as it is built, so what it is does not change after its first look.
        if(seen.Add(e)) {
            if(IsCard(e, sz)) Card(e, sz);
            else if(IsRow(e, sz, fill)) Row(e, sz, grouped);
            else if(e.name == "facet-picker" && e.parent?.parent is { } colour) Block(colour, sz, grouped);
            // The sidebar's open page is filled already, as the classic one is: no bar beside it. A tab's bar lies flat, this one stands.
            else if(e.name == "indicator" && e.style.width.value.value == sz.Indicator) e.style.display = DisplayStyle.None;
#if !QUARTZ_KEYVIEWER
            else if(e is ScrollView view) WindowEdge.Bare(view);   // the window's border shows its place
#endif
            // A fold's rule over its head, drawn between a card's rows: blocks keep apart by their gaps.
            else if(e is not Button && e.style.borderTopWidth.value == sz.Line && e.style.borderBottomWidth.value != sz.Line) e.style.borderTopWidth = 0f;
        }
        // A panel's tiles are drawn alike and stay as they are; the key viewer's editor holds keys, not rows.
        if(e.ClassListContains(Panel) || e.name == "kle-root") return;
        grouped |= e.ClassListContains(Group);
        for(int i = 0; i < e.childCount; i++) Walk(e[i], sz, fill, grouped);
    }

    // Facet's card: a box of (title strip, rule, body) or of the body alone. A tile is bordered alike, but holds its parts.
    private static bool IsCard(VisualElement e, Sizes sz) =>
        ClassicSkin.IsCard(e, sz) && ((e.childCount == 3 && e[1].style.height.value.value == sz.Line)
            || (e.childCount == 1 && e[0] is not TextElement && e[0].style.flexDirection.value != FlexDirection.Row));

    // A row is known by its fill and height, the two things the skin sets on every row.
    private static bool IsRow(VisualElement e, Sizes sz, Color fill) =>
        e.style.minHeight.value.value == sz.RowHeight && e.style.backgroundColor.keyword == StyleKeyword.Undefined
        && e.style.backgroundColor.value == fill;

    // Text that is a value, not a box: lighter under the pointer, as the classic slider's number is.
    private static readonly Look Value = new() { Text = Role.Text, HoverText = Role.Accent, FocusBorder = Role.Focus };
    private static readonly Look Bare = new();
    private const int MaxDashes = 40;

    // A row with no fill of its own (a colour) took the card's; the card has none now.
    private static void Block(VisualElement row, Sizes sz, bool grouped) {
        Paint.Bg(row, Role.Row);
        Shape(row, sz, grouped);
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
        VisualElement slider = null;
        TextField field = null;
        Label arrow = null;
        for(int i = 0; i < cell.childCount; i++) {
            VisualElement k = cell[i];
            if(k is Slider or SliderInt) slider = k;
            else if(k is TextField f) field = f;
            else if(k.childCount == 2 && k[0] is Button && k[1] is Label { text: "\u25be" } a) arrow = a;
        }
        if(slider != null) Bar(row, slider, field, sz);
        else if(arrow != null) Drop(row, label, cell, arrow, sz);
        // A field with no name beside it is the row's own box (a toolbar's): it keeps it.
        else if(field != null) { if(label is { text.Length: > 0 }) Flat(field, sz, TextAnchor.MiddleRight); }
        else if(label is { text: "" } && Only<Button>(cell, out int buttons) && buttons > 0) Blocks(row, label, cell, sz);
        else if(Only<Label>(cell, out int texts)) Note(row, label, cell, texts, sz);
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
        if(label is not { text: "" } || texts == 0) return;
        label.style.display = DisplayStyle.None;
        cell.style.marginLeft = 0f;
        cell.style.maxWidth = StyleKeyword.None;
        cell.style.flexGrow = 1f;
        ClassicSkin.Each(cell, e => { if(e is Label) e.style.unityTextAlign = TextAnchor.MiddleLeft; });
    }

    // The changed dot sits in the block's top left corner, as the classic one does, out of the label's way.
    private static void Corner(VisualElement dot) {
        dot.style.position = Position.Absolute;
        dot.style.left = dot.style.top = 5f;
        dot.style.marginLeft = dot.style.marginRight = 0f;
    }

    // The classic slider: the whole block is the control. Its fill runs behind the label, and its number is plain text at the end.
    private static void Bar(VisualElement row, VisualElement slider, TextField number, Sizes sz) {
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
            if(track.childCount > 0) Ui.SetRadius(track[track.childCount - 1], sz.Radius);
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

    private static void Flat(TextField field, Sizes sz, TextAnchor align) {
        VisualElement input = field.Q(className: "unity-base-text-field__input") ?? field.Q("unity-text-input");
        if(input == null) return;
        Paint.Look(input, Value);
        input.style.unityTextAlign = align;
        input.style.paddingRight = 0f;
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

    private static void Stretch(VisualElement box, Sizes sz, bool last) {
        box.style.flexGrow = 1f;
        box.style.flexBasis = 0f;
        box.style.marginLeft = 0f;
        box.style.paddingLeft = box.style.paddingRight = 0f;
        for(int i = 0; i < box.childCount; i++) {
            VisualElement k = box[i];
            bool end = last && i == box.childCount - 1;
            if(k is Label) k.style.display = DisplayStyle.None;
            else if(k is not Button) Stretch(k, sz, end);
            else {
                k.style.flexGrow = 1f;
                k.style.flexBasis = 0f;
                k.style.minHeight = sz.RowHeight;
                k.style.unityTextAlign = TextAnchor.MiddleCenter;
                k.style.fontSize = sz.Body;
                k.style.marginLeft = 0f;
                k.style.marginRight = end ? 0f : sz.Gap;
            }
        }
    }

    /// <summary>Facet's dropdown, with the classic row of dashes under its name: one per choice, the picked one longer and lit.</summary>
    internal static Control<int> Dropdown(VisualElement parent, string label, Bind<int> bind, Action<DropdownOptions> configure = null) {
        IList<string> items = null;
        Control<int> c = null;
        c = Controls.Dropdown(parent, label, bind, o => {
            configure?.Invoke(o);
            items = o.Items;
        });
        Dashes(c.Root, () => items?.Count ?? 0, () => c.Value);
        return c;
    }

    /// <inheritdoc cref="Dropdown(VisualElement, string, Bind{int}, Action{DropdownOptions})"/>
    internal static Control<T> Dropdown<T>(VisualElement parent, string label, Bind<T> bind, IList<T> values, Func<T, string> text,
        Action<DropdownOptions<T>> configure = null) {
        Control<T> c = Controls.Dropdown(parent, label, bind, values, text, configure);
        Dashes(c.Root, () => values.Count, () => values.IndexOf(c.Value));
        return c;
    }

    private static void Dashes(VisualElement row, Func<int> count, Func<int> index) {
        Sizes sz = Theme.For(row).Sizes;
        var line = new VisualElement { name = "dashes", pickingMode = PickingMode.Ignore };
        line.style.position = Position.Absolute;
        line.style.left = sz.Pad;   // Drop moves it under the name once the row has its block shape
        line.style.right = sz.Pad * 2f;
        line.style.bottom = 6f;
        line.style.height = 3f;
        line.style.flexDirection = FlexDirection.Row;
        line.style.overflow = Overflow.Hidden;
        row.Add(line);
        row.style.paddingBottom = 7f;   // the name sits over the dashes
        int shown = -1, at = -2;
        void Update() {
            int n = Math.Min(count(), MaxDashes), now = index();
            if(n == shown && now == at) return;
            (shown, at) = (n, now);
            line.Clear();
            for(int i = 0; i < n; i++) {
                var dash = new VisualElement { pickingMode = PickingMode.Ignore };
                dash.style.width = i == now ? 14f : 8f;
                dash.style.height = 3f;
                dash.style.marginRight = 3f;
                dash.style.flexShrink = 0f;
                Ui.SetRadius(dash, 1.5f);
                Paint.Bg(dash, i == now ? Role.Accent : Role.Off);
                if(i != now) dash.style.opacity = 0.7f;
                line.Add(dash);
            }
        }
        Update();
        Ui.Every(row, 200, Update);
    }

    private static void Card(VisualElement card, Sizes sz) {
        bool titled = card.childCount == 3 && card[1].style.height.value.value == sz.Line;
        VisualElement body = card[card.childCount - 1];
        card.AddToClassList(Group);
        Ui.SetBorderWidth(card, 0f);
        if(titled) seen.Add(card[0]);   // a heading, not a row
        if(body.ClassListContains(Panel)) {
            card.style.backgroundColor = PanelFill;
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
