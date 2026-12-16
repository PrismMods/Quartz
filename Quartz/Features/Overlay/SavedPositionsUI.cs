using Quartz.Core;
using Quartz.UI;
using Quartz.UI.Generator;
using Quartz.UI.Objects;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.Features.Overlay;
public static class SavedPositionsUI {
    public static void Build(Transform parent, string scope, float rightInset = 250f) {
        bool all = scope == SavedPositions.All;
        RectTransform saveRow = GenerateUI.Row(parent);
        GenerateUI.ButtonRow(saveRow).padding = new RectOffset(16, (int)rightInset, 0, 0);
        UIInput name = GenerateUI.Input(saveRow, null, "", static _ => { }, "Position name", null, "savedpos_name", 0f);
        Flex(name.Rect);
        UIButton save = GenerateUI.Button(saveRow, null, "Save Position", "savedpos_save", 0f);
        GenerateUI.FixWidth(save, 180f);
        save.Rect.AddToolTip(
            all ? "DESC_SAVEDPOS_SAVE_ALL" : "DESC_SAVEDPOS_SAVE",
            all ? "Saves where every overlay sits now under the name you typed." : "Saves where this overlay sits now under the name you typed."
        );
        GameObject listObj = new("SavedPositions");
        listObj.transform.SetParent(parent, false);
        listObj.AddComponent<RectTransform>();
        GenerateUI.FitVertical(listObj, 8f);
        List<UIObject> rowObjects = [];
        void Refresh() {
            foreach(UIObject o in rowObjects) o.Dispose();
            rowObjects.Clear();
            GenerateUI.ClearChildren(listObj.transform);
            foreach(SavedPosition slot in SavedPositions.For(scope)) BuildRow(slot);
        }
        void BuildRow(SavedPosition slot) {
            RectTransform row = GenerateUI.Row(listObj.transform);
            GenerateUI.ButtonRow(row).padding = new RectOffset(16, (int)rightInset, 0, 0);
            UIInput rename = GenerateUI.Input(row, null, slot.Name, static _ => { }, "Position name", null, "savedpos_name", 0f);
            Flex(rename.Rect);
            rename.Rect.AddToolTip("DESC_SAVEDPOS_RENAME", "Type a new name and press Enter to rename it.");
            rename.OnComplete = v => {
                SavedPositions.Rename(slot, v);
                rename.InputField.SetTextWithoutNotify(slot.Name);
            };
            UIButton load = GenerateUI.Button(row, () => SavedPositions.Load(slot), "Load", "savedpos_load", 0f);
            GenerateUI.FixWidth(load, 110f);
            load.Rect.AddToolTip("DESC_SAVEDPOS_LOAD", "Moves it back to this saved position.");
            UIButton delete = GenerateUI.Button(row, null, "Delete", "savedpos_delete", 0f).SetDanger();
            GenerateUI.FixWidth(delete, 110f);
            delete.Rect.AddToolTip("DESC_SAVEDPOS_DELETE", "Hold to delete this saved position.");
            HoldToConfirm.Attach(delete, () => {
                SavedPositions.Delete(slot);
                Refresh();
            });
            rowObjects.Add(rename);
            rowObjects.Add(load);
            rowObjects.Add(delete);
        }
        save.OnClick = () => {
            SavedPositions.Save(name.InputField.text, scope);
            name.InputField.SetTextWithoutNotify("");
            Refresh();
        };
        Refresh();
    }
    private static string hubScope = SavedPositions.All;
    public static GameObject CreateHubPanel(RectTransform hub) {
        GameObject panel = new("SavedPositionsPanel");
        panel.transform.SetParent(hub, false);
        RectTransform rect = panel.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(24f, 0f);
        rect.sizeDelta = new Vector2(580f, 504f);
        panel.AddComponent<Image>().color = UIColors.PanelBG;
        panel.SetActive(false);
        return panel;
    }
    public static void Toggle(GameObject panel) {
        if(panel == null) return;
        panel.SetActive(!panel.activeSelf);
        if(panel.activeSelf) Fill(panel.GetComponent<RectTransform>());
    }
    private static void Fill(RectTransform panel) {
        GenerateUI.ClearChildren(panel);
        RectTransform content = Quartz.UI.Factory.PageFactory.CreateScrollablePage(panel);
        GenerateUI.Localize(GenerateUI.AddTextH1(GenerateUI.Row(content)), "SAVEDPOS_HEADING", "Saved Positions");
        List<PositionSource> overlays = SavedPositions.Overlays();
        List<string> scopes = [SavedPositions.All];
        foreach(PositionSource s in overlays) scopes.Add(s.Id);
        if(!scopes.Contains(hubScope)) hubScope = SavedPositions.All;
        string ScopeName(string id) {
            if(id == SavedPositions.All) return MainCore.Tr.Get("SAVEDPOS_ALL", "All Overlays");
            PositionSource s = overlays.Find(o => o.Id == id);
            return s?.Name?.Invoke() ?? id;
        }
        GenerateUI.DropDown(GenerateUI.Row(content), SavedPositions.All, hubScope, scopes, ScopeName, v => {
            hubScope = v;
            Fill(panel);
        }, "savedpos_scope", 300f, "Overlay", 0f);
        Build(content, hubScope, 0f);
    }
    private static void Flex(RectTransform rect) {
        LayoutElement le = rect.gameObject.AddComponent<LayoutElement>();
        le.flexibleWidth = 1f;
    }
}
