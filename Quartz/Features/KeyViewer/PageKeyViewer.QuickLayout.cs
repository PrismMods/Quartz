using System.Globalization;
using System.Text;
using Quartz.Core;
using Quartz.Features.KeyViewer.Layout;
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
    private const float ChipWidth = 92f;
    private const float ChipHeight = 36f;
    private const float CardWidth = 130f;
    private const float CardHeight = 100f;
    private static readonly int[] FootChoices = [0, 2, 4, 6, 8, 10, 12, 14, 16];
    private static Action AppendLayoutPicker(RectTransform root, Action<string> say) {
        QuickHeader(root, "1. Layout", "kvq_layout_header");
        TextMeshProUGUI yours = GenerateUI.AddMutedText(GenerateUI.Row(root, 22f), 16f, 0.7f);
        yours.rectTransform.offsetMax = new Vector2(-GutterWidth, 0f);
        GenerateUI.FitLine(yours, 12f);
        RectTransform chips = TileGrid.Create(root, ChipWidth, ChipHeight, 12, GutterWidth);
        chips.name = "KvQuickLayoutCounts";
        chips.AddToolTip("DESC_KVQ_LAYOUT_COUNT", "How many keys you play with. Ghost keys with no key bound are not counted.");
        RectTransform cards = TileGrid.Create(root, CardWidth, CardHeight, 6, GutterWidth);
        cards.name = "KvQuickLayouts";
        int chosen = -1;
        string lastTab = null;
        int lastCount = -1;
        string lastSig = null;
        void TabLimit() => say(string.Format(
            MainCore.Tr.Get("KEYVIEWER_EDITOR_TAB_MAX", "You already have {0} tabs, DM Note's limit."), KvDocument.MaxCustomTabs));
        void Added() => say(string.Format(
            MainCore.Tr.Get("KVQ_LAYOUT_ADDED", "Added {0} as a new layout. Your other layouts are kept."),
            KvStore.Current.TabName(KvStore.Current.SelectedTab)));
        void PickStock(int style) {
            bool customized = KvQuickActions.LayoutCustomized;
            if(!KvQuickActions.PickStock(style, StyleName(style))) TabLimit();
            else if(customized) Added();
            else say(string.Format(MainCore.Tr.Get("KVQ_LAYOUT_APPLIED", "Switched to {0}. Now press Bind Keys to set your keys."), StyleName(style)));
        }
        void AddNew(int count, string source) {
            int style = KvPresets.StyleForKeys(count);
            bool ok = style != KvQuickSetup.NoStyle
                ? KvQuickActions.AddLayout(style, StyleName(style))
                : KvQuickActions.DuplicateLayout(source);
            if(ok) Added();
            else TabLimit();
        }
        void Select(string tab) {
            KvQuickActions.SelectLayout(tab);
            say(string.Format(MainCore.Tr.Get("KVQ_LAYOUT_SELECTED", "Now using {0}."), KvStore.Current.TabName(tab)));
        }
        void Rebuild(KvDocument doc, List<(string Tab, int Count)> hands, SortedSet<int> counts) {
            Clear(chips);
            Clear(cards);
            foreach(int count in counts) {
                int captured = count;
                UIButton chip = GenerateUI.Button(chips, () => {
                    chosen = captured;
                    lastSig = null;
                    Refresh();
                }, KeyCountName(count), null, 0f);
                chip.Label.fontSize = 18f;
                bool on = count == chosen;
                chip.RestColor = on ? static () => Selected() : static () => UIColors.ObjectBG;
                chip.UpdateVisual(true);
            }
            string source = null;
            foreach((string tab, int count) in hands) {
                if(count != chosen) continue;
                if(source == null || tab == doc.SelectedTab) source = tab;
                string captured = tab;
                List<KvElement> els = doc.AllElements(tab);
                LayoutCard(cards, doc.TabName(tab), area => MiniLayout(area, els), () => Select(captured))
                    .color = tab == doc.SelectedTab ? Selected() : UIColors.ObjectBG;
            }
            int style = KvPresets.StyleForKeys(chosen);
            if(style != KvQuickSetup.NoStyle)
                LayoutCard(cards, string.Format(MainCore.Tr.Get("KVQ_STOCK_LAYOUT", "Stock {0}"), StyleName(style)),
                    area => MiniLayout(area, style), () => PickStock(style));
            int newCount = chosen;
            string newSource = source;
            LayoutCard(cards, MainCore.Tr.Get("KVQ_NEW_LAYOUT", "+ New Layout"), PlusMark, () => AddNew(newCount, newSource))
                .transform.AddToolTip(
                    "DESC_KVQ_NEW_LAYOUT",
                    "Adds another layout with this many keys. Your other layouts stay as they are, and you can switch between them here."
                );
        }
        void Refresh() {
            if(KvQuickActions.Streaming) return;
            KvDocument doc = KvStore.Current;
            string selected = doc.SelectedTab;
            int current = KvQuickActions.LayoutKeys(doc, selected);
            if(selected != lastTab || current != lastCount) {
                lastTab = selected;
                lastCount = current;
                chosen = current;
            }
            yours.text = string.Format(MainCore.Tr.Get("KVQ_YOUR_LAYOUT", "Your layout: {0} keys"), current);
            List<(string, int)> hands = [];
            SortedSet<int> counts = [.. KvPresets.StyleKeys];
            StringBuilder sig = new();
            sig.Append(selected).Append('|').Append(chosen).Append('|').Append(doc.CustomTabCount);
            foreach(string tab in doc.Tabs) {
                if(doc.IsFootTab(tab)) continue;
                int count = KvQuickActions.LayoutKeys(doc, tab);
                hands.Add((tab, count));
                if(count > 0) counts.Add(count);
                sig.Append('|').Append(tab).Append(':').Append(doc.TabName(tab)).Append(':').Append(count);
                if(count != chosen) continue;
                float sum = 0f;
                foreach(KvElement el in doc.AllElements(tab)) sum += el.X + el.Y * 3f + el.W * 7f + el.H * 11f + (el.Hidden ? 13f : 0f);
                sig.Append(':').Append(sum.ToString("0.##", CultureInfo.InvariantCulture));
            }
            if(chosen > 0) counts.Add(chosen);
            string next = sig.ToString();
            if(next == lastSig) return;
            lastSig = next;
            Rebuild(doc, hands, counts);
        }
        (RectTransform nameSlot, RectTransform deleteSlot) = GenerateUI.SplitRow(root, QuickRowHeight, GutterWidth);
        nameSlot.parent.name = "KvQuickLayoutManage";
        UIInput layoutName = GenerateUI.Input(
            nameSlot, "", KvStore.Current.TabName(KvStore.Current.SelectedTab), static _ => { },
            "Layout name", MainCore.Spr.Get(UISprite.Text128), "kvq_layout_name", 0f
        );
        layoutName.Rect.AddToolTip("DESC_KVQ_LAYOUT_NAME", "The name of the layout you're using. Type a new one and press Enter to rename it.");
        layoutName.InputField.onEndEdit.AddListener(raw => {
            string tab = KvStore.Current.SelectedTab;
            string result = KvQuickActions.RenameLayout(tab, raw);
            layoutName.InputField.SetTextWithoutNotify(result ?? KvStore.Current.TabName(tab));
            if(result != null) say(string.Format(MainCore.Tr.Get("KVQ_LAYOUT_RENAMED", "Renamed to {0}."), result));
        });
        UIButton deleteLayout = GenerateUI.Button(deleteSlot, null, "Delete Layout", "kvq_layout_delete", 0f).SetDanger();
        deleteLayout.Rect.AddToolTip("DESC_KVQ_LAYOUT_DELETE", "Hold to delete the layout you're using. Undo Last Change brings it back.");
        HoldToConfirm.Attach(deleteLayout, () => {
            string name = KvStore.Current.TabName(KvStore.Current.SelectedTab);
            if(KvQuickActions.DeleteLayout(KvStore.Current.SelectedTab))
                say(string.Format(MainCore.Tr.Get("KVQ_LAYOUT_DELETED", "Deleted {0}."), name));
            else say(MainCore.Tr.Get("KVQ_LAYOUT_LAST", "This is your only layout, so it can't be deleted."));
        });
        void RefreshManage() {
            KvDocument doc = KvStore.Current;
            if(!layoutName.InputField.isFocused) layoutName.InputField.SetTextWithoutNotify(doc.TabName(doc.SelectedTab));
            deleteLayout.SetBlocked(doc.HandTabCount <= 1, true);
        }
        TextMeshProUGUI footLabel = GenerateUI.AddLocalizedMutedText(GenerateUI.Row(root, 22f), "KVQ_FOOT_LABEL", "Foot Keys", 16f, 0.7f);
        footLabel.rectTransform.offsetMax = new Vector2(-GutterWidth, 0f);
        RectTransform footChips = TileGrid.Create(root, ChipWidth, ChipHeight, 12, GutterWidth);
        footChips.name = "KvQuickFootCounts";
        footChips.AddToolTip("DESC_KVQ_FOOT", "Adds a row of foot-pedal keys under your hand keys. Pick None to hide it; its press counts are kept.");
        int shownFoot = -1;
        void RefreshFoot() {
            int current = KvQuickActions.FootCount;
            if(current == shownFoot) return;
            shownFoot = current;
            Clear(footChips);
            foreach(int count in FootChoices) {
                int captured = count;
                UIButton chip = GenerateUI.Button(footChips, () => {
                    if(!KvQuickActions.SetFootCount(captured)) TabLimit();
                }, FootLabel(count), null, 0f);
                chip.Label.fontSize = 18f;
                chip.RestColor = count == current ? static () => Selected() : static () => UIColors.ObjectBG;
                chip.UpdateVisual(true);
            }
        }
        return () => {
            Refresh();
            RefreshManage();
            RefreshFoot();
        };
    }
    private static Color Selected() => Color.Lerp(UIColors.ObjectBG, UIColors.ObjectActive, 0.45f);
    private static void Clear(Transform t) {
        for(int i = t.childCount - 1; i >= 0; i--) {
            GameObject child = t.GetChild(i).gameObject;
            child.SetActive(false);
            UnityEngine.Object.Destroy(child);
        }
    }
    private static string KeyCountName(int count) =>
        string.Format(MainCore.Tr.Get("KVQ_KEY_COUNT", "{0} Keys"), count);
    private static string FootLabel(int count) => count <= 0
        ? MainCore.Tr.Get("KEYVIEWER_FOOT_NONE", "None")
        : string.Format(MainCore.Tr.Get("KEYVIEWER_FOOT_COUNT", "{0} Keys"), count);
    private static Image LayoutCard(Transform parent, string text, Action<RectTransform> drawMini, Action onClick) {
        GameObject card = new("LayoutCard");
        card.transform.SetParent(parent, false);
        card.AddComponent<RectTransform>();
        Image bg = card.AddComponent<Image>();
        bg.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        bg.type = Image.Type.Sliced;
        bg.color = UIColors.ObjectBG;
        GameObject areaObj = new("Mini");
        areaObj.transform.SetParent(card.transform, false);
        RectTransform area = areaObj.AddComponent<RectTransform>();
        area.anchorMin = new Vector2(0f, 0.28f);
        area.anchorMax = Vector2.one;
        area.offsetMin = new Vector2(10f, 0f);
        area.offsetMax = new Vector2(-10f, -8f);
        drawMini(area);
        TextMeshProUGUI label = GenerateUI.AddText(card.transform, true);
        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = new Vector2(1f, 0.28f);
        labelRect.offsetMin = new Vector2(8f, 4f);
        labelRect.offsetMax = new Vector2(-8f, 0f);
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 17f;
        label.text = text;
        GenerateUI.FitLine(label, 12f);
        label.raycastTarget = false;
        GenerateUI.AddButton(card, button => {
            if(button == InputButton.Left) onClick();
        });
        return bg;
    }
    private static void PlusMark(RectTransform area) {
        TextMeshProUGUI plus = GenerateUI.AddText(area, true);
        plus.alignment = TextAlignmentOptions.Center;
        plus.fontSize = 44f;
        plus.text = "+";
        plus.color = new Color(1f, 1f, 1f, 0.6f);
        plus.raycastTarget = false;
    }
    private static void MiniLayout(RectTransform area, int style) {
        KvDocument scratch = KvDocument.Empty();
        string tab = scratch.SelectedTab;
        try {
            KvMigration.GenerateStockTab(scratch, tab, style);
        } catch(Exception e) {
            Diag.Warn(e, "KeyViewer/MiniLayout");
            return;
        }
        MiniLayout(area, scratch.AllElements(tab));
    }
    private static void MiniLayout(RectTransform area, List<KvElement> all) {
        List<KvElement> els = [];
        foreach(KvElement el in all)
            if(!el.Hidden && el.Kind is KvElementKind.Key or KvElementKind.Stat) els.Add(el);
        if(els.Count == 0) return;
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach(KvElement el in els) {
            minX = Mathf.Min(minX, el.X);
            minY = Mathf.Min(minY, el.Y);
            maxX = Mathf.Max(maxX, el.X + el.W);
            maxY = Mathf.Max(maxY, el.Y + el.H);
        }
        float w = Mathf.Max(1f, maxX - minX), h = Mathf.Max(1f, maxY - minY);
        GameObject fitObj = new("Fit");
        fitObj.transform.SetParent(area, false);
        RectTransform fit = fitObj.AddComponent<RectTransform>();
        fit.anchorMin = Vector2.zero;
        fit.anchorMax = Vector2.one;
        fit.offsetMin = fit.offsetMax = Vector2.zero;
        AspectRatioFitter aspect = fitObj.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        aspect.aspectRatio = w / h;
        foreach(KvElement el in els) {
            GameObject box = new("Box");
            box.transform.SetParent(fit, false);
            RectTransform rect = box.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2((el.X - minX) / w, 1f - (el.Y + el.H - minY) / h);
            rect.anchorMax = new Vector2((el.X + el.W - minX) / w, 1f - (el.Y - minY) / h);
            rect.offsetMin = new Vector2(0.5f, 0.5f);
            rect.offsetMax = new Vector2(-0.5f, -0.5f);
            Image img = box.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, el.Kind == KvElementKind.Key ? 0.75f : 0.35f);
            img.raycastTarget = false;
        }
    }
}
