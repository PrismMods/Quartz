using Quartz.Core;
using Quartz.Features.KeyViewer.Editor;
using Quartz.Features.KeyViewer.Layout;
using Quartz.Resource;
using Quartz.UI;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.Features.KeyViewer;
internal static partial class PageKeyViewer {
    private const float PreviewHeight = 165f;
    private const float QuickRowHeight = 44f;
    private const float QuickHeaderHeight = 40f;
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
        RectTransform previewRow = GenerateUI.Row(root, PreviewHeight);
        KvQuickPreview preview = KvQuickPreview.Create(previewRow, GutterWidth);
        TextMeshProUGUI status = GenerateUI.AddMutedText(GenerateUI.Row(root, 24f), 16f, 0.6f);
        status.rectTransform.offsetMax = new Vector2(-GutterWidth, 0f);
        GenerateUI.FitLine(status, 12f);
        status.text = MainCore.Tr.Get("KVQ_PREVIEW_HINT", "Press your keys to try the preview. It lights up just like in game.");
        void Say(string text) => status.text = text;
        List<Action> refreshers = [];
        refreshers.Add(AppendLayoutPicker(root, Say));
        refreshers.Add(AppendBinder(root, preview, Say));
        refreshers.Add(AppendLook(root, conf));
        refreshers.Add(AppendRainAndCounters(root, conf));
        AppendQuickActions(root, toAdvanced);
        GenerateUI.CollapsibleSection advanced = GenerateUI.Collapsible(root, "Advanced Settings", false);
        advanced.Section.name = "KvQuickAdvancedSettings";
        refreshers.Add(AppendAdvancedSettings(advanced.Body, conf));
        void Refresh() {
            preview.Rebuild();
            foreach(Action refresh in refreshers) refresh();
        }
        void OnReloaded() => Refresh();
        KvQuickActions.Changed += Refresh;
        KvStore.Reloaded += OnReloaded;
        root.gameObject.AddComponent<KvCanvasTeardown>().OnDestroyed = () => {
            KvQuickActions.Changed -= Refresh;
            KvStore.Reloaded -= OnReloaded;
        };
        Refresh();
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
