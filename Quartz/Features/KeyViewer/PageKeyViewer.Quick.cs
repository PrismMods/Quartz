using Quartz.Core;
using Quartz.Features.KeyViewer.Editor;
using Quartz.Features.KeyViewer.Layout;
using Quartz.Resource;
using Quartz.UI;
using Quartz.UI.Factory;
using Quartz.UI.Generator;
using Quartz.UI.Nav;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Panes;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.Features.KeyViewer;
internal static partial class PageKeyViewer {
    private static KvQuickPreview livePreview;
    private const float QuickRowHeight = 34f;
    private const float QuickHeaderHeight = 32f;
    private const float QuickTextScale = 0.8f;
    private static void AppendQuick(RectTransform host, KeyViewerSettings conf, Action toAdvanced) {
        RectTransform root = GenerateUI.MakeBody(host, "KvQuickSetup");
        root.GetComponent<VerticalLayoutGroup>().spacing = 6f;
        RectTransform intro = GenerateUI.Row(root, QuickRowHeight);
        intro.name = "KvQuickIntro";
        TextMeshProUGUI introText = GenerateUI.AddLocalizedMutedText(
            intro, "KVQ_INTRO", "Pick a layout, press your keys and choose a look. That's all most players need.", 18f, 0.7f
        );
        introText.rectTransform.offsetMax = new Vector2(-GutterWidth, 0f);
        GenerateUI.FitLine(introText, 13f);
        GutterButton(intro, toAdvanced, "Customize Layout…", "kvq_to_advanced", "KvQuickAdvancedButton", 58f, GutterWidth - 72f)
            .Rect.AddToolTip(
                "DESC_KVQ_TO_ADVANCED",
                "Opens the full layout editor: move and resize single keys, add stats, graphs and images, use several tabs, import DM Note presets. Everything you set here carries over."
            );
        IconGutterButton(intro, () => KvQuickTour.Start(), UISprite.QuestionMarkCircle128, "KvQuickTourButton", 0f)
            .Rect.AddToolTip("DESC_KVQ_TOUR", "Shows you around this page.");
        KvQuickPreview preview = null;
        KvQuickPreview demo = null;
        KvQuickPreview held = null;
        void Dock() {
            LivePreviewPane.SetContent((pane, _) => {
                preview = KvQuickPreview.Create(PreviewSlot(pane, 0f, 0.4f, "KVQ_PREVIEW_LIVE", "Your Layout"), 0f);
                demo = KvQuickPreview.Create(PreviewSlot(pane, 0.4f, 0.7f, "KVQ_PREVIEW_DEMO", "Press Animation"), 0f, KvPreviewMode.Demo);
                held = KvQuickPreview.Create(PreviewSlot(pane, 0.7f, 1f, "KVQ_PREVIEW_HELD", "Held Down"), 0f, KvPreviewMode.Held);
            });
            livePreview = preview;
            RebuildPreviews();
        }
        void RebuildPreviews() {
            foreach(KvQuickPreview p in new[] { preview, demo, held }) if(p != null) p.Rebuild();
        }
        void OnState(int state) {
            if(state == NavRegistry.StateFor(KvQuickTour.PageKey)) Dock();
        }
        void Highlight(KvElement el) {
            if(preview != null) preview.Highlight = el;
        }
        TextMeshProUGUI status = GenerateUI.AddMutedText(GenerateUI.Row(root, 24f), 16f, 0.6f);
        status.rectTransform.offsetMax = new Vector2(-GutterWidth, 0f);
        GenerateUI.FitLine(status, 12f);
        status.text = MainCore.Tr.Get("KVQ_PREVIEW_HINT", "The panel below shows your layout, how a press looks and how a held key looks.");
        void Say(string text) => status.text = text;
        List<Action> refreshers = [];
        refreshers.Add(AppendLayoutPicker(root, Say));
        refreshers.Add(AppendBinder(root, Highlight, Say));
        refreshers.Add(AppendLook(root, conf));
        refreshers.Add(AppendRainAndCounters(root, conf));
        AppendQuickActions(root, toAdvanced);
        GenerateUI.CollapsibleSection advanced = GenerateUI.Collapsible(root, "Advanced Settings", false);
        advanced.Section.name = "KvQuickAdvancedSettings";
        refreshers.Add(AppendAdvancedSettings(advanced.Body, conf));
        HashSet<TMP_Text> shrunk = [];
        void ShrinkText() {
            foreach(TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true)) {
                if(!shrunk.Add(text)) continue;
                text.fontSize *= QuickTextScale;
                text.fontSizeMax *= QuickTextScale;
                text.fontSizeMin = Mathf.Min(text.fontSizeMin, text.fontSizeMax);
            }
        }
        void Refresh() {
            RebuildPreviews();
            foreach(Action refresh in refreshers) refresh();
            ShrinkText();
        }
        void OnReloaded() => Refresh();
        KvQuickActions.Changed += Refresh;
        KvStore.Reloaded += OnReloaded;
        MenuFactory.OnStateChanged += OnState;
        root.gameObject.AddComponent<KvCanvasTeardown>().OnDestroyed = () => {
            KvQuickActions.Changed -= Refresh;
            KvStore.Reloaded -= OnReloaded;
            MenuFactory.OnStateChanged -= OnState;
            if(preview is not null && ReferenceEquals(livePreview, preview)) LivePreviewPane.Clear();
        };
        ShrinkText();
        if(UICore.CurrentMenuState == NavRegistry.StateFor(KvQuickTour.PageKey)) Dock();
        Refresh();
    }
    private static RectTransform PreviewSlot(RectTransform pane, float from, float to, string key, string caption) {
        GameObject obj = new("KvQuickPreviewSlot");
        obj.transform.SetParent(pane, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(from, 0f);
        rect.anchorMax = new Vector2(to, 1f);
        rect.offsetMin = new Vector2(from > 0f ? 4f : 0f, 0f);
        rect.offsetMax = new Vector2(to < 1f ? -4f : 0f, 0f);
        GameObject well = new("Well");
        well.transform.SetParent(rect, false);
        RectTransform wellRect = well.AddComponent<RectTransform>();
        wellRect.anchorMin = Vector2.zero;
        wellRect.anchorMax = Vector2.one;
        wellRect.offsetMin = Vector2.zero;
        wellRect.offsetMax = new Vector2(0f, -20f);
        TextMeshProUGUI label = GenerateUI.AddLocalizedMutedText(rect, key, caption, 14f, 0.6f, true);
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = new Vector2(0f, 1f);
        labelRect.anchorMax = Vector2.one;
        labelRect.pivot = new Vector2(0.5f, 1f);
        labelRect.offsetMin = new Vector2(6f, -20f);
        labelRect.offsetMax = Vector2.zero;
        GenerateUI.FitLine(label, 10f);
        return wellRect;
    }
    private static void AppendQuickActions(RectTransform root, Action toAdvanced) {
        QuickHeader(root, "Finish", "kvq_finish_header");
        UIButton arrange = GenerateUI.Button(GenerateUI.Row(root, QuickRowHeight), UICore.EnterReorganize, "Move It on Screen", "kvq_arrange");
        arrange.Rect.name = "KvQuickArrange";
        arrange.Rect.AddToolTip(
            "DESC_KVQ_ARRANGE",
            "Opens the arrange screen. Drag the key viewer where you want it, or a corner to resize it."
        );
        (RectTransform undoSlot, RectTransform editorSlot) = GenerateUI.SplitRow(root, QuickRowHeight, GutterWidth);
        UIButton undo = GenerateUI.Button(undoSlot, () => KvQuickActions.Undo(), "Undo Last Change", "kvq_undo", 0f);
        undo.SetSecondary().Rect.AddToolTip(
            "DESC_KVQ_UNDO",
            "Takes back the last change made on this page, such as a new layout or theme. Ctrl+Z does the same."
        );
        GenerateUI.Button(editorSlot, toAdvanced, "Customize Layout…", "kvq_to_advanced", 0f).SetNeutral();
    }
    private static void QuickHeader(RectTransform root, string text, string id) {
        LayoutElement le = GenerateUI.Header(root, text, id).transform.parent.GetComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = QuickHeaderHeight;
    }
}
