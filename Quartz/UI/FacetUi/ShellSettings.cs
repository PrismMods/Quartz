using Facet;
using Quartz.Core;
using Quartz.IO;
using Quartz.Prism;
using Quartz.Localization;
using Quartz.UI.Nav;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
/// <summary>
/// The menu's Settings page: Quartz's own settings in cards.
/// </summary>
internal static partial class ShellSettings {
    private static CoreSettings C => MainCore.Conf;

    internal static void Build(VisualElement p) {
        Controls.PageHeader(p, "SETTINGS", null, o => o.Id = "menu-header");
        Language(Card(p, null, o => o.Id = "menu-settings-LANGUAGE"));   // one row, which names itself
        Menu(Card(p, "OVERLAYER"));
        Appearance(Card(p, "MENU_GROUP_APPEARANCE"));
        UpdatesCard(p);
        NetworkCard(p);
        FontCards(p);
    }

    private static VisualElement Card(VisualElement p, string title, Action<CardOptions> more = null) => QuartzShell.SettingsCard(p, title, more);

    private static void Save() => MainCore.ConfMgr.RequestSave();

    private static void Switch(VisualElement card, string key, Func<bool> get, Action<bool> set, string tooltip = null) =>
        Controls.Toggle(card, key, QuartzShell.Writes(get, set), o => {
            o.Id = key;
            o.Tooltip = tooltip;
        });

    private static void Menu(VisualElement card) {
        Switch(card, "SHOW_OVERLAYER_PANEL_AT_STARTUP", () => C.ShowOnStartup, v => {
            C.ShowOnStartup = v;
            Save();
        });
        Switch(card, "BLOCK_INPUTS_WHILE_MENU_OPEN", () => C.BlockInputsWhileMenuOpen, v => {
            C.BlockInputsWhileMenuOpen = v;
            Save();
            if(QuartzShell.Surface != null) QuartzShell.Surface.BlocksGameInput = v;   // this window too, now
        });
        Controls.Key(card, "PRISM_MENU_HOTKEY", QuartzShell.Writes(() => ((KeyCode)C.ToggleKey).ToString(), SetKey), o => {
            o.Id = "PRISM_MENU_HOTKEY";
            o.Capture = done => KeyCaptureService.Start(k => done(k == KeyCode.None ? null : k.ToString()), null);
            o.CancelCapture = KeyCaptureService.Cancel;
        });
        ClassicRows.Dropdown(card, "PRISM_MENU_MODIFIER", QuartzShell.Writes(() => C.ToggleModifier, m => UICore.TrySetMenuHotkey(m, C.ToggleKey)), o => {
            o.Id = "PRISM_MENU_MODIFIER";
            o.Items = ["PRISM_MODIFIER_NONE", .. new[] { Keybind.KeyModifier.Ctrl, Keybind.KeyModifier.Alt, Keybind.KeyModifier.Shift, Keybind.KeyModifier.Cmd }
                .Select(Keybind.ModifierName)];
        });
        ShellRows.PadText(ShellRows.Paragraph(card, "TOGGLE_BIND_HINT"));
        Switch(card, "EDIT_WHILE_POWERED_OFF", () => C.EditWhilePoweredOff, v => {
            C.EditWhilePoweredOff = v;
            Save();
        });
    }

    // A capture cancelled (Escape, or another row took it) hands back no name: nothing to write.
    private static void SetKey(string name) {
        if(string.IsNullOrEmpty(name)) return;
        UICore.TrySetMenuHotkey(C.ToggleModifier, Enum.TryParse(name, out KeyCode key) ? (int)key : 0);
    }

    private static void Appearance(VisualElement card) {
        Control<float> scale = ShellRows.Fit(Controls.Slider(card, "UI_SCALE", QuartzShell.Writes(() => C.UIScale, v => {
            C.UIScale = v;
            // An undo or redo applies here: it raises the slider's commit only while the row is on a panel, not with its page switched away.
            if(History.Applying) ApplyScale(v);
        }), o => {
            o.Id = "UI_SCALE";
            o.Min = 0.8f;
            o.Max = 1.6f;
            o.Step = 0.01f;
            o.Format = "0.00 x";
        }));
        // At the end of a change, as the classic slider does: rescaling every step of a drag would move the track under the pointer.
        scale.Committed += v => { if(!History.Applying) ApplyScale(v); };   // an undo applied it as it wrote
        QuartzShell.ScrollSpeedRow(card, QuartzShell.Writes(() => C.ScrollSpeed, v => {
            C.ScrollSpeed = v;
            Save();
        }));
        // PrismLib's, shared by every Prism window: only where PrismLib is. Then the animation duration Prism · Settings holds,
        // which needs PrismLib.dll as well.
        if(PrismBridge.Available) QuartzShell.SmoothRow(card, QuartzShell.Writes(() => PrismBridge.SmoothScroll, v => PrismBridge.SmoothScroll = v));
        QuartzShell.PrismLinkRow(card, PrismBridge.OpenPrismSettings, () => PrismBridge.Available && PrismBridge.UiAvailable);
        ShellRows.Fit(Controls.Slider(card, "WINDOW_OPACITY", QuartzShell.Writes(() => C.PanelOpacity * 100f, v => {
            C.PanelOpacity = Mathf.Clamp01(v / 100f);
            Save();
            QuartzShell.ApplyLook();
        }), o => {
            o.Id = "WINDOW_OPACITY";
            o.Min = 20f;
            o.Max = 100f;
            o.Step = 1f;
            o.Format = "0'%'";
            o.Tooltip = "DESC_WINDOW_OPACITY";
        }));
        QuartzShell.SidebarRow(card);
        Switch(card, "CREDITS_ANIMATION", () => C.CreditsAnimation, v => {
            C.CreditsAnimation = v;
            Save();
        }, "DESC_CREDITS_ANIMATION");
        Controls.Colour(card, "ACCENT_COLOR", QuartzShell.Writes(() => C.GetAccentColor(), c => {
            C.SetAccentColor(c);
            UIColors.ApplyAccent(C.GetAccentColor());   // every Facet and Prism window recolours
            Save();
        }), o => {
            o.Id = "ACCENT_COLOR";
            o.Tooltip = "DESC_ACCENT_COLOR";
        });
    }

    // Saved, and the window rescaled.
    private static void ApplyScale(float v) {
        C.UIScale = v;
        Save();
        QuartzShell.ApplyLook();
    }

    private static void Language(VisualElement card) {
        string[] langs = LanguageActions.Languages();
        Control<int> pick = ClassicRows.Dropdown(card, "LANGUAGE", QuartzShell.Writes(() => Array.IndexOf(langs, MainCore.Tr.Language), i => {
            if(i >= 0 && i < langs.Length) LanguageActions.Apply(langs[i]);
        }), o => {
            o.Id = "LANGUAGE";
            o.Items = [.. langs.Select(LanguageActions.LanguageName)];
        });
        Button reload = Controls.Action(card, "", "RELOAD", () => LanguageActions.Reload(null), o => o.Id = "RELOAD");
        if(pick?.Root is { } row && reload != null) ShellRows.Join(row, reload);   // on the picker's row, after it
    }
}
