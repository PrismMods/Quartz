using Quartz.Core;
using Quartz.Features.KeyViewer.Layout;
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
    private static readonly Vector2 CardSize = new(126f, 108f);
    private static readonly int[] FootChoices = [0, 2, 4, 6, 8, 10, 12, 14, 16];
    private static Action AppendLayoutPicker(RectTransform root, Action<string> say) {
        GenerateUI.Header(root, "1. Layout", "kvq_layout_header");
        GameObject gridObj = new("KvQuickLayouts");
        gridObj.transform.SetParent(root, false);
        gridObj.AddComponent<RectTransform>();
        GridLayoutGroup grid = gridObj.AddComponent<GridLayoutGroup>();
        grid.cellSize = CardSize;
        grid.spacing = new Vector2(10f, 10f);
        grid.padding = new RectOffset(0, (int)GutterWidth, 2, 2);
        grid.childAlignment = TextAnchor.UpperLeft;
        int pending = int.MinValue;
        TextMeshProUGUI warning = GenerateUI.AddMutedText(GenerateUI.Row(root, 44f), 16f, 0.85f);
        warning.rectTransform.offsetMax = new Vector2(-GutterWidth, 0f);
        GenerateUI.WrapGrow(warning);
        RectTransform warningRow = (RectTransform)warning.transform.parent;
        RectTransform confirmRow = GenerateUI.Row(root);
        UIButton replace = GenerateUI.Button(confirmRow, null, "Replace My Layout", "kvq_replace");
        replace.SetDanger();
        GutterButton(confirmRow, null, "Keep Mine", "kvq_keep", "KvQuickKeep").SetSecondary().OnClick = () => SetPending(int.MinValue);
        List<(int Style, Image Bg)> cards = [];
        foreach(int style in KvPresets.Styles) {
            int captured = style;
            cards.Add((style, LayoutCard(gridObj.transform, style, () => Pick(captured))));
        }
        void SetPending(int style) {
            pending = style;
            bool show = style != int.MinValue;
            if(show) warning.text = string.Format(
                MainCore.Tr.Get(
                    "KVQ_REPLACE_WARNING",
                    "Your layout was changed in the editor. Switching to {0} replaces it. Press counts are kept, and Undo brings your layout back."
                ), StyleName(style));
            warningRow.gameObject.SetActive(show);
            confirmRow.gameObject.SetActive(show);
        }
        replace.OnClick = () => {
            int style = pending;
            SetPending(int.MinValue);
            if(style != int.MinValue) Apply(style);
        };
        void Apply(int style) {
            KvQuickActions.ApplyLayout(style);
            say(string.Format(MainCore.Tr.Get("KVQ_LAYOUT_APPLIED", "Switched to {0}. Now press Bind Keys to set your keys."), StyleName(style)));
        }
        void Pick(int style) {
            if(KvQuickActions.LayoutCustomized) {
                SetPending(style);
                return;
            }
            SetPending(int.MinValue);
            if(KvQuickActions.CurrentStyle == style) return;
            Apply(style);
        }
        UIDropDown<int> foot = GenerateUI.DropDown(
            GenerateUI.Row(root), 0, KvQuickActions.FootCount, FootChoices, FootLabel,
            v => {
                if(!KvQuickActions.SetFootCount(v)) say(string.Format(
                    MainCore.Tr.Get("KEYVIEWER_EDITOR_TAB_MAX", "You already have {0} tabs, DM Note's limit."), KvDocument.MaxCustomTabs));
            },
            "kvq_foot", 0f, "Foot Keys"
        );
        foot.Rect.AddToolTip("DESC_KVQ_FOOT", "Adds a row of foot-pedal keys under your hand keys. Pick None to hide it; its press counts are kept.");
        SetPending(int.MinValue);
        return () => {
            int current = KvQuickActions.CurrentStyle;
            foreach((int style, Image bg) in cards)
                bg.color = style == current ? Color.Lerp(UIColors.ObjectBG, UIColors.ObjectActive, 0.45f) : UIColors.ObjectBG;
            int count = KvQuickActions.FootCount;
            if(Array.IndexOf(FootChoices, count) < 0) count = 0;
            foot.Set(count, false);
            if(pending != int.MinValue && !KvQuickActions.LayoutCustomized) SetPending(int.MinValue);
        };
    }
    private static string FootLabel(int count) => count <= 0
        ? MainCore.Tr.Get("KEYVIEWER_FOOT_NONE", "None")
        : string.Format(MainCore.Tr.Get("KEYVIEWER_FOOT_COUNT", "{0} Keys"), count);
    private static Image LayoutCard(Transform parent, int style, Action onClick) {
        GameObject card = new("Layout_" + style);
        card.transform.SetParent(parent, false);
        card.AddComponent<RectTransform>();
        Image bg = card.AddComponent<Image>();
        bg.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        bg.type = Image.Type.Sliced;
        bg.color = UIColors.ObjectBG;
        GameObject areaObj = new("Mini");
        areaObj.transform.SetParent(card.transform, false);
        RectTransform area = areaObj.AddComponent<RectTransform>();
        area.anchorMin = new Vector2(0f, 0.3f);
        area.anchorMax = Vector2.one;
        area.offsetMin = new Vector2(10f, 0f);
        area.offsetMax = new Vector2(-10f, -10f);
        MiniLayout(area, style, CardSize.x - 20f, CardSize.y * 0.7f - 10f);
        TextMeshProUGUI label = GenerateUI.AddText(card.transform, true);
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = new Vector2(1f, 0.3f);
        labelRect.offsetMin = new Vector2(6f, 4f);
        labelRect.offsetMax = new Vector2(-6f, 0f);
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 18f;
        label.text = StyleName(style);
        GenerateUI.FitLine(label, 12f);
        label.raycastTarget = false;
        GenerateUI.AddButton(card, button => {
            if(button == InputButton.Left) onClick();
        });
        return bg;
    }
    private static void MiniLayout(RectTransform area, int style, float areaW, float areaH) {
        KvDocument scratch = KvDocument.Empty();
        string tab = scratch.SelectedTab;
        try {
            KvMigration.GenerateStockTab(scratch, tab, style);
        } catch(Exception e) {
            Diag.Warn(e, "KeyViewer/MiniLayout");
            return;
        }
        List<KvElement> els = scratch.AllElements(tab);
        if(els.Count == 0) return;
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach(KvElement el in els) {
            minX = Mathf.Min(minX, el.X);
            minY = Mathf.Min(minY, el.Y);
            maxX = Mathf.Max(maxX, el.X + el.W);
            maxY = Mathf.Max(maxY, el.Y + el.H);
        }
        float scale = Mathf.Min(areaW / Mathf.Max(1f, maxX - minX), areaH / Mathf.Max(1f, maxY - minY));
        float offX = (areaW - (maxX - minX) * scale) * 0.5f;
        float offY = (areaH - (maxY - minY) * scale) * 0.5f;
        foreach(KvElement el in els) {
            GameObject box = new("Box");
            box.transform.SetParent(area, false);
            RectTransform rect = box.AddComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(offX + (el.X - minX) * scale, -(offY + (el.Y - minY) * scale));
            rect.sizeDelta = new Vector2(Mathf.Max(1f, el.W * scale - 1f), Mathf.Max(1f, el.H * scale - 1f));
            Image img = box.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, el.Kind == KvElementKind.Key ? 0.75f : 0.35f);
            img.raycastTarget = false;
        }
    }
}
