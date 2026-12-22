#if !IL2CPP
using System.Text;
using Facet;
using Quartz.Core;
using Quartz.Features.KeyViewer;
using Quartz.Features.KeyViewer.Layout;
using Quartz.Prism;
using Quartz.UI.FacetUi.KeyViewerEditor;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi.OverlayPages;
/// <summary>
/// The classic page's Quick Setup at the top of the settings column: pick a layout, press the keys, choose a look. The layout
/// editor beside it takes the place of its preview. Every change of the layouts is one undo step of the new menu's.
/// </summary>
internal static partial class KeyViewer {
    private static readonly int[] FootChoices = [0, 2, 4, 6, 8, 10, 12, 14, 16];
    private static string status;

    private static KvDocument Doc => KvStore.Current;
    private static string T(string key) => QuartzHost.Translate(key);

    // One undo step, through the layout editor when there is one, else on the classic page's own history.
    private static void Change(string key, Action change) {
        KvQuickActions.Recorded = true;
        try {
            if(KvEditorDoor.Step(key, change)) return;
        } finally {
            KvQuickActions.Recorded = false;
        }
        change();
    }

    private static void Say(string text) {
        status = text;
        QuartzShell.Surface?.Refresh();
    }
    private static void TabLimit() => Say(string.Format(T("KEYVIEWER_EDITOR_TAB_MAX"), KvDocument.MaxCustomTabs));

    private static void Quick(VisualElement p) {
        (status, bindAt) = (null, -1);
        ShellRows.Paragraph(p, "KVQ_INTRO");
        LayoutCard(p);
        KeysCard(p);
        LookCard(p);
        RainCard(p);
        VisualElement finish = Controls.Card(p, "KVQ_FINISH_HEADER");
        ShellRows.Buttons(finish,
            new ShellRows.Btn("KVQ_ARRANGE", PrismBridge.OpenLayoutEditor, "DESC_KVQ_ARRANGE", () => PrismBridge.UiAvailable, primary: true),
            new ShellRows.Btn("KVQ_UNDO", () => {
                if(KvEditorDoor.Usable) History.Undo();
                else KvQuickActions.Undo();
            }, "DESC_KVQ_UNDO"));
    }

    // ---- 1. Layout

    private static void LayoutCard(VisualElement p) {
        VisualElement card = Controls.Card(p, "KVQ_LAYOUT_HEADER");
        int chosen = KvQuickActions.LayoutKeys(Doc, Doc.SelectedTab), current = chosen;
        string tab = Doc.SelectedTab;
        ShellRows.Info(card, "KVQ_YOUR_LAYOUT", () => KvQuickActions.LayoutKeys(Doc, Doc.SelectedTab), n => string.Format(T("KVQ_YOUR_LAYOUT"), n));
        Controls.Live(card, () => {
            int now = KvQuickActions.LayoutKeys(Doc, Doc.SelectedTab);
            if(now != current || tab != Doc.SelectedTab) (tab, current, chosen) = (Doc.SelectedTab, now, now);
            return Signature(chosen);
        }, box => {
            SortedSet<int> counts = [.. KvPresets.StyleKeys];
            if(chosen > 0) counts.Add(chosen);
            string[] hands = [.. Doc.Tabs.Where(t => !Doc.IsFootTab(t))];
            foreach(string t in hands) if(KvQuickActions.LayoutKeys(Doc, t) is > 0 and int n) counts.Add(n);
            Choices(box, "kvq-count", counts, n => string.Format(T("KVQ_KEY_COUNT"), n), chosen, "DESC_KVQ_LAYOUT_COUNT", n => {
                chosen = n;
                QuartzShell.Surface?.Refresh();
            });
            VisualElement cards = Wrap(box);
            string source = null;
            foreach(string t in hands.Where(t => KvQuickActions.LayoutKeys(Doc, t) == chosen)) {
                if(source == null || t == Doc.SelectedTab) source = t;
                Pick(cards, "kvq-layout-" + t, Doc.TabName(t), Doc.AllElements(t), t == Doc.SelectedTab, () => {
                    Change("KVQ_LAYOUT_HEADER", () => KvQuickActions.SelectLayout(t));
                    Say(string.Format(T("KVQ_LAYOUT_SELECTED"), Doc.TabName(t)));
                });
            }
            int style = KvPresets.StyleForKeys(chosen);
            string stock = StyleName(style);
            if(style != KvQuickSetup.NoStyle)
                Pick(cards, "kvq-stock", string.Format(T("KVQ_STOCK_LAYOUT"), stock), Stock(style), false, () => PickStock(style, stock));
            string from = source;
            Words.Tip(Pick(cards, "kvq-new", T("KVQ_NEW_LAYOUT"), null, false, () => {
                bool ok = false;
                Change("KVQ_NEW_LAYOUT", () => ok = style != KvQuickSetup.NoStyle ? KvQuickActions.AddLayout(style, stock) : KvQuickActions.DuplicateLayout(from));
                if(ok) Added();
                else TabLimit();
            }), "DESC_KVQ_NEW_LAYOUT");
        });
        ShellRows.Text(card, "KVQ_LAYOUT_NAME", Bind.To(() => Doc.TabName(Doc.SelectedTab), name => {
            string done = null;
            Change("KVQ_LAYOUT_NAME", () => done = KvQuickActions.RenameLayout(Doc.SelectedTab, name));
            if(done != null) Say(string.Format(T("KVQ_LAYOUT_RENAMED"), done));
        }), 0, null, null, o => {
            o.Tooltip = "DESC_KVQ_LAYOUT_NAME";
            o.Width = 160f;   // the default leaves no room for the label in this column
            o.Undoable = false;   // the step is the change's own
        });
        ShellRows.Buttons(card, new ShellRows.Btn("KVQ_LAYOUT_DELETE", () => {
            string name = Doc.TabName(Doc.SelectedTab);
            bool ok = false;
            Change("KVQ_LAYOUT_DELETE", () => ok = KvQuickActions.DeleteLayout(Doc.SelectedTab));
            Say(ok ? string.Format(T("KVQ_LAYOUT_DELETED"), name) : T("KVQ_LAYOUT_LAST"));
        }, "DESC_KVQ_LAYOUT_DELETE", null, () => Doc.HandTabCount > 1, true));
        ShellRows.PadText(Ui.Muted(card, "KVQ_FOOT_LABEL"));
        Controls.Live(card, () => KvQuickActions.FootCount, box => Choices(box, "kvq-foot", FootChoices,
            n => n == 0 ? T("KEYVIEWER_FOOT_NONE") : string.Format(T("KEYVIEWER_FOOT_COUNT"), n), KvQuickActions.FootCount, "DESC_KVQ_FOOT", n => {
                bool ok = false;
                Change("KVQ_FOOT_LABEL", () => ok = KvQuickActions.SetFootCount(n));
                if(!ok) TabLimit();
            }));
    }

    private static void PickStock(int style, string name) {
        bool customized = KvQuickActions.LayoutCustomized, ok = false;
        Change("KVQ_LAYOUT_HEADER", () => ok = KvQuickActions.PickStock(style, name));
        if(!ok) TabLimit();
        else if(customized) Added();
        else Say(string.Format(T("KVQ_LAYOUT_APPLIED"), name));
    }

    private static void Added() => Say(string.Format(T("KVQ_LAYOUT_ADDED"), Doc.TabName(Doc.SelectedTab)));

    private static string StyleName(int style) {
        int at = Array.IndexOf(KvPresets.Styles, style);
        return at < 0 ? "" : T("KEYVIEWER_STYLE_" + KvPresets.StyleKeys[at]);
    }

    private static List<KvElement> Stock(int style) {
        KvDocument scratch = KvDocument.Empty();
        try {
            KvMigration.GenerateStockTab(scratch, scratch.SelectedTab, style);
        } catch(Exception e) {
            Diag.Warn(e, "KeyViewer/MiniLayout");
        }
        return scratch.AllElements(scratch.SelectedTab);
    }

    // What the picker shows: made again when a layout's name, key count or (for the drawn ones) shape changes.
    private static string Signature(int chosen) {
        StringBuilder sig = new();
        sig.Append(MainCore.Tr.Language).Append(QuartzHost.Loads).Append('|').Append(Doc.SelectedTab).Append('|').Append(chosen);
        foreach(string t in Doc.Tabs) {
            if(Doc.IsFootTab(t)) continue;
            int count = KvQuickActions.LayoutKeys(Doc, t);
            sig.Append('|').Append(t).Append(':').Append(Doc.TabName(t)).Append(':').Append(count);
            if(count == chosen) sig.Append(':').Append(Shape(Doc.AllElements(t)));
        }
        return sig.ToString();
    }

    private static float Shape(List<KvElement> els) {
        float sum = 0f;
        foreach(KvElement e in els) sum += e.X + e.Y * 3f + e.W * 7f + e.H * 11f + (e.Hidden ? 13f : 0f);
        return sum;
    }

    // ---- 2. Keys

    // The place in BindOrder being bound, -1 while none is; one: only that key, not the ones after it.
    private static int bindAt = -1;
    private static bool bindOne;

    private static void KeysCard(VisualElement p) {
        VisualElement card = Controls.Card(p, "KVQ_KEYS_HEADER");
        Controls.Live(card, () => status ?? T("DESC_KVQ_BIND_ONE"), box => {
            Label line = ShellRows.Wrapped(Ui.Muted(box, status ?? T("DESC_KVQ_BIND_ONE"), true));
            line.name = "kvq-status";
            ShellRows.PadText(line);
        });
        Controls.Live(card, () => {
            StringBuilder sig = new();
            sig.Append(bindAt).Append('|');
            foreach(KvElement e in Shown()) sig.Append((int)e.KeyCodeValue).Append(',');
            return sig.Append(Shape(Shown())).ToString();
        }, box => {
            List<KvElement> order = KvQuickActions.BindOrder();
            // Inset, so the outer keys stop where the card's text does.
            Boxes(ShellRows.Inset(Ui.Box(box)), Shown(), 130f, (e, key) => {
                int at = order.IndexOf(e);
                if(at < 0) return;
                key.name = "kvq-key-" + at;
                key.text = e.KeyCodeValue == KeyCode.None ? T("KVQ_UNBOUND") : KeyViewerOverlay.KeyCodeShortLabel(e.KeyCodeValue);
                key.clicked += () => StartBinding(at, true);
                Paint.Select(key, at == bindAt);
            }).style.marginBottom = 2f * Theme.For(box).Sizes.Gap;
        });
        ShellRows.Buttons(card, new ShellRows.Btn("KVQ_BIND", () => {
            if(KvQuickActions.BindOrder().Count == 0) Say(T("KVQ_BIND_EMPTY"));
            else StartBinding(0, false);
        }, "DESC_KVQ_BIND", () => bindAt < 0, primary: true));
        ShellRows.Buttons(card, new ShellRows.Btn("KVQ_BIND_STOP", KeyCaptureService.Cancel, null, () => bindAt >= 0));
        // Leaving the page ends the capture: a key pressed elsewhere binds nothing.
        Ui.WhileAttached(card, null, () => { if(bindAt >= 0) KeyCaptureService.Cancel(); });
    }

    private static List<KvElement> Shown() {
        List<KvElement> els = [.. Doc.AllElements(Doc.SelectedTab)];
        if(Doc.SelectedFootTab is { } foot && Doc.HasTab(foot)) els.AddRange(Doc.AllElements(foot));
        return els;
    }

    private static void StartBinding(int at, bool one) {
        if(bindAt >= 0) KeyCaptureService.Cancel();
        (bindAt, bindOne) = (at, one);
        int count = KvQuickActions.BindOrder().Count;
        Say(one ? T("KVQ_BIND_ONE_STEP") : string.Format(T("KVQ_BIND_STEP"), at + 1, count));
        KeyCaptureService.Start(Bound, null);
    }

    // The key is found again by its place: an undo meanwhile replaces the document. KeyCode.None is Escape or a cancel.
    private static void Bound(KeyCode key) {
        int at = bindAt;
        bool one = bindOne;
        bindAt = -1;
        List<KvElement> order = KvQuickActions.BindOrder();
        if(key == KeyCode.None || at < 0 || at >= order.Count) {
            Say(T(one ? "KVQ_BIND_ONE_CANCELLED" : "KVQ_BIND_STOPPED"));
            return;
        }
        Change("KVQ_BIND", () => KvQuickActions.Bind(order[at], key));
        if(one) Say(T("KVQ_BIND_ONE_DONE"));
        else if(at + 1 < order.Count) StartBinding(at + 1, false);
        else Say(T("KVQ_BIND_DONE"));
    }

    // ---- 3. Look

    private static readonly (string Field, string Key)[] CustomRows = [
        ("bg", "KVQ_COLOR_KEY"), ("bgPressed", "KVQ_COLOR_KEY_PRESSED"), ("border", "KVQ_COLOR_OUTLINE"),
        ("borderPressed", "KVQ_COLOR_OUTLINE_PRESSED"), ("font", "KVQ_COLOR_TEXT"), ("fontPressed", "KVQ_COLOR_TEXT_PRESSED"),
        ("note", "KVQ_COLOR_RAIN"), ("note2", "KVQ_COLOR_RAIN_OTHER"),
    ];

    private static KvQuickTheme Custom() => KvQuickActions.CustomTheme
        ?? KvQuickTheme.Custom(f => (KvQuickActions.ActiveTheme ?? KvQuickTheme.All[0]).Get(f));

    private static void LookCard(VisualElement p) {
        VisualElement card = Controls.Card(p, "KVQ_LOOK_HEADER");
        Controls.Live(card, () => (KvQuickActions.ThemeId, Custom().Bg, Custom().Border, Custom().Font, MainCore.Tr.Language), box => {
            VisualElement row = Wrap(box);
            foreach(KvQuickTheme theme in KvQuickTheme.All)
                Swatch(row, theme, () => Change("KVQ_LOOK_HEADER", () => KvQuickActions.ApplyTheme(theme)));
            Swatch(row, Custom(), () => Change("KVQ_LOOK_HEADER", () => KvQuickActions.SetCustom(Custom(), null, "custom", true)));
        });
        Colour(card, "KVQ_BASE_COLOR", () => {
            KvQuickTheme active = KvQuickActions.ActiveTheme;
            Color c = KeyViewerOverlay.HexToColor((active?.Id == KvQuickTheme.CustomId ? KvQuickActions.BaseColor : null)
                ?? active?.Border ?? KvQuickTheme.All[0].Border, 1f);
            c.a = 1f;
            return c;
        }, c => KvQuickActions.SetCustom(KvQuickTheme.FromBase(c), KvQuickTheme.Hex(c), "base", true), false, null, "DESC_KVQ_BASE_COLOR");
        foreach((string field, string key) in CustomRows) {
            bool note = field.StartsWith("note", StringComparison.Ordinal);
            Colour(card, key, () => KeyViewerOverlay.HexToColor(Custom().Get(field), 1f),
                c => KvQuickActions.SetCustom(Custom().With(field, note ? KvQuickTheme.Hex(c) : KvQuickTheme.Rgba(c)), null, "custom_" + field, true),
                !note, () => KvQuickActions.ThemeId == KvQuickTheme.CustomId, null);
        }
        ShellRows.Font(card, KeyViewerOverlay.FontKey);
        Slider(card, "KEYVIEWER_DM_SCALE", () => C.DmScale, v => C.DmScale = v, Def.DmScale, 0.2f, 4f, 0.01f, "0.00 x", KeyViewerOverlay.Apply,
            tip: "DESC_KVQ_SIZE");
        float? gap = null;
        ShellRows.Slider(card, "KVQ_GAP", Bind.To(() => gap ?? KvQuickActions.Gap, v => gap = v), 0f, 30f, 1f, "0 px", null, null, o => {
            o.Default = 5f;
            o.Undoable = false;
            o.Tooltip = "DESC_KVQ_GAP";
            o.EnabledWhen = () => KvQuickActions.HasGap;
        }).Committed += v => {
            gap = null;
            Change("KVQ_GAP", () => KvQuickActions.SetGap(v, true));
        };
        Switch(card, "KVQ_OUTLINE", () => KvQuickActions.Outline, KvQuickActions.SetOutline, "DESC_KVQ_OUTLINE", null);
    }

    // ponytail: the layout takes a dragged colour or gap when it is let go, so a drag is one undo step; the row itself follows live.
    private static void Colour(VisualElement card, string key, Func<Color> get, Action<Color> set, bool alpha, Func<bool> visible, string tip) {
        Color? held = null;
        ShellRows.Colour(card, key, () => held ?? get(), c => held = c, null, null, alpha, o => {
            o.Undoable = false;
            o.VisibleWhen = visible;
            o.Tooltip = tip;
        }).Committed += c => {
            held = null;
            Change(key, () => set(c));
        };
    }

    // A theme as a key in its own colours, ringed while in use.
    private static void Swatch(VisualElement row, KvQuickTheme theme, Action click) {
        VisualElement ring = Ui.Box(row);
        ring.style.marginRight = ring.style.marginBottom = Theme.For(row).Sizes.Gap;
        Ui.SetBorderWidth(ring, 2f);
        Ui.SetRadius(ring, Theme.For(row).Sizes.Radius + 2f);
        if(theme.Id == KvQuickActions.ThemeId) Paint.Border(ring, Role.Accent);
        Button b = Ui.Btn(ring, "KVQ_THEME_" + theme.Id.ToUpperInvariant(), click);
        b.name = "kvq-theme-" + theme.Id;
        b.style.marginRight = 0f;
        b.style.minWidth = 72f;
        Words.Tip(b, "DESC_KVQ_THEME");
        Paint.Forget(b);
        Ui.SetBorderWidth(b, 2f);
        Color bg = KeyViewerOverlay.HexToColor(theme.Bg, 1f), border = KeyViewerOverlay.HexToColor(theme.Border, 1f);
        b.style.backgroundColor = Color.Lerp(Color.black, new Color(bg.r, bg.g, bg.b, 1f), Mathf.Clamp01(bg.a + 0.35f));
        b.style.borderTopColor = b.style.borderBottomColor = b.style.borderLeftColor = b.style.borderRightColor = border;
        b.style.color = KeyViewerOverlay.HexToColor(theme.Font, 1f);
    }

    // ---- 4. Rain and Counters

    private static void RainCard(VisualElement p) {
        VisualElement card = Controls.Card(p, "KVQ_RAIN_HEADER");
        Toggle(card, "KEYVIEWER_DM_NOTE", () => C.DmNoteEffect, v => C.DmNoteEffect = v, Def.DmNoteEffect, KeyViewerOverlay.Rebuild, "DESC_KVQ_RAIN");
        Slider(card, "KEYVIEWER_DM_SPEED", () => C.DmNoteSpeed, v => C.DmNoteSpeed = v, Def.DmNoteSpeed, 10f, 1000f, 1f, "0 px/s", KeyViewerOverlay.Apply);
        // The track is laid out by a rebuild: once a drag is let go, not per tick. An undo or redo rebuilds as it writes, since it raises the
        // row's commit only while the row is on a panel; the commit then skips its second rebuild.
        Slider(card, "KEYVIEWER_DM_TRACK", () => C.DmTrackHeight, v => {
            C.DmTrackHeight = v;
            if(History.Applying) KeyViewerOverlay.Rebuild();
        }, Def.DmTrackHeight, 0f, 1000f, 1f, "0 px", null).Committed += _ => { if(!History.Applying) KeyViewerOverlay.Rebuild(); };
        Toggle(card, "KEYVIEWER_DM_COUNTER", () => C.DmShowCounter, v => C.DmShowCounter = v, Def.DmShowCounter, KeyViewerOverlay.Rebuild, "DESC_KVQ_COUNTERS");
        foreach((string stat, string key) in new[] { ("kps", "KVQ_KPS"), ("total", "KVQ_TOTAL") })
            Switch(card, key, () => KvQuickActions.StatShown(stat), on => KvQuickActions.SetStatShown(stat, on), "DESC_" + key, () => KvQuickActions.HasStat(stat));
        Toggle(card, "KEYVIEWER_SHOWOUTSIDE", () => C.ShowOutsideGame, v => C.ShowOutsideGame = v, Def.ShowOutsideGame, null, "DESC_KEYVIEWER_SHOWOUTSIDE");
    }

    // A switch that rewrites the layouts.
    private static void Switch(VisualElement card, string key, Func<bool> get, Action<bool> set, string tip, Func<bool> enabled) =>
        ShellRows.Toggle(card, key, null, Bind.To(get, on => Change(key, () => set(on))), null, null, o => {
            o.Default = true;
            o.Undoable = false;
            o.Tooltip = tip;
            o.EnabledWhen = enabled;
        });

    // ---- parts

    private static VisualElement Wrap(VisualElement parent) {
        VisualElement row = Ui.Row(parent);
        row.style.flexWrap = UnityEngine.UIElements.Wrap.Wrap;
        ShellRows.Inset(row);
        row.style.marginBottom = Theme.For(row).Sizes.Gap;
        return row;
    }

    private static void Choices(VisualElement parent, string name, IEnumerable<int> values, Func<int, string> text, int on, string tip, Action<int> pick) {
        VisualElement row = Wrap(parent);
        foreach(int n in values) {
            Button b = Ui.Btn(row, text(n), () => pick(n), true);
            b.name = name + "-" + n;
            b.style.marginBottom = Theme.For(row).Sizes.Gap;
            Words.Tip(b, tip);
            Paint.Select(b, n == on);
        }
    }

    // A layout's card: its keys drawn small over its name; "+" without els.
    private static Button Pick(VisualElement row, string name, string text, List<KvElement> els, bool on, Action click) {
        Sizes sz = Theme.For(row).Sizes;
        Button b = Ui.Btn(row, "", click, true);
        b.name = name;
        b.style.width = 124f;
        b.style.height = 92f;
        b.style.marginBottom = sz.Gap;
        b.style.flexDirection = FlexDirection.Column;
        VisualElement area = Ui.Box(b);
        area.pickingMode = PickingMode.Ignore;
        area.style.flexGrow = 1f;
        area.style.justifyContent = Justify.Center;
        if(els != null) Boxes(area, els, 48f, null);
        else {
            Label plus = Ui.Text(area, "+", 2f * sz.Title, Role.TextMuted, true);
            plus.style.unityTextAlign = TextAnchor.MiddleCenter;
            plus.pickingMode = PickingMode.Ignore;
        }
        Label l = Ui.Text(b, text, sz.Small, Role.Text, true);
        l.style.unityTextAlign = TextAnchor.MiddleCenter;
        l.style.overflow = Overflow.Hidden;
        l.style.textOverflow = TextOverflow.Ellipsis;
        l.pickingMode = PickingMode.Ignore;
        Paint.Select(b, on);
        return b;
    }

    // The keys and stats of a layout in their places, as wide as the parent allows and at most height px tall. dress, when given,
    // gets each as a button. The padding is a share of the width, which keeps the layout's shape at any width.
    private static VisualElement Boxes(VisualElement parent, List<KvElement> all, float height, Action<KvElement, Button> dress) {
        VisualElement outer = Ui.Box(parent);
        outer.style.alignSelf = Align.Center;
        outer.style.width = Length.Percent(100f);
        outer.pickingMode = PickingMode.Ignore;
        List<KvElement> els = [.. all.Where(e => !e.Hidden && e.Kind is KvElementKind.Key or KvElementKind.Stat)];
        if(els.Count == 0) return outer;
        float x = els.Min(e => e.X), y = els.Min(e => e.Y);
        float w = Mathf.Max(1f, els.Max(e => e.X + e.W) - x), h = Mathf.Max(1f, els.Max(e => e.Y + e.H) - y);
        outer.style.maxWidth = height * w / h;
        VisualElement fit = Ui.Box(outer);
        fit.pickingMode = PickingMode.Ignore;
        fit.style.paddingTop = Length.Percent(100f * h / w);
        foreach(KvElement e in els) {
            VisualElement box;
            if(dress == null) {
                box = Ui.Box(fit);
                box.pickingMode = PickingMode.Ignore;
                Paint.Bg(box, e.Kind == KvElementKind.Key ? Role.Text : Role.TextMuted);
                box.style.opacity = e.Kind == KvElementKind.Key ? 0.75f : 0.4f;
            } else {
                Button b = Ui.Btn(fit, "", null, true);
                Ui.SetPadding(b, 0f);
                b.style.marginRight = 0f;
                b.style.unityTextAlign = TextAnchor.MiddleCenter;
                b.style.fontSize = Theme.For(b).Sizes.Small * 0.85f;
                b.style.overflow = Overflow.Hidden;
                b.SetEnabled(e.Kind == KvElementKind.Key);
                dress(e, b);
                box = b;
            }
            box.style.position = Position.Absolute;
            box.style.minWidth = box.style.minHeight = 0f;
            box.style.left = Length.Percent(100f * (e.X - x) / w);
            box.style.top = Length.Percent(100f * (e.Y - y) / h);
            box.style.width = Length.Percent(98f * e.W / w);
            box.style.height = Length.Percent(96f * e.H / h);
        }
        return outer;
    }
}
#endif
