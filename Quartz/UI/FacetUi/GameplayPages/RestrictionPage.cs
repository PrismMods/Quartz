#if !IL2CPP
using Facet;
using Quartz.Features.Interop;
using Quartz.Features.Restriction;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi.GameplayPages;
/// <summary>Gameplay ▸ Judgement Restriction in the new menu, row for row as PageRestriction. A stored X-Perfect-only mode
/// without XPerfect shows as Pure Perfect and stays stored until a pick. Each section's start and end share one range; a step
/// on a section that went away is skipped.</summary>
internal static class RestrictionPage {
    private static RestrictionSettings C => Restriction.Conf;
    private static readonly RestrictionSettings Def = new();

    /// <summary>The allow tiles in the classic page's order; no Auto tile and no X Perfect variant.</summary>
    internal static readonly JudgementTiles.Row[] Rows = [
        new("JR_ALLOW_TOOEARLY", "jr_allow_tooearly", 0),
        new("JR_ALLOW_VERYEARLY", "jr_allow_veryearly", 1),
        new("JR_ALLOW_EARLYPERFECT", "jr_allow_earlyperfect", 2),
        new("JR_ALLOW_PERFECT", "jr_allow_perfect", 3),
        new("JR_ALLOW_LATEPERFECT", "jr_allow_lateperfect", 4),
        new("JR_ALLOW_VERYLATE", "jr_allow_verylate", 5),
        new("JR_ALLOW_TOOLATE", "jr_allow_toolate", 6),
        new("JR_ALLOW_MULTIPRESS", "jr_allow_multipress", 7),
        new("JR_ALLOW_MISS", "jr_allow_miss", 8),
        new("JR_ALLOW_OVERLOAD_NOFAIL", "jr_allow_overload_nofail", 9),
        new("JR_ALLOW_OVERLOAD_FAIL", "jr_allow_overload_fail", 11),
    ];

    /// <summary>The bar's tiles, early to late (PageRules.BarBits): X, + and − Perfect stand in for Perfect when x.</summary>
    internal static JudgementTiles.Row[] Bar(bool x, bool minusEarly) =>
        [.. PageRules.BarBits(x, minusEarly).Select(b => Rows.Concat(XRows).First(r => r.Bit == b))];

    /// <summary>The judgements that are not timings: Multipress, Miss and the Overloads, a tile line under the bar.</summary>
    internal static JudgementTiles.Row[] Extra => [.. Rows.Where(r => r.Bit > 6)];

    // Shown in X-Perfect-only mode, and as Custom's switches while XPerfect is shown: no classic toggle, no hotkey.
    private static readonly JudgementTiles.Row[] XRows = [
        new("JR_ALLOW_XPERFECT", null, 12),
        new("JR_ALLOW_PLUSPERFECT", null, 13),
        new("JR_ALLOW_MINUSPERFECT", null, 14),
    ];

    /// <summary>The mode the page shows (PageRules.ShownMode) and whether its bar splits Perfect into X and ±.</summary>
    internal static int Shown => PageRules.ShownMode(C.JRestrictMode, XPerfectBridge.Installed);
    internal static bool Split => Shown is 2 or 3 && XPerfectBridge.Shown;

    internal static void Build(VisualElement p) {
        Restriction.EnsureConf();
        ShellPage.Feature(p, "restriction", "SECTION_JUDGEMENT_RESTRICTION", "RESTRICTION_DESC", null, Cards);
    }

    private static void Cards(VisualElement p) {
        Action save = Restriction.Save;
        VisualElement mode = Controls.Card(p, null);
        ClassicRows.Dropdown(mode, "JR_MODE_LABEL", QuartzShell.Writes(() => PageRules.ShownMode(C.JRestrictMode, XPerfectBridge.Installed), v => {
            C.JRestrictMode = v;
            save();
        }), PageRules.RestrictModes(XPerfectBridge.Installed), m => m switch {
            0 => "JR_MODE_MIN_ACCURACY",
            1 => "JR_MODE_PURE_PERFECT",
            2 => "JR_MODE_XPURE_PERFECT",
            3 => "JR_MODE_CUSTOM",
            _ => "JR_MODE_NO_TOO_EARLY",
        }, o => {
            o.Id = "JR_MODE_LABEL";
            o.Default = Def.JRestrictMode;
        });
        ShellRows.ReleaseSlider(mode, "JR_ACC", Bind.To(() => C.JRestrictAccuracy, v => C.JRestrictAccuracy = v), 0f, 100f, 0.1f, "0.0' %'", null, save, o => {
            o.Default = Def.JRestrictAccuracy;
            o.VisibleWhen = () => C.JRestrictMode == 0;
        });
        // The bar: rebuilt per shown mode (its tiles and title change); custom mode edits the allowed mask, the others show what
        // passes, locked. Hidden in accuracy mode.
        Controls.Live(p, () => Shown * 2 + (Split ? 1 : 0), box => {
            int mode = Shown;
            bool custom = mode == 3, split = Split;
            // Custom with XPerfect shown: X, + and − Perfect are switches of their own in Perfect's place (PageRules.SplitShown).
            Func<int> mask = () => custom && split ? PageRules.SplitShown(C.JRestrictAllowedMask) : C.JRestrictAllowedMask;
            JudgementBar.Build(box, custom ? "JR_MODE_CUSTOM" : null, Bind.To(
                    () => custom ? mask() : Allowed(mode, split),
                    v => C.JRestrictAllowedMask = custom && split ? PageRules.SplitStored(v) : v),
                Def.JRestrictAllowedMask, Bar(split, XPerfectBridge.Native), Extra, save,
                b => PageRules.Blocked(Shown, mask(), b), o => o.VisibleWhen = () => C.JRestrictMode != 0, !custom);
            // What the one colour that is not a judgement's own means: the tiles say it by colour alone.
            Controls.Hook(ShellRows.Paragraph(box, "JR_LEGEND"), o => o.VisibleWhen = () => C.JRestrictMode != 0);
        });

        VisualElement card = Controls.Card(p, null);
        Controls.Hook(ShellRows.Header(card, "JR_SECTIONS"), o => o.Id = "JR_SECTIONS");
        ShellRows.Toggle(card, "JR_SECTIONS_ON", "jr_sections_on", Bind.To(() => C.JRestrictSectionsEnabled, v => C.JRestrictSectionsEnabled = v), null, save, o => {
            o.Default = Def.JRestrictSectionsEnabled;
            o.Tooltip = "DESC_JR_SECTIONS_ON";
        });
        VisualElement region = Controls.When(card, () => C.JRestrictSectionsEnabled);
        Controls.Info(region, "JR_NO_SECTIONS", () => "", (InfoOptions o) => {
            o.Id = "JR_NO_SECTIONS";
            o.VisibleWhen = () => C.JRestrictSections.Count == 0;
        });
        Controls.Repeat<JudgementSection>(region, () => C.JRestrictSections, s => ShellRows.ItemKey(s, C.JRestrictSections.IndexOf(s)), Section);
        ShellRows.Primary(Controls.Action(region, "", "JR_SECTIONS_ADD", () => {
            if(C.JRestrictSections.Count >= RestrictionSettings.MaxSections) return;
            C.JRestrictSections.Add(new JudgementSection());
            save();
            QuartzShell.Changed();   // the search index finds the new section's rows
        }, o => {
            o.Id = "JR_SECTIONS_ADD";
            o.Tooltip = "DESC_JR_SECTIONS_ADD";
            o.EnabledWhen = () => C.JRestrictSections.Count < RestrictionSettings.MaxSections;
        }));
        Controls.AfterChange(region, save);
        Control<string> message = ShellRows.Text(card, "JR_MESSAGE", Bind.To(() => C.ShownMessage, v => C.ShownMessage = v), 0, null, save, o => {
            o.Default = Def.ShownMessage;
            o.Tooltip = "DESC_JR_MESSAGE";
        });
        ShellRows.Describe(message.Root, "JR_MESSAGE_HINT");
    }

    // One section, shut, titled and numbered by its place: its range, then Remove.
    private static void Section(VisualElement box, JudgementSection s) {
        int n = C.JRestrictSections.IndexOf(s) + 1;
        VisualElement body = ShellRows.Section(box, string.Format(QuartzHost.Text("JR_SECTION", "Section {0}"), n), o => {
            o.Open = false;
            o.Id = "JR_SECTION#" + n;
        });
        // Two bars, as the classic page has: each stops at the other.
        void Edge(string key, Func<float> get, Action<float> set, float def) => Controls.Slider(body, key, QuartzShell.Writes(get, set), o => {
            o.Id = key + "#" + n;
            o.Min = 0f;
            o.Max = 100f;
            o.Step = 0.1f;
            o.Format = "0.0' %'";
            o.Default = def;
            o.UndoDocument = ShellRows.ItemDocument(s, () => C.JRestrictSections);
        });
        Edge("JRSEC_START", () => s.Start, v => s.Start = Mathf.Min(Percent(v), s.End), 0f);
        Edge("JRSEC_END", () => s.End, v => s.End = Mathf.Max(Percent(v), s.Start), 100f);
        Controls.Action(body, "", "JRSEC_REMOVE", () => {
            C.JRestrictSections.Remove(s);
            Restriction.Save();
            QuartzShell.Changed();
        }, o => o.Id = "JRSEC_REMOVE#" + n);
    }

    // The bits a fixed mode lets pass, over every bit the bar and the extra line show.
    private static int Allowed(int mode, bool split) =>
        Bar(split, XPerfectBridge.Native).Concat(Extra).Where(r => !PageRules.Blocked(mode, 0, r.Bit)).Aggregate(0, (m, r) => m | 1 << r.Bit);

    private static float Percent(float v) => Mathf.Clamp(Mathf.Round(v * 10f) / 10f, 0f, 100f);
}
#endif
