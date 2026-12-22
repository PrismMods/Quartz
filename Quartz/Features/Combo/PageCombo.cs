using Quartz.Core;
using Quartz.Features.Interop;
using Quartz.Overlay;
using Quartz.Resource;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using TMPro;
using UnityEngine;
namespace Quartz.Features.Combo;
internal static class PageCombo {
    public static void AppendTo(Transform content) {
        ComboOverlay.EnsureConf();
        ComboSettings conf = ComboOverlay.Conf;
        ComboSettings def = new();
        void Save() => ComboOverlay.Save();
        void Apply() => ComboOverlay.Apply();
        void ApplyCaptionShadow() => ComboOverlay.ApplyCaptionShadow();
        void ApplyCountShadow() => ComboOverlay.ApplyCountShadow();
        var sec = GenerateUI.FlatSection(content, "Combo");
        GenerateUI.ToggleTip(
            sec.Body,
            def.CountAuto,
            conf.CountAuto,
            v => { conf.CountAuto = v; Save(); },
            "Combo Counts Auto Hits",
            "combo_auto",
            "Count auto-hit judgements (e.g. holds/repeats) toward the combo, not just manual key presses."
        );
        GenerateUI.DropDown(
            GenerateUI.Row(sec.Body),
            def.BreakCondition,
            conf.BreakCondition,
            ComboRule.AllBreakConditions,
            BreakConditionName,
            v => { conf.BreakCondition = v; Save(); },
            "combo_break",
            260f,
            "Break Combo On"
        ).Rect.AddToolTip(
            "DESC_COMBO_BREAK",
            "Choose which judgement breaks the combo. Hits better than this keep building the combo. XPerfect Combo (X Only) overrides this while active."
        );
        if(XPerfectBridge.Installed) {
            GenerateUI.ToggleTip(
                sec.Body,
                def.XPerfectComboEnabled,
                conf.XPerfectComboEnabled,
                v => { conf.XPerfectComboEnabled = v; Apply(); Save(); },
                "XPerfect Combo (X Only)",
                "combo_xperfect",
                "Count only dead-center X perfects toward the combo when the XPerfect mod is active. The caption becomes \"XCombo\"."
            );
        }
        OverlayAnchors.Dropdown(sec.Body, OverlayAnchors.Parse(conf.Anchor), conf.AnchorClosest,
            ComboOverlay.SetAnchor, v => { conf.AnchorClosest = v; ComboOverlay.Save(); }, "combo_anchor");
        OverlayFontPicker.Dropdown(sec.Body, ComboOverlay.FontKey, "combo_font");
        GenerateUI.SnapSlider(sec.Body, "Font Size", "combo_fontsize",
            def.FontSize, 24f, 120f, conf.FontSize, "0 px", 1f,
            v => conf.FontSize = v, Apply, Save);
        GenerateUI.SnapSlider(sec.Body, "Master Size", "combo_master_size",
            def.MasterSize, 0.25f, 3f, conf.MasterSize, "0.00 x", 0.01f,
            v => conf.MasterSize = v, Apply, Save);
        GenerateUI.Localize(GenerateUI.AddTextH1(GenerateUI.Row(sec.Body)), "HEADING_LABEL", "Label");
        GenerateUI.Toggle(
            GenerateUI.Row(sec.Body),
            def.ShowCaption,
            conf.ShowCaption,
            v => { conf.ShowCaption = v; Apply(); Save(); },
            "Show Caption",
            "combo_caption"
        );
        UIInput caption = GenerateUI.Input(
            GenerateUI.Row(sec.Body),
            def.CaptionText,
            conf.CaptionText,
            v => { conf.CaptionText = v; Apply(); Save(); },
            "Caption Label",
            MainCore.Spr.Get(UISprite.Text128),
            "combo_captiontext"
        );
        caption.InputField.characterLimit = 24;
        GenerateUI.SnapSlider(sec.Body, "Caption Size", "combo_caption_size",
            def.CaptionScale, 0.1f, 1.5f, conf.CaptionScale, "0.00 x", 0.01f,
            v => conf.CaptionScale = v, Apply, Save);
        GenerateUI.SnapSlider(sec.Body, "Caption Offset", "combo_captionoffset",
            def.CaptionOffsetY, -200f, 200f, conf.CaptionOffsetY, "0 px", 1f,
            v => conf.CaptionOffsetY = v, Apply, Save);
        UIToggle captionShadow = GenerateUI.Toggle(
            GenerateUI.Row(sec.Body),
            def.CaptionShadowEnabled,
            conf.CaptionShadowEnabled,
            v => { conf.CaptionShadowEnabled = v; ApplyCaptionShadow(); Save(); },
            "Caption Shadow",
            "combo_caption_shadow_enabled"
        );
        UISlider captionShadow0 = GenerateUI.SnapSlider(sec.Body, "Caption Shadow X", "combo_caption_shadow_x",
            def.CaptionShadowX, -10f, 10f, conf.CaptionShadowX, "0.0 px", 0.1f,
            v => conf.CaptionShadowX = v, ApplyCaptionShadow, Save);
        UISlider captionShadow1 = GenerateUI.SnapSlider(sec.Body, "Caption Shadow Y", "combo_caption_shadow_y",
            def.CaptionShadowY, -10f, 10f, conf.CaptionShadowY, "0.0 px", 0.1f,
            v => conf.CaptionShadowY = v, ApplyCaptionShadow, Save);
        UISlider captionShadow2 = GenerateUI.SnapSlider(sec.Body, "Caption Shadow Softness", "combo_caption_shadow_softness",
            def.CaptionShadowSoftness, 0f, 20f, conf.CaptionShadowSoftness, "0.0 px", 0.1f,
            v => conf.CaptionShadowSoftness = v, ApplyCaptionShadow, Save);
        UIColorPicker captionShadow3 = GenerateUI.ColorPicker(
            GenerateUI.Row(sec.Body),
            def.GetCaptionShadowColor(),
            conf.GetCaptionShadowColor(),
            c => { conf.SetCaptionShadowColor(c); ApplyCaptionShadow(); },
            c => { conf.SetCaptionShadowColor(c); ApplyCaptionShadow(); Save(); },
            "Caption Shadow Color",
            "combo_caption_shadow_color"
        );
        captionShadow.Dims(captionShadow0, captionShadow1, captionShadow2, captionShadow3);
        GenerateUI.Localize(GenerateUI.AddTextH1(GenerateUI.Row(sec.Body)), "HEADING_COUNT", "Count");
        GenerateUI.SnapSlider(sec.Body, "Thickness", "combo_count_thickness",
            def.CountThickness, -0.5f, 0.5f, conf.CountThickness, "0.00", 0.01f,
            v => conf.CountThickness = v, Apply, Save);
        UIToggle countShadow = GenerateUI.Toggle(
            GenerateUI.Row(sec.Body),
            def.CountShadowEnabled,
            conf.CountShadowEnabled,
            v => { conf.CountShadowEnabled = v; ApplyCountShadow(); Save(); },
            "Count Shadow",
            "combo_count_shadow_enabled"
        );
        UISlider countShadow0 = GenerateUI.SnapSlider(sec.Body, "Count Shadow X", "combo_count_shadow_x",
            def.CountShadowX, -10f, 10f, conf.CountShadowX, "0.0 px", 0.1f,
            v => conf.CountShadowX = v, ApplyCountShadow, Save);
        UISlider countShadow1 = GenerateUI.SnapSlider(sec.Body, "Count Shadow Y", "combo_count_shadow_y",
            def.CountShadowY, -10f, 10f, conf.CountShadowY, "0.0 px", 0.1f,
            v => conf.CountShadowY = v, ApplyCountShadow, Save);
        UISlider countShadow2 = GenerateUI.SnapSlider(sec.Body, "Count Shadow Softness", "combo_count_shadow_softness",
            def.CountShadowSoftness, 0f, 20f, conf.CountShadowSoftness, "0.0 px", 0.1f,
            v => conf.CountShadowSoftness = v, ApplyCountShadow, Save);
        UIColorPicker countShadow3 = GenerateUI.ColorPicker(
            GenerateUI.Row(sec.Body),
            def.GetCountShadowColor(),
            conf.GetCountShadowColor(),
            c => { conf.SetCountShadowColor(c); ApplyCountShadow(); },
            c => { conf.SetCountShadowColor(c); ApplyCountShadow(); Save(); },
            "Count Shadow Color",
            "combo_count_shadow_color"
        );
        countShadow.Dims(countShadow0, countShadow1, countShadow2, countShadow3);
        GenerateUI.Localize(GenerateUI.AddTextH1(GenerateUI.Row(sec.Body)), "HEADING_ANIMATION", "Animation");
        GenerateUI.Toggle(
            GenerateUI.Row(sec.Body),
            def.NoPopAnim,
            conf.NoPopAnim,
            v => { conf.NoPopAnim = v; Save(); },
            "No Pop Animation",
            "combo_nopop"
        );
        GenerateUI.SnapSlider(sec.Body, "Pulse Duration", "combo_pulse_duration",
            def.PulseDuration, 0f, 1f, conf.PulseDuration, "0.00 s", 0.01f,
            v => conf.PulseDuration = v, null, Save);
        GenerateUI.DropDown(GenerateUI.Row(sec.Body), def.PulseOrigin, conf.PulseOrigin, PulseOrigins, PulseOriginName,
            v => { conf.PulseOrigin = v; Save(); }, "combo_pulse_origin", 260f, "Pulse From");
        GenerateUI.SnapSlider(sec.Body, "Pop Share", "combo_pop_share",
            def.PopShare, 0f, 1f, conf.PopShare, "0.00", 0.01f,
            v => conf.PopShare = v, null, Save).Rect.AddToolTip(
            "DESC_COMBO_POP_SHARE",
            "Part of Pulse Duration spent growing; the rest settles back. 0 = jump to full size instantly.");
        GenerateUI.DropDown(GenerateUI.Row(sec.Body), def.PopEase, conf.PopEase, ComboEase.Names, n => n,
            v => { conf.PopEase = v; Save(); }, "combo_pop_ease", 260f, "Pop Ease");
        GenerateUI.DropDown(GenerateUI.Row(sec.Body), def.SettleEase, conf.SettleEase, ComboEase.Names, n => n,
            v => { conf.SettleEase = v; Save(); }, "combo_settle_ease", 260f, "Settle Ease");
        GenerateUI.SnapSlider(sec.Body, "Count Pulse Scale", "combo_pulse_count_scale",
            def.CountPulseScale, 0f, 1f, conf.CountPulseScale, "0.00 x", 0.01f,
            v => conf.CountPulseScale = v, null, Save);
        GenerateUI.SnapSlider(sec.Body, "Label Pulse Scale", "combo_pulse_label_scale",
            def.LabelPulseScale, 0f, 1f, conf.LabelPulseScale, "0.00 x", 0.01f,
            v => conf.LabelPulseScale = v, null, Save);
        GenerateUI.SnapSlider(sec.Body, "Label Pulse Offset Y", "combo_pulse_label_offset",
            def.LabelPulseOffsetY, 0f, 60f, conf.LabelPulseOffsetY, "0 px", 1f,
            v => conf.LabelPulseOffsetY = v, null, Save);
        GenerateUI.Localize(GenerateUI.AddTextH1(GenerateUI.Row(sec.Body)), "HEADING_COLOR", "Color");
        GenerateUI.SnapSlider(sec.Body, "Color Max Combo", "combo_colormax",
            def.ColorMax, 1f, 5000f, conf.ColorMax, "0", 1f,
            v => conf.ColorMax = Mathf.RoundToInt(v), null, Save);
        GenerateUI.ToggleTip(
            sec.Body,
            def.SolidColor,
            conf.SolidColor,
            v => { conf.SolidColor = v; Save(); },
            "Solid Color",
            "combo_solidcolor",
            "Use a single flat color instead of blending between Low and High Combo Color as the combo grows."
        );
        GenerateUI.ToggleTip(
            sec.Body,
            def.PerfectColorEnabled,
            conf.PerfectColorEnabled,
            v => { conf.PerfectColorEnabled = v; Save(); },
            "Perfect Color (at Max)",
            "combo_perfectcolor_enabled",
            "Switch to Perfect Color once the combo reaches Color Max Combo, instead of staying on High Combo Color."
        );
        GenerateUI.ColorPicker(
            GenerateUI.Row(sec.Body),
            def.GetColorLow(),
            conf.GetColorLow(),
            c => { conf.SetColorLow(c); },
            c => { conf.SetColorLow(c); Save(); },
            "Low Combo Color",
            "combo_colorlow"
        );
        GenerateUI.ColorPicker(
            GenerateUI.Row(sec.Body),
            def.GetColorHigh(),
            conf.GetColorHigh(),
            c => { conf.SetColorHigh(c); },
            c => { conf.SetColorHigh(c); Save(); },
            "High Combo Color",
            "combo_colorhigh"
        );
        GenerateUI.ColorPicker(
            GenerateUI.Row(sec.Body),
            def.GetPerfectColor(),
            conf.GetPerfectColor(),
            c => { conf.SetPerfectColor(c); },
            c => { conf.SetPerfectColor(c); Save(); },
            "Perfect Color",
            "combo_perfectcolor"
        );
        GenerateUI.Button(
            GenerateUI.Row(sec.Body),
            () => ComboOverlay.ResetPosition(),
            "Reset Position",
            "combo_resetpos"
        ).SetSecondary();
    }
    private static string BreakConditionName(ComboBreakCondition mode) => mode switch {
        ComboBreakCondition.EarlyLate => MainCore.Tr.Get("COMBO_BREAK_EARLYLATE", "Early / Late or worse"),
        ComboBreakCondition.TooEarlyLate => MainCore.Tr.Get("COMBO_BREAK_TOOEARLYLATE", "Too Early / Too Late or worse"),
        ComboBreakCondition.MissOrDeath => MainCore.Tr.Get("COMBO_BREAK_MISSORDEATH", "Miss / Death"),
        _ => MainCore.Tr.Get("COMBO_BREAK_NONPERFECT", "Non-Perfect"),
    };
    public static void Create(RectTransform parent) =>
        AppendTo(Quartz.UI.Factory.PageFactory.CreateScrollablePage(parent));
    private static readonly int[] PulseOrigins = [0, 1, 2];
    private static string PulseOriginName(int origin) => origin switch {
        1 => MainCore.Tr.Get("COMBO_ORIGIN_CENTER", "Center"),
        2 => MainCore.Tr.Get("COMBO_ORIGIN_BOTTOM", "Bottom"),
        _ => MainCore.Tr.Get("COMBO_ORIGIN_TOP", "Top"),
    };
}
