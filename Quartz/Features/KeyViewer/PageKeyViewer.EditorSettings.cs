using Quartz.Core;
using Quartz.Features.KeyViewer.Layout;
using Quartz.Resource;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
using Quartz.Features.KeyViewer.Editor;
namespace Quartz.Features.KeyViewer;
internal static partial class PageKeyViewer {
    private static Action AppendEditorSettings(
        RectTransform body, KeyViewerSettings conf, KvCanvas canvas, Action refreshTabs
    ) {
        KeyViewerSettings def = new();
        KvWidgets.Header(body, "KEYVIEWER_EDITOR_TAB_NAME", "Tab Name");
        UIInput tabName = KvWidgets.Input(
            GenerateUI.Row(body), "", KvStore.Current.TabName(canvas.Tab),
            static _ => { }, "Name", MainCore.Spr.Get(UISprite.Text128),
            "keyviewer_editor_tab_name_ph"
        );
        tabName.InputField.onEndEdit.AddListener(raw => {
            KvDocument doc = KvStore.Current;
            canvas.PushHistory();
            string result = doc.RenameTab(canvas.Tab, raw);
            tabName.InputField.SetTextWithoutNotify(result ?? doc.TabName(canvas.Tab));
            if(result == null) return;
            refreshTabs();
            canvas.Mutated();
        });
        SettingsHeader(body, true, "Display", "kvs_display_header");
        UIToggle showOutside = DmToggle(
            body, true,
            def.ShowOutsideGame,
            conf.ShowOutsideGame,
            v => { conf.ShowOutsideGame = v; KeyViewerOverlay.Save(); },
            "Show Outside Gameplay",
            "keyviewer_showoutside"
        );
        showOutside.Rect.AddToolTip(
            "DESC_KEYVIEWER_SHOWOUTSIDE",
            "Keep the key viewer visible in menus and outside of gameplay, not just while a level is playing."
        );
        Action refreshDisplay = AppendDisplayTuning(body, conf, compact: true);
        AppendPlacement(body, conf, compact: true);
        SettingsHeader(body, true, "Rain", "kvs_rain_header");
        Action refreshRain = AppendRainTuning(body, conf, compact: true);
        Action refreshGhostRainDots = AppendGhostRainDots(body, conf, def, compact: true);
        SettingsHeader(body, true, "Counters", "kvs_counters_header");
        UIToggle showCounter = DmToggle(
            body, true,
            def.DmShowCounter,
            conf.DmShowCounter,
            v => { conf.DmShowCounter = v; KeyViewerOverlay.Rebuild(); KeyViewerOverlay.Save(); },
            "Show Counter",
            "keyviewer_dm_counter"
        );
        AppendResetCounts(body, true);
        SettingsHeader(body, true, "Advanced Settings", "kvs_advanced_header");
        Action refreshExpert = AppendExpert(body, conf, compact: true);
        return () => {
            tabName.InputField.SetTextWithoutNotify(KvStore.Current.TabName(canvas.Tab));
            showOutside.Set(conf.ShowOutsideGame, false);
            showCounter.Set(conf.DmShowCounter, false);
            refreshDisplay();
            refreshRain();
            refreshGhostRainDots();
            refreshExpert();
        };
    }
    private static Action AppendAdvancedSettings(RectTransform body, KeyViewerSettings conf) {
        KeyViewerSettings def = new();
        GenerateUI.WrapGrow(GenerateUI.AddLocalizedMutedText(
            GenerateUI.Row(body, 30f), "KVQ_ADVANCED_NOTE",
            "Fine-tuning most players never need. Everything here keeps working the same in the layout editor.",
            16f, 0.55f
        ));
        SettingsHeader(body, false, "Display", "kvs_display_header");
        Action refreshDisplay = AppendDisplayTuning(body, conf, compact: false);
        AppendPlacement(body, conf, compact: false);
        SettingsHeader(body, false, "Rain", "kvs_rain_header");
        Action refreshRain = AppendRainTuning(body, conf, compact: false);
        Action refreshGhostRainDots = AppendGhostRainDots(body, conf, def, compact: false);
        SettingsHeader(body, false, "Counters", "kvs_counters_header");
        AppendResetCounts(body, false);
        Action refreshExpert = AppendExpert(body, conf, compact: false);
        return () => {
            refreshDisplay();
            refreshRain();
            refreshGhostRainDots();
            refreshExpert();
        };
    }
    private static Action AppendExpert(RectTransform body, KeyViewerSettings conf, bool compact) {
        KeyViewerSettings def = new();
        SettingsHeader(body, compact, "Timing", "kvs_timing_header");
        Action refreshTiming = AppendTimingTuning(body, conf, compact);
        UIToggle syncLimiter = DmSyncLimiter(body, conf, def, compact);
        SettingsHeader(body, compact, "Hide Your Pattern (Tabub)", "kvs_tabub_header");
        Action refreshTabub = AppendTabub(body, conf, compact);
        SettingsHeader(body, compact, "Custom CSS", "kvs_css_header");
        Action refreshCss = AppendDmCss(body, conf, compact);
        Action refreshJs = AppendJsPlugins(body, conf, compact);
        return () => {
            refreshTiming();
            syncLimiter?.Set(conf.SyncToKeyLimiter, false);
            refreshTabub();
            refreshCss();
            refreshJs();
        };
    }
    private static void AppendPlacement(RectTransform body, KeyViewerSettings conf, bool compact) {
        int anchor = conf.DmAnchorClosest ? Quartz.Overlay.OverlayAnchors.Closest : conf.DmAnchor;
        void OnAnchor(int v) {
            conf.DmAnchorClosest = v == Quartz.Overlay.OverlayAnchors.Closest;
            if(conf.DmAnchorClosest) {
                KeyViewerOverlay.Save();
                Quartz.UI.Utility.Reorganizer.SnapAllAnchors();
            }
            else KeyViewerOverlay.SetAnchor((Quartz.Overlay.OverlayAnchor)v);
        }
        UIDropDown<int> dropdown = compact
            ? KvWidgets.DropDown(GenerateUI.Row(body), Quartz.Overlay.OverlayAnchors.Closest, anchor,
                Quartz.Overlay.OverlayAnchors.WithClosest, Quartz.Overlay.OverlayAnchors.ClosestName, OnAnchor,
                "Anchor", "keyviewer_anchor")
            : GenerateUI.DropDown(GenerateUI.Row(body), Quartz.Overlay.OverlayAnchors.Closest, anchor,
                Quartz.Overlay.OverlayAnchors.WithClosest, Quartz.Overlay.OverlayAnchors.ClosestName, OnAnchor,
                "keyviewer_anchor", 0f, "Anchor");
        dropdown.Rect.AddToolTip(
            "DESC_KVQ_ANCHOR",
            "Which screen corner or edge the key viewer stays pinned to when the window size changes. Closest picks it for you."
        );
        DmButton(
            body, compact,
            () => KeyViewerOverlay.ResetPosition(),
            "Reset Position",
            "keyviewer_resetpos"
        ).SetSecondary();
    }
    private static void AppendResetCounts(RectTransform body, bool compact) {
        UIButton reset = DmButton(
            body, compact,
            null,
            "Reset Counts",
            "keyviewer_resetcounts"
        );
        HoldToConfirm.Attach(reset, KeyViewerOverlay.ResetCounts);
        reset.SetSecondary().Rect.AddToolTip(
            "DESC_KEYVIEWER_RESETCOUNTS",
            "Clears every per-key press counter and the total."
        );
    }
    private static Action AppendTabub(RectTransform body, KeyViewerSettings conf, bool compact) {
        KeyViewerSettings def = new();
        UIToggle tabub = DmToggle(
            body, compact,
            def.TabubEnabled,
            conf.TabubEnabled,
            v => { conf.TabubEnabled = v; KeyViewerOverlay.Apply(); KeyViewerOverlay.Save(); },
            "This Tabub Is Mine",
            "keyviewer_tabub"
        );
        tabub.Rect.AddToolTip(
            "DESC_KEYVIEWER_TABUB",
            "Past a point in the level, note rain stops and a picture drops over the key viewer, so nobody watching can read your tapping pattern. Presses are still counted underneath, and everything returns to normal on the next attempt."
        );
        (RectTransform percentSlot, RectTransform scaleSlot) = DmPair(body, compact);
        IValueControl tabubPercent = DmSlider(
            body, compact, "Hide Tabub From", "keyviewer_tabub_percent",
            def.TabubPercent, 0f, 100f, conf.TabubPercent, "0' %'", 1f,
            v => { conf.TabubPercent = v; KeyViewerOverlay.Apply(); }, () => KeyViewerOverlay.Save(), percentSlot
        );
        tabubPercent.Rect.AddToolTip(
            "DESC_KEYVIEWER_TABUB_PERCENT",
            "How far into the level the picture takes over. It fades in over the second leading up to this point, and fades back out over the last second of the level."
        );
        IValueControl tabubScale = DmSlider(
            body, compact, "Tabub Image Size", "keyviewer_tabub_scale",
            def.TabubScale, 0.1f, 4f, conf.TabubScale, "0.00'x'", 0.05f,
            v => { conf.TabubScale = v; KeyViewerOverlay.ApplyTabub(); }, () => KeyViewerOverlay.Save(), scaleSlot
        );
        tabubScale.Rect.AddToolTip(
            "DESC_KEYVIEWER_TABUB_SCALE",
            "Scales the picture. Drag it into place in Reorganize mode."
        );
        TextMeshProUGUI tabubStatus = GenerateUI.AddMutedText(GenerateUI.Row(body, 30f), 17f, 0.45f);
        GenerateUI.FitLine(tabubStatus, 13f);
        void RefreshTabubStatus() => tabubStatus.text = !string.IsNullOrWhiteSpace(conf.TabubImagePath)
            ? Path.GetFileName(conf.TabubImagePath)
            : KeyViewerOverlay.HasTabubImage
                ? MainCore.Tr.Get("KEYVIEWER_TABUB_IMAGE_DEFAULT", "Using the built-in picture")
                : MainCore.Tr.Get("KEYVIEWER_TABUB_IMAGE_MISSING", "No picture set");
        DmButton(
            body, compact,
            () => { KeyViewerOverlay.ImportTabubImage(out _); RefreshTabubStatus(); },
            "Custom Tabub Image",
            "keyviewer_tabub_image"
        ).Rect.AddToolTip(
            "DESC_KEYVIEWER_TABUB_IMAGE",
            "Pick your own picture instead of the one that ships with the mod."
        );
        DmButton(
            body, compact,
            () => { KeyViewerOverlay.ClearTabubImage(); RefreshTabubStatus(); },
            "Use Built-in Image",
            "keyviewer_tabub_image_clear"
        ).SetSecondary();
        DmButton(
            body, compact,
            () => KeyViewerOverlay.ResetTabubPosition(),
            "Reset Tabub Position",
            "keyviewer_tabub_resetpos"
        ).SetSecondary();
        RefreshTabubStatus();
        return () => {
            tabub.Set(conf.TabubEnabled, false);
            tabubPercent.SetOnlyValue(conf.TabubPercent, true);
            tabubScale.SetOnlyValue(conf.TabubScale, true);
            RefreshTabubStatus();
        };
    }
}
