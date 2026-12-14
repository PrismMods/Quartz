using Quartz.Core;
using Quartz.Features.KeyViewer.Layout;
using Quartz.Overlay;
using Quartz.Resource;
using Quartz.UI;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.EventSystems.PointerEventData;
namespace Quartz.Features.KeyViewer;
internal static partial class PageKeyViewer {
    private const float SwatchWidth = 112f;
    private static Action AppendLook(RectTransform root, KeyViewerSettings conf) {
        KeyViewerSettings def = new();
        GenerateUI.Header(root, "3. Look", "kvq_look_header");
        GameObject swatchObj = new("KvQuickThemes");
        swatchObj.transform.SetParent(root, false);
        swatchObj.AddComponent<RectTransform>();
        GridLayoutGroup grid = swatchObj.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(SwatchWidth, 46f);
        grid.spacing = new Vector2(8f, 8f);
        grid.padding = new RectOffset(0, (int)GutterWidth, 0, 0);
        List<(KvQuickTheme Theme, Image Ring)> swatches = [];
        foreach(KvQuickTheme theme in KvQuickTheme.All) swatches.Add((theme, Swatch(swatchObj.transform, theme)));
        swatchObj.transform.AddToolTip(
            "DESC_KVQ_THEME",
            "Colors for every key: the box, its outline, its text and the rain."
        );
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
        return () => {
            string active = KvQuickActions.ThemeId;
            foreach((KvQuickTheme theme, Image ring) in swatches) ring.enabled = theme.Id == active;
            gap.SetOnlyValue(KvQuickActions.Gap, true);
            gap.SetBlocked(!KvQuickActions.HasGap, true);
            outline.Set(KvQuickActions.Outline, false);
            size.SetOnlyValue(conf.DmScale, true);
        };
    }
    private static Image Swatch(Transform parent, KvQuickTheme theme) {
        GameObject obj = new("Theme_" + theme.Id);
        obj.transform.SetParent(parent, false);
        obj.AddComponent<RectTransform>();
        Image fill = obj.AddComponent<Image>();
        fill.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        fill.type = Image.Type.Sliced;
        Color bg = KeyViewerOverlay.HexToColor(theme.Bg, 1f);
        fill.color = Color.Lerp(UIColors.ObjectBG, new Color(bg.r, bg.g, bg.b, 1f), Mathf.Clamp01(bg.a + 0.35f));
        GameObject edgeObj = new("Edge");
        edgeObj.transform.SetParent(obj.transform, false);
        RectTransform edgeRect = edgeObj.AddComponent<RectTransform>();
        edgeRect.anchorMin = Vector2.zero;
        edgeRect.anchorMax = Vector2.one;
        edgeRect.offsetMin = edgeRect.offsetMax = Vector2.zero;
        Image edge = edgeObj.AddComponent<Image>();
        edge.sprite = MainCore.Spr.Get(UISliceSprite.CircleOutline256P2048);
        edge.type = Image.Type.Sliced;
        edge.color = KeyViewerOverlay.HexToColor(theme.Border, 1f);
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
        label.color = KeyViewerOverlay.HexToColor(theme.Font, 1f);
        GenerateUI.Localize(label, "KVQ_THEME_" + theme.Id.ToUpperInvariant(), theme.Name);
        GenerateUI.FitLine(label, 12f);
        label.raycastTarget = false;
        GenerateUI.AddButton(obj, button => {
            if(button == InputButton.Left) KvQuickActions.ApplyTheme(theme);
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
