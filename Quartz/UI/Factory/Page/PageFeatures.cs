using System.Globalization;
using Quartz.Compat.Game;
using Quartz.Core;
using Quartz.Features;
using Quartz.Localization;
using Quartz.Resource;
using Quartz.UI.Generator;
using Quartz.UI.Nav;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Utility;
using Quartz.Utility;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static UnityEngine.EventSystems.PointerEventData;
namespace Quartz.UI.Factory.Page;
internal static class PageFeatures {
    private const float TileWidth = 220f;
    private const float TileHeight = 48f;
    private const int MaxColumns = 5;
    private const float ChipsWidth = 270f;
    private const float OpenWidth = 40f;
    private const float TitleIcon = 20f;
    private const float OffAlpha = 0.6f;
    private enum Chip { All, On, Off }
    private sealed class Tile {
        public GameObject Object;
        public FeatureService.Handle Handle;
        public string Haystack;
    }
    private sealed class Card {
        public GameObject Object;
        public readonly List<Tile> Tiles = [];
    }
    private static readonly Dictionary<string, string> Descriptions = new() {
        ["overlay"] = "Shared base for every overlay: the master overlay switch and the pop-in animation.",
        ["keyviewer"] = "Shows the keys you press on screen, with counts and note rain.",
        ["progressbar"] = "A bar that fills up as you move through the level.",
        ["combo"] = "Shows your current combo on screen.",
        ["judgement"] = "Counts each judgement (Early, Perfect, Late…) on screen while you play.",
        ["songtitle"] = "Shows the song's title and artist on screen.",
        ["panels"] = "Movable panels for stats like accuracy, BPM, deaths and time.",
        ["calibration"] = "Offers to fix your input offset when you die, and adds decimal offsets.",
        ["keylimiter"] = "Only the keys you allow count as hits. Every other key is ignored.",
        ["chatterblocker"] = "Ignores a key repeating itself too fast, so a worn switch can't double-hit.",
        ["restriction"] = "Ends the run when you get a judgement you don't allow or drop below an accuracy.",
        ["countdown"] = "Doubles or halves the countdown before a level so it ticks at a tempo you can follow.",
        ["deathlimit"] = "Ends a No Fail run after a set number of deaths, misses or overloads.",
        ["autodeafen"] = "Deafens you on Discord once you get far enough into a level.",
        ["practice"] = "Bind keys that switch difficulty and pitch instantly while practicing.",
        ["tuf"] = "Browse, download and play levels from TUF without leaving the game.",
        ["tweaks"] = "Small fixes: no auto-pause and no stray mouse scrolling while you play.",
        ["specialdays"] = "Holiday events like Halloween and April Fools.",
        ["optimizer"] = "Performance switches that cut stutter, memory use and GPU work.",
        ["mainmenu"] = "Mute or replace the menu music and change the menu rabbit's speeds.",
        ["effectremover"] = "Strips level effects such as filters, flashes and decorations.",
        ["hidejudgements"] = "Hides the judgement popups you pick, like Perfect.",
        ["tilearc"] = "Rounds the corners where the tile path turns.",
        ["visualtweaks"] = "Visual cleanups: planet glow, hit glow, particles, checkpoints and speed labels.",
        ["planetcolors"] = "Recolor the planets, their tails and rings, or put an image on them.",
        ["ottoicon"] = "Replace or recolor Otto, the auto-play icon.",
        ["uihider"] = "Hides parts of the game's own HUD, with separate playing and recording setups.",
        ["editor"] = "Level editor helpers: selected tile readouts, flip and rotate, decoration previews.",
    };
    private static string query = "";
    private static Chip chip = Chip.All;
    private static readonly List<Card> cards = [];
    public static void Create(RectTransform parent) {
        cards.Clear();
        RectTransform content = PageFactory.CreateScrollablePage(parent);
        GenerateUI.AddTextH1(GenerateUI.Row(content.transform))
            .gameObject.AddComponent<TextLocalization>().Init("FEATURES", "Features");
        TextMeshProUGUI line = GenerateUI.AddMutedText(GenerateUI.Row(content.transform, 26f), 17f, 0.45f, true);
        line.text = string.Format(CultureInfo.InvariantCulture, GenerateUI.Tr("FEATURES_LINE", "{0} of {1} on"),
            FeatureService.Features.Count(static h => h.Enabled), FeatureService.Features.Count);
        TextMeshProUGUI hint = GenerateUI.AddMutedText(GenerateUI.Row(content.transform, 26f), 16f, 0.4f, true);
        GenerateUI.WrapGrow(hint);
        GenerateUI.Localize(hint, "FEATURES_PAGE_HINT",
            "Click a feature to turn it on or off. The gear opens its settings. Click a category name to show or hide it in the sidebar.");
        Toolbar(content);
        foreach(NavCategory category in FeatureCategories.Togglable()) BuildCard(content, category);
        ApplyFilter();
    }
    private static void Toolbar(RectTransform content) {
        RectTransform row = GenerateUI.Row(content.transform);
        UIInput input = GenerateUI.Input(
            row,
            "",
            query,
            v => {
                query = v ?? "";
                ApplyFilter();
            },
            "Filter features",
            MainCore.Spr.Get(UISprite.MagnifyingGlass128),
            "features_filter",
            ChipsWidth + 8f
        );
        input.Placeholder.gameObject.AddComponent<TextLocalization>().Init("FEATURES_FILTER", "Filter features");
        input.InputField.characterLimit = 40;
        GameObject chipsObj = new("Chips");
        chipsObj.transform.SetParent(row, false);
        RectTransform chips = chipsObj.AddComponent<RectTransform>();
        chips.anchorMin = new Vector2(1f, 0f);
        chips.anchorMax = Vector2.one;
        chips.pivot = new Vector2(1f, 0.5f);
        chips.sizeDelta = new Vector2(ChipsWidth, 0f);
        HorizontalLayoutGroup layout = chipsObj.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 6f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;
        // No locale keys on the chips: localized labels are search results, and "On" finds nothing useful.
        GenerateUI.SegmentedControl(chips, new[] { Chip.All, Chip.On, Chip.Off }, ChipName, null, chip, v => {
            chip = v;
            ApplyFilter();
        });
        foreach(TextMeshProUGUI label in chips.GetComponentsInChildren<TextMeshProUGUI>()) {
            label.fontSize = 18f;
            GenerateUI.FitLine(label, 13f);
        }
    }
    private static string ChipName(Chip value) => value switch {
        Chip.On => GenerateUI.Tr("FEATURES_CHIP_ON", "On"),
        Chip.Off => GenerateUI.Tr("FEATURES_CHIP_OFF", "Off"),
        _ => GenerateUI.Tr("FEATURES_CHIP_ALL", "All"),
    };
    internal static string Norm(string text) {
        string normalized = StringUtils.Normalize(text);
        if(MainCore.Conf.Language == "ko-KR" && !string.IsNullOrEmpty(normalized))
            normalized = StringUtils.NormalizeToHangulChosung(normalized);
        return normalized;
    }
    private static void ApplyFilter() {
        string norm = Norm(query);
        bool searching = !string.IsNullOrWhiteSpace(norm);
        foreach(Card card in cards) {
            if(card.Object == null) continue;
            // A category with no features of its own is only there to be hidden.
            bool any = card.Tiles.Count == 0 && !searching && chip == Chip.All;
            foreach(Tile tile in card.Tiles) {
                bool match = (chip == Chip.All || (chip == Chip.On) == tile.Handle.Enabled)
                    && (!searching || tile.Haystack.Contains(norm));
                any |= match;
                if(tile.Object != null) tile.Object.SetActive(match);
            }
            card.Object.SetActive(any);
        }
    }
    private static void BuildCard(RectTransform content, NavCategory category) {
        List<FeatureService.Handle> features = FeatureCategories.In(category.Key);
        GameObject obj = new("Card_" + category.Key);
        obj.transform.SetParent(content, false);
        obj.AddComponent<RectTransform>();
        Image bg = obj.AddComponent<Image>();
        bg.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        bg.type = Image.Type.Sliced;
        bg.color = Color.Lerp(UIColors.PanelBG, UIColors.ObjectBG, 0.55f);
        bg.raycastTarget = false;
        VerticalLayoutGroup layout = obj.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(16, 16, 8, features.Count == 0 ? 8 : 16);
        layout.spacing = 8f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        Header(GenerateUI.Row(obj.transform, 34f), category, features);
        Card card = new() { Object = obj };
        cards.Add(card);
        if(features.Count == 0) return;
        RectTransform grid = TileGrid.Create(obj.transform, TileWidth, TileHeight, MaxColumns);
        string tab = MainCore.Tr.Get(category.LocaleKey, category.Title);
        foreach(FeatureService.Handle handle in features)
            card.Tiles.Add(new Tile {
                Object = BuildTile(grid, handle),
                Handle = handle,
                Haystack = Norm(tab + " " + MainCore.Tr.Get(handle.Info.NameKey, handle.Name) + " " + handle.Id),
            });
    }
    private static void Header(RectTransform row, NavCategory category, List<FeatureService.Handle> features) {
        TitleButton(row, category);
        if(features.Count == 0) return;
        TextMeshProUGUI count = GenerateUI.AddMutedText(row, 16f, 0.45f, true);
        count.alignment = TextAlignmentOptions.Right;
        count.raycastTarget = false;
        count.text = string.Format(CultureInfo.InvariantCulture, "{0} / {1}", features.Count(static h => h.Enabled), features.Count);
    }
    // Lit while the category is on the sidebar; pressing it hides or shows the category there.
    private static void TitleButton(RectTransform row, NavCategory category) {
        bool shown = FeatureCategories.IsEnabled(category.Key);
        GameObject obj = new("Title");
        obj.transform.SetParent(row, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.sizeDelta = Vector2.zero;
        Image bg = obj.AddComponent<Image>();
        bg.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        bg.type = Image.Type.Sliced;
        bg.color = shown ? UIColors.ObjectButton : UIColors.ObjectBG;
        HorizontalLayoutGroup layout = obj.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(12, 14, 0, 0);
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childForceExpandWidth = false;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = true;
        obj.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        Color ink = new(1f, 1f, 1f, shown ? 1f : OffAlpha);
        GameObject iconObj = new("Icon");
        iconObj.transform.SetParent(rect, false);
        LayoutElement iconSize = iconObj.AddComponent<LayoutElement>();
        iconSize.minWidth = iconSize.preferredWidth = TitleIcon;
        Image icon = iconObj.AddComponent<Image>();
        icon.sprite = CategoryIcon(category);
        icon.preserveAspect = true;
        icon.color = ink;
        icon.raycastTarget = false;
        TextMeshProUGUI title = GenerateUI.AddText(rect, true);
        title.fontSize = 17f;
        title.color = ink;
        title.raycastTarget = false;
        TextCompat.NoWrap(title);
        title.gameObject.AddComponent<TextLocalization>().Init(category.LocaleKey, category.Title);
        GenerateUI.AddPress(obj, button => {
            if(button == InputButton.Left) FeatureCategories.SetEnabled(category.Key, !FeatureCategories.IsEnabled(category.Key));
        });
        rect.AddToolTip("DESC_FEATURES_CATEGORY", "Shows or hides this category in the sidebar. Its features stay as they are.");
    }
    private static Sprite CategoryIcon(NavCategory category) {
        if(category.IconAsset != null) return SpriteRegistry.Get(category.IconAsset);
        UISprite icon = category.Key == "others" ? UISprite.Sparkles128 : category.Icon;
        return MainCore.Spr.Get(icon, TitleIcon * MainCore.Conf.UIScale);
    }
    private static GameObject BuildTile(Transform grid, FeatureService.Handle handle) {
        string id = handle.Id;
        GameObject cell = new("Tile_" + id);
        cell.transform.SetParent(grid, false);
        cell.AddComponent<RectTransform>();
        UIToggle toggle = GenerateUI.Toggle(
            cell.transform,
            true,
            handle.Enabled,
            v => FeatureService.SetEnabled(id, v),
            MainCore.Tr.Get(handle.Info.NameKey, handle.Name),
            "feature_" + id,
            0f
        );
        toggle.Label.GetComponent<TextLocalization>()?.Init(handle.Info.NameKey, handle.Name);
        toggle.Label.fontSize = 18f;
        toggle.Label.rectTransform.offsetMax = new Vector2(-OpenWidth, 0f);
        GenerateUI.FitLine(toggle.Label, 13f);
        toggle.CircleImage.gameObject.SetActive(false);
        // The change dot marks off as "not default", which every off tile would wear.
        toggle.ChangedImage.gameObject.SetActive(false);
        toggle.OnBindLabelCreated = StyleFeatureTileBind;
        if(toggle.Rect.Find("BindLabel") is RectTransform bind)
            StyleFeatureTileBind(bind, bind.GetComponentInChildren<TextMeshProUGUI>());
        Image bg = toggle.Rect.GetComponent<Image>();
        // A failed feature stays unlit, so its red name is readable.
        bool lit = handle.Enabled && handle.Error == null;
        bg.color = lit ? UIColors.ObjectButton : UIColors.ObjectBG;
        toggle.Label.color = new Color(1f, 1f, 1f, lit ? 1f : OffAlpha);
        // An off feature has no page to open.
        if(handle.Loaded) OpenButton(toggle.Rect, id);
        if(handle.Error != null) {
            toggle.Label.color = UIColors.SoftRed;
            toggle.Rect.AddToolTip(handle.Error.Length > 900 ? handle.Error[..900] + "…" : handle.Error);
        } else if(Descriptions.TryGetValue(id, out string description)) {
            toggle.Rect.AddToolTip("FEATURE_DESC_" + id.ToUpperInvariant(), description);
        }
        return cell;
    }
    private static void StyleFeatureTileBind(RectTransform bind, TextMeshProUGUI key) {
        bind.anchorMin = bind.anchorMax = new Vector2(1f, 0f);
        bind.pivot = new Vector2(1f, 0f);
        bind.anchoredPosition = new Vector2(-OpenWidth, 1f);
        bind.sizeDelta = new Vector2(120f, 14f);
        if(key != null) key.fontSize = 11f;
    }
    // Opens the feature's own page; the rest of the tile switches it.
    private static void OpenButton(RectTransform tile, string id) {
        GameObject obj = new("Open");
        obj.transform.SetParent(tile, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(1f, 0.5f);
        rect.sizeDelta = new Vector2(OpenWidth, 0f);
        obj.AddComponent<EmptyGraphic>().raycastTarget = true;
        GameObject iconObj = new("Icon");
        iconObj.transform.SetParent(rect, false);
        RectTransform iconRect = iconObj.AddComponent<RectTransform>();
        iconRect.sizeDelta = new Vector2(20f, 20f);
        Image icon = iconObj.AddComponent<Image>();
        icon.sprite = MainCore.Spr.Get(UISprite.Gear128, 20f);
        icon.raycastTarget = false;
        Color idle = new(1f, 1f, 1f, 0.45f);
        icon.color = idle;
        EventTrigger trigger = GenerateUI.AddPress(obj, button => {
            if(button != InputButton.Left) return;
            foreach(NavPage page in NavRegistry.AllVisible()) {
                if(FeaturePages.FeatureOf(page) != id) continue;
                MenuFactory.SetState(page.State);
                return;
            }
        }, false);
        UnityUtils.AddEvent(EventTriggerType.PointerEnter, _ => icon.color = Color.white, trigger);
        UnityUtils.AddEvent(EventTriggerType.PointerExit, _ => icon.color = idle, trigger);
    }
}
