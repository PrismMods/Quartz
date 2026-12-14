using Quartz.Core;
using Quartz.Overlay;
using Quartz.Resource;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using TMPro;
using UnityEngine;
namespace Quartz.Features.SongTitle;
public static class PageSongTitle {
    public static void AppendTo(Transform content) {
        SongTitleOverlay.EnsureConf();
        SongTitleSettings conf = SongTitleOverlay.Conf;
        SongTitleSettings def = new();
        void Save() => SongTitleOverlay.Save();
        void Apply() => SongTitleOverlay.Apply();
        void ApplyShadow() => SongTitleOverlay.ApplyShadow();
        GenerateUI.CollapsibleSection sec = GenerateUI.Collapsible(content, "Song Title", startExpanded: false);
        UIInput fmt = GenerateUI.Input(
            GenerateUI.Row(sec.Body),
            def.Format,
            conf.Format,
            v => { conf.Format = v; Save(); },
            "Format — use {artist} and {title}",
            MainCore.Spr.Get(UISprite.Text128),
            "songtitle_format"
        );
        fmt.InputField.characterLimit = 80;
        GenerateUI.ToggleTip(
            sec.Body,
            def.StripFormatting,
            conf.StripFormatting,
            v => { conf.StripFormatting = v; Save(); },
            "Strip Rich Text",
            "songtitle_strip",
            "Remove rich text tags (size, color, ...) and line breaks from the title."
        );
        OverlayAnchors.Dropdown(sec.Body, OverlayAnchors.Parse(conf.Anchor), conf.AnchorClosest,
            SongTitleOverlay.SetAnchor, v => { conf.AnchorClosest = v; SongTitleOverlay.Save(); }, "songtitle_anchor");
        OverlayFontPicker.Dropdown(sec.Body, SongTitleOverlay.FontKey, "songtitle_font");
        GenerateUI.SnapSlider(sec.Body, "Font Size", "songtitle_fontsize",
            def.FontSize, 12f, 120f, conf.FontSize, "0 px", 1f,
            v => conf.FontSize = v, Apply, Save);
        GenerateUI.SnapSlider(sec.Body, "Master Size", "songtitle_master",
            def.MasterSize, 0.25f, 3f, conf.MasterSize, "0.00 x", 0.01f,
            v => conf.MasterSize = v, Apply, Save);
        GenerateUI.ColorPicker(
            GenerateUI.Row(sec.Body),
            def.GetColor(),
            conf.GetColor(),
            c => { conf.SetColor(c); Apply(); },
            c => { conf.SetColor(c); Apply(); Save(); },
            "Text Color",
            "songtitle_color"
        );
        UIToggle shadow = GenerateUI.Toggle(
            GenerateUI.Row(sec.Body),
            def.ShadowEnabled,
            conf.ShadowEnabled,
            v => { conf.ShadowEnabled = v; ApplyShadow(); Save(); },
            "Shadow",
            "songtitle_shadow"
        );
        UISlider shadow0 = GenerateUI.SnapSlider(sec.Body, "Shadow X", "songtitle_shadow_x",
            def.ShadowX, -10f, 10f, conf.ShadowX, "0.0 px", 0.1f,
            v => conf.ShadowX = v, ApplyShadow, Save);
        UISlider shadow1 = GenerateUI.SnapSlider(sec.Body, "Shadow Y", "songtitle_shadow_y",
            def.ShadowY, -10f, 10f, conf.ShadowY, "0.0 px", 0.1f,
            v => conf.ShadowY = v, ApplyShadow, Save);
        UISlider shadow2 = GenerateUI.SnapSlider(sec.Body, "Shadow Softness", "songtitle_shadow_soft",
            def.ShadowSoftness, 0f, 20f, conf.ShadowSoftness, "0.0 px", 0.1f,
            v => conf.ShadowSoftness = v, ApplyShadow, Save);
        UIColorPicker shadow3 = GenerateUI.ColorPicker(
            GenerateUI.Row(sec.Body),
            def.GetShadowColor(),
            conf.GetShadowColor(),
            c => { conf.SetShadowColor(c); ApplyShadow(); },
            c => { conf.SetShadowColor(c); ApplyShadow(); Save(); },
            "Shadow Color",
            "songtitle_shadow_color"
        );
        shadow.Dims(shadow0, shadow1, shadow2, shadow3);
        GenerateUI.Button(
            GenerateUI.Row(sec.Body),
            () => SongTitleOverlay.ResetPosition(),
            "Reset Position",
            "songtitle_resetpos"
        ).SetSecondary();
    }
    public static void Create(RectTransform parent) =>
        AppendTo(Quartz.UI.Factory.PageFactory.CreateScrollablePage(parent));
}
