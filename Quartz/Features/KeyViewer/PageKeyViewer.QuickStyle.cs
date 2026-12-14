using Quartz.Core;
using Quartz.Features.KeyViewer.Layout;
using Quartz.Overlay;
using Quartz.Resource;
using Quartz.UI;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.EventSystems.PointerEventData;
namespace Quartz.Features.KeyViewer;
internal static partial class PageKeyViewer {
    private const float SwatchWidth = 96f;
    private static Action AppendLook(RectTransform root, KeyViewerSettings conf) {
        KeyViewerSettings def = new();
        GenerateUI.Header(root, "3. Look", "kvq_look_header");
        RectTransform swatchObj = TileGrid.Create(root, SwatchWidth, 46f, 7, GutterWidth);
        swatchObj.name = "KvQuickThemes";
        List<(KvQuickTheme Theme, Image Ring)> swatches = [];
        foreach(KvQuickTheme theme in KvQuickTheme.All) {
            KvQuickTheme captured = theme;
            swatches.Add((theme, Swatch(swatchObj.transform, theme, () => KvQuickActions.ApplyTheme(captured), out _)));
        }
        KvQuickTheme Seed() => KvQuickActions.CustomTheme
            ?? KvQuickTheme.Custom(f => (KvQuickActions.ActiveTheme ?? KvQuickTheme.All[0]).Get(f));
        Image customRing = Swatch(swatchObj.transform, KvQuickTheme.Custom(_ => null),
            () => KvQuickActions.SetCustom(Seed(), null, "custom", true), out Action<KvQuickTheme> paintCustom);
        swatchObj.transform.AddToolTip(
            "DESC_KVQ_THEME",
            "Colors for every key: the box, its outline, its text and the rain."
        );
        UIColorPicker basePicker = GenerateUI.ColorPicker(
            GenerateUI.Row(root), Color.red, BaseOf(), c => SetBase(c, false), c => SetBase(c, true), "Base Color", "kvq_base_color", false);
        basePicker.Rect.AddToolTip(
            "DESC_KVQ_BASE_COLOR",
            "Pick one color and the whole scheme is made from it: the box, outline, rain and text. Fine-tune each part below."
        );
        RectTransform customBody = GenerateUI.MakeBody(root, "KvQuickCustomColors");
        List<(string Field, UIColorPicker Picker)> customPickers = [];
        foreach((string field, string label, string id) in CustomRows) {
            bool note = field.StartsWith("note", StringComparison.Ordinal);
            string f = field;
            customPickers.Add((field, GenerateUI.ColorPicker(
                GenerateUI.Row(customBody), ThemeColor(KvQuickTheme.All[0].Get(field)), ThemeColor(Seed().Get(field)),
                c => SetField(f, c, false), c => SetField(f, c, true), label, id, !note)));
        }
        OverlayFontPicker.Dropdown(root, KeyViewerOverlay.FontKey, "keyviewer_font");
        UISlider size = GenerateUI.SnapSlider(root, "Size", "kvq_size",
            def.DmScale, 0.2f, 4f, conf.DmScale, "0.00 x", 0.01f,
            v => conf.DmScale = v, KeyViewerOverlay.Apply, KeyViewerOverlay.Save);
        size.Rect.AddToolTip("DESC_KVQ_SIZE", "How big the whole key viewer is on screen.");
        float lastGap = KvQuickActions.Gap;
        UISlider gap = GenerateUI.SnapSlider(root, "Gap Between Keys", "kvq_gap",
            5f, 0f, 30f, lastGap, "0 px", 1f,
            v => { lastGap = v; KvQuickActions.SetGap(v, false); }, null, () => KvQuickActions.SetGap(lastGap, true));
        gap.Rect.AddToolTip("DESC_KVQ_GAP", "Space between neighbouring keys. Wide keys stretch so the rows stay lined up.");
        UIToggle outline = GenerateUI.Toggle(GenerateUI.Row(root), true, KvQuickActions.Outline,
            KvQuickActions.SetOutline, "Key Outline", "kvq_outline");
        outline.Rect.AddToolTip("DESC_KVQ_OUTLINE", "Draws a border around every key.");
        void SetBase(Color c, bool final) =>
            KvQuickActions.SetCustom(KvQuickTheme.FromBase(c), KvQuickTheme.Hex(c), "base", final);
        void SetField(string field, Color c, bool final) {
            string value = field.StartsWith("note", StringComparison.Ordinal) ? KvQuickTheme.Hex(c) : KvQuickTheme.Rgba(c);
            KvQuickActions.SetCustom(Seed().With(field, value), null, "custom_" + field, final);
        }
        return () => {
            string active = KvQuickActions.ThemeId;
            foreach((KvQuickTheme theme, Image ring) in swatches) ring.enabled = theme.Id == active;
            bool custom = active == KvQuickTheme.CustomId;
            customRing.enabled = custom;
            KvQuickTheme seed = Seed();
            paintCustom(seed);
            SetQuiet(basePicker, BaseOf());
            customBody.gameObject.SetActive(custom);
            if(custom)
                foreach((string field, UIColorPicker picker) in customPickers) SetQuiet(picker, ThemeColor(seed.Get(field)));
            gap.SetOnlyValue(KvQuickActions.Gap, true);
            gap.SetBlocked(!KvQuickActions.HasGap, true);
            outline.Set(KvQuickActions.Outline, false);
            size.SetOnlyValue(conf.DmScale, true);
        };
    }
    private static readonly (string Field, string Label, string Id)[] CustomRows = [
        ("bg", "Key", "kvq_color_key"),
        ("bgPressed", "Key Pressed", "kvq_color_key_pressed"),
        ("border", "Outline", "kvq_color_outline"),
        ("borderPressed", "Outline Pressed", "kvq_color_outline_pressed"),
        ("font", "Text", "kvq_color_text"),
        ("fontPressed", "Text Pressed", "kvq_color_text_pressed"),
        ("note", "Rain", "kvq_color_rain"),
        ("note2", "Rain (Other Rows)", "kvq_color_rain_other"),
    ];
    private static Color ThemeColor(string value) => KeyViewerOverlay.HexToColor(value, 1f);
    private static Color BaseOf() {
        KvQuickTheme active = KvQuickActions.ActiveTheme;
        string hex = active?.Id == KvQuickTheme.CustomId ? KvQuickActions.BaseColor : null;
        Color c = ThemeColor(hex ?? active?.Border ?? KvQuickTheme.All[0].Border);
        c.a = 1f;
        return c;
    }
    private static void SetQuiet(UIColorPicker picker, Color c) {
        Color v = picker.Value;
        if(Mathf.Abs(v.r - c.r) + Mathf.Abs(v.g - c.g) + Mathf.Abs(v.b - c.b) + Mathf.Abs(v.a - c.a) > 0.02f) picker.Set(c, false);
    }
    private static Image Swatch(Transform parent, KvQuickTheme theme, Action onClick, out Action<KvQuickTheme> paint) {
        GameObject obj = new("Theme_" + theme.Id);
        obj.transform.SetParent(parent, false);
        obj.AddComponent<RectTransform>();
        Image fill = obj.AddComponent<Image>();
        fill.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        fill.type = Image.Type.Sliced;
        GameObject edgeObj = new("Edge");
        edgeObj.transform.SetParent(obj.transform, false);
        RectTransform edgeRect = edgeObj.AddComponent<RectTransform>();
        edgeRect.anchorMin = Vector2.zero;
        edgeRect.anchorMax = Vector2.one;
        edgeRect.offsetMin = edgeRect.offsetMax = Vector2.zero;
        Image edge = edgeObj.AddComponent<Image>();
        edge.sprite = MainCore.Spr.Get(UISliceSprite.CircleOutline256P2048);
        edge.type = Image.Type.Sliced;
        edge.raycastTarget = false;
        GameObject ringObj = new("Selected");
        ringObj.transform.SetParent(obj.transform, false);
        RectTransform ringRect = ringObj.AddComponent<RectTransform>();
        ringRect.anchorMin = Vector2.zero;
        ringRect.anchorMax = Vector2.one;
        ringRect.offsetMin = new Vector2(-4f, -4f);
        ringRect.offsetMax = new Vector2(4f, 4f);
        Image ring = ringObj.AddComponent<Image>();
        ring.sprite = MainCore.Spr.Get(UISliceSprite.CircleOutline256P2048);
        ring.type = Image.Type.Sliced;
        ring.color = UIColors.ObjectActive;
        ring.raycastTarget = false;
        ring.enabled = false;
        TextMeshProUGUI label = GenerateUI.AddText(obj.transform, true);
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 18f;
        GenerateUI.Localize(label, "KVQ_THEME_" + theme.Id.ToUpperInvariant(), theme.Name);
        GenerateUI.FitLine(label, 12f);
        label.raycastTarget = false;
        paint = t => {
            Color bg = KeyViewerOverlay.HexToColor(t.Bg, 1f);
            fill.color = Color.Lerp(UIColors.ObjectBG, new Color(bg.r, bg.g, bg.b, 1f), Mathf.Clamp01(bg.a + 0.35f));
            edge.color = KeyViewerOverlay.HexToColor(t.Border, 1f);
            label.color = KeyViewerOverlay.HexToColor(t.Font, 1f);
        };
        paint(theme);
        GenerateUI.AddButton(obj, button => {
            if(button == InputButton.Left) onClick();
        });
        return ring;
    }
    private static Action AppendRainAndCounters(RectTransform root, KeyViewerSettings conf) {
        KeyViewerSettings def = new();
        GenerateUI.Header(root, "4. Rain and Counters", "kvq_rain_header");
        UIToggle rain = GenerateUI.Toggle(GenerateUI.Row(root), def.DmNoteEffect, conf.DmNoteEffect,
            v => { conf.DmNoteEffect = v; KeyViewerOverlay.Rebuild(); KeyViewerOverlay.Save(); },
            "Note Rain", "keyviewer_dm_note");
        rain.Rect.AddToolTip("DESC_KVQ_RAIN", "A bar rises from each key while you hold it, like falling notes in reverse.");
        UISlider speed = GenerateUI.SnapSlider(root, "Rain Speed", "kvq_rain_speed",
            def.DmNoteSpeed, 10f, 1000f, conf.DmNoteSpeed, "0 px/s", 1f,
            v => conf.DmNoteSpeed = v, KeyViewerOverlay.Apply, KeyViewerOverlay.Save);
        UISlider height = GenerateUI.SnapSlider(root, "Rain Height", "kvq_rain_height",
            def.DmTrackHeight, 0f, 1000f, conf.DmTrackHeight, "0 px", 1f,
            v => conf.DmTrackHeight = v, KeyViewerOverlay.Rebuild, KeyViewerOverlay.Save);
        UIToggle counters = GenerateUI.Toggle(GenerateUI.Row(root), def.DmShowCounter, conf.DmShowCounter,
            v => { conf.DmShowCounter = v; KeyViewerOverlay.Rebuild(); KeyViewerOverlay.Save(); },
            "Press Counters", "kvq_counters");
        counters.Rect.AddToolTip("DESC_KVQ_COUNTERS", "Shows how many times you pressed each key.");
        UIToggle kps = GenerateUI.Toggle(GenerateUI.Row(root), true, KvQuickActions.StatShown("kps"),
            v => KvQuickActions.SetStatShown("kps", v), "KPS Box", "kvq_kps");
        kps.Rect.AddToolTip("DESC_KVQ_KPS", "The box showing your keys per second.");
        UIToggle total = GenerateUI.Toggle(GenerateUI.Row(root), true, KvQuickActions.StatShown("total"),
            v => KvQuickActions.SetStatShown("total", v), "Total Box", "kvq_total");
        total.Rect.AddToolTip("DESC_KVQ_TOTAL", "The box adding up every key press.");
        UIToggle outside = GenerateUI.Toggle(GenerateUI.Row(root), def.ShowOutsideGame, conf.ShowOutsideGame,
            v => { conf.ShowOutsideGame = v; KeyViewerOverlay.Save(); }, "Show Outside Gameplay", "keyviewer_showoutside");
        outside.Rect.AddToolTip(
            "DESC_KEYVIEWER_SHOWOUTSIDE",
            "Keep the key viewer visible in menus and outside of gameplay, not just while a level is playing."
        );
        return () => {
            rain.Set(conf.DmNoteEffect, false);
            speed.SetOnlyValue(conf.DmNoteSpeed, true);
            height.SetOnlyValue(conf.DmTrackHeight, true);
            counters.Set(conf.DmShowCounter, false);
            kps.Set(KvQuickActions.StatShown("kps"), false);
            kps.SetBlocked(!KvQuickActions.HasStat("kps"), true);
            total.Set(KvQuickActions.StatShown("total"), false);
            total.SetBlocked(!KvQuickActions.HasStat("total"), true);
            outside.Set(conf.ShowOutsideGame, false);
        };
    }
}
