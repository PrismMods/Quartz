using Quartz.Core;
using Quartz.Resource;
using Quartz.UI.Generator;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Home;
public static class HomeUI {
    public const float CardHeight = 148f;
    public const float StatHeight = 96f;
    public static RectTransform Grid(Transform parent) {
        RectTransform row = Grid(parent, 0f);
        LayoutElement le = row.GetComponent<LayoutElement>();
        le.preferredHeight = -1f;
        le.minHeight = -1f;
        return row;
    }
    public static RectTransform Grid(Transform parent, float height) {
        RectTransform row = GenerateUI.Row(parent, height);
        HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 12f;
        layout.padding = new RectOffset(0, 0, 0, 0);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;
        layout.childAlignment = TextAnchor.UpperLeft;
        return row;
    }
    public static Transform Card(Transform grid, string title) {
        GameObject cardObj = new("Card");
        cardObj.transform.SetParent(grid, false);
        cardObj.AddComponent<RectTransform>();
        Image bg = cardObj.AddComponent<Image>();
        bg.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        bg.type = Image.Type.Sliced;
        bg.color = Color.Lerp(UIColors.PanelBG, UIColors.ObjectBG, 0.55f);
        bg.raycastTarget = false;
        LayoutElement cardLe = cardObj.AddComponent<LayoutElement>();
        cardLe.minHeight = 96f;
        // Equal shares: the padding would otherwise make a card wider than the spacer beside it.
        cardLe.minWidth = 0f;
        cardLe.preferredWidth = 0f;
        cardLe.flexibleWidth = 1f;
        VerticalLayoutGroup layout = cardObj.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(18, 18, 14, 14);
        layout.spacing = 2f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        layout.childAlignment = TextAnchor.UpperLeft;
        if(!string.IsNullOrEmpty(title)) {
            TextMeshProUGUI header = GenerateUI.AddText(GenerateUI.Row(cardObj.transform, 30f), true);
            header.text = title;
            header.fontSize = 19f;
            header.color = new Color(1f, 1f, 1f, 0.92f);
            header.alignment = TextAlignmentOptions.Left;
            header.verticalAlignment = VerticalAlignmentOptions.Middle;
            header.overflowMode = TextOverflowModes.Ellipsis;
        }
        return cardObj.transform;
    }
    public static void Stat(Transform grid, string value, string label) => Stat(grid, value, label, null);
    public static void Stat(Transform grid, string value, string label, Action onClick) {
        Transform card = Card(grid, null);
        if(onClick != null) {
            card.GetComponent<Image>().raycastTarget = true;
            GenerateUI.AddButton(card.gameObject, btn => {
                if(btn == UnityEngine.EventSystems.PointerEventData.InputButton.Left) onClick();
            });
        }
        TextMeshProUGUI number = GenerateUI.AddText(GenerateUI.Row(card, 40f), true);
        number.text = value;
        number.fontSize = 30f;
        number.color = UIColors.ObjectActiveBright;
        number.alignment = TextAlignmentOptions.Left;
        number.verticalAlignment = VerticalAlignmentOptions.Middle;
        number.overflowMode = TextOverflowModes.Overflow;
        TextMeshProUGUI caption = GenerateUI.AddMutedText(GenerateUI.Row(card, 24f), 15f, 0.5f, true);
        caption.text = label;
        caption.overflowMode = TextOverflowModes.Ellipsis;
    }
    public static void Spacer(Transform grid) {
        GameObject obj = new("Spacer");
        obj.transform.SetParent(grid, false);
        obj.AddComponent<RectTransform>();
    }
    public static TextMeshProUGUI Line(Transform parent, string text) {
        TextMeshProUGUI label = GenerateUI.AddMutedText(GenerateUI.Row(parent, 26f), 15f, 0.5f, true);
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.text = text;
        return label;
    }
    public static TextMeshProUGUI Paragraph(Transform parent, string text, float height) {
        TextMeshProUGUI label = GenerateUI.AddMutedText(GenerateUI.Row(parent, height), 15f, 0.5f, true);
        label.text = text;
        GenerateUI.WrapGrow(label);
        return label;
    }
}
