using Quartz.Async;
using Quartz.Compat.Game;
using Quartz.Core;
using Quartz.IO;
using Quartz.Localization;
using Quartz.Resource;
using Quartz.UI.FacetUi;
using Quartz.UI.Generator;
using Quartz.UI.Objects;
using Quartz.UI.Panes;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Random = UnityEngine.Random;
using GTweens.Tweens;
using GTweens.Builders;
using GTweens.Extensions;
using Quartz.Tween;
using GTweens.Easings;
using GTweenExtensions = GTweens.Extensions.GTweenExtensions;
using TMPro;
namespace Quartz.UI;
public static partial class UICore {
    // Lunar-style hub: the hotkey lands here in reorganize mode, and "Settings" opens the full panel.
    private static void CreateReorganizeHub() {
        reorganizeHub = new GameObject("ReorganizeHub");
        reorganizeHub.transform.SetParent(canvasObj.transform, false);
        var rect = reorganizeHub.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(260f, 504f);
        reorganizeHubGroup = reorganizeHub.AddComponent<CanvasGroup>();
        GameObject logo = new("Logo");
        logo.transform.SetParent(rect, false);
        var logoRect = logo.AddComponent<RectTransform>();
        logoRect.anchorMin = new Vector2(0.5f, 1f);
        logoRect.anchorMax = new Vector2(0.5f, 1f);
        logoRect.pivot = new Vector2(0.5f, 1f);
        logoRect.sizeDelta = new Vector2(120f, 120f);
        logo.AddComponent<ThemeExempt>();
        QuartzLogo.Create(logoRect);
        GameObject wordmark = new("Wordmark");
        wordmark.transform.SetParent(rect, false);
        var wordmarkText = wordmark.AddComponent<TextMeshProUGUI>();
        wordmarkText.text = Info.DisplayName.ToUpperInvariant();
        wordmarkText.font = FontManager.GetFont(WordmarkFont);
        wordmarkText.fontSize = 28f;
        wordmarkText.characterSpacing = 6f;
        wordmarkText.color = new Color(1f, 1f, 1f, 0.92f);
        wordmarkText.alignment = TextAlignmentOptions.Center;
        wordmarkText.raycastTarget = false;
        wordmark.AddComponent<FontExempt>();
        var wordmarkRect = wordmark.GetComponent<RectTransform>();
        wordmarkRect.anchorMin = new Vector2(0f, 1f);
        wordmarkRect.anchorMax = new Vector2(1f, 1f);
        wordmarkRect.pivot = new Vector2(0.5f, 1f);
        wordmarkRect.sizeDelta = new Vector2(0f, 40f);
        wordmarkRect.anchoredPosition = new Vector2(0f, -128f);
        var layouts = GenerateUI.Button(rect, HubLayouts, "Layouts", "menu_kve_layouts");
        var lr = layouts.Rect;
        lr.anchorMin = new Vector2(0.5f, 0f);
        lr.anchorMax = new Vector2(0.5f, 0f);
        lr.pivot = new Vector2(0.5f, 0f);
        lr.sizeDelta = new Vector2(240f, 56f);
        lr.anchoredPosition = new Vector2(0f, 256f);
        hubLayouts = layouts.Rect.gameObject;
        var settings = GenerateUI.Button(rect, () => HubOpen(null), "Settings", "settings");
        var br = settings.Rect;
        br.anchorMin = new Vector2(0.5f, 0f);
        br.anchorMax = new Vector2(0.5f, 0f);
        br.pivot = new Vector2(0.5f, 0f);
        br.sizeDelta = new Vector2(240f, 56f);
        br.anchoredPosition = new Vector2(0f, 64f);
        var recover = GenerateUI.Button(rect, RecoverOverlays, "Bring Overlays On Screen", "reorganize_recover").SetSecondary();
        var rr = recover.Rect;
        rr.anchorMin = new Vector2(0.5f, 0f);
        rr.anchorMax = new Vector2(0.5f, 0f);
        rr.pivot = new Vector2(0.5f, 0f);
        rr.sizeDelta = new Vector2(240f, 56f);
        rr.anchoredPosition = new Vector2(0f, 192f);
        rr.AddToolTip("DESC_REORGANIZE_RECOVER", "Moves every overlay that sits partly or fully off the screen back inside it. Ctrl+Z puts them back.");
        GenerateUI.FitLine(recover.Label, 13f);
        GameObject positions = Quartz.Features.Overlay.SavedPositionsUI.CreateHubPanel(rect);
        var saved = GenerateUI.Button(rect, () => Quartz.Features.Overlay.SavedPositionsUI.Toggle(positions), "Saved Positions", "savedpos_open").SetSecondary();
        var sr = saved.Rect;
        sr.anchorMin = new Vector2(0.5f, 0f);
        sr.anchorMax = new Vector2(0.5f, 0f);
        sr.pivot = new Vector2(0.5f, 0f);
        sr.sizeDelta = new Vector2(240f, 56f);
        sr.anchoredPosition = new Vector2(0f, 128f);
        sr.AddToolTip("DESC_SAVEDPOS_OPEN", "Save where your overlays sit, name those spots, and load them again later.");
        var tour = GenerateUI.Button(rect, Quartz.UI.Tour.TourRunner.StartReorganize, "?", "reorganize_tour").SetSecondary();
        var tr = tour.Rect;
        tr.anchorMin = new Vector2(1f, 1f);
        tr.anchorMax = new Vector2(1f, 1f);
        tr.pivot = new Vector2(1f, 1f);
        tr.sizeDelta = new Vector2(44f, 44f);
        tr.anchoredPosition = Vector2.zero;
        tr.AddToolTip("DESC_REORGANIZE_TOUR", "Shows you around this screen.");
        GameObject hint = new("Hint");
        hint.transform.SetParent(rect, false);
        reorganizeHint = hint.AddComponent<TextMeshProUGUI>();
        reorganizeHint.font = FontManager.MenuFontAsset;
        reorganizeHint.fontSize = 17f;
        reorganizeHint.color = new Color(1f, 1f, 1f, 0.8f);
        reorganizeHint.alignment = TextAlignmentOptions.Center;
        reorganizeHint.raycastTarget = false;
        TextCompat.Wrap(reorganizeHint);
        var hintRect = hint.GetComponent<RectTransform>();
        hintRect.anchorMin = new Vector2(0.5f, 0f);
        hintRect.anchorMax = new Vector2(0.5f, 0f);
        hintRect.pivot = new Vector2(0.5f, 0f);
        hintRect.sizeDelta = new Vector2(480f, 64f);
        hintRect.anchoredPosition = new Vector2(0f, 260f);
        ResetReorganizeHint();
        var close = GenerateUI.Button(rect, () => Close(), "Close", "close").SetSecondary();
        var cr = close.Rect;
        cr.anchorMin = new Vector2(0.5f, 0f);
        cr.anchorMax = new Vector2(0.5f, 0f);
        cr.pivot = new Vector2(0.5f, 0f);
        cr.sizeDelta = new Vector2(240f, 56f);
        cr.anchoredPosition = Vector2.zero;
        // Behind the panel, so "Settings" opens the panel on top of the hub.
        reorganizeHub.transform.SetAsFirstSibling();
        reorganizeHub.SetActive(false);
        // Own canvas just under the overlays (28754+, under Facet's window bands at 29000+): dims the game, not the HUD being arranged.
        reorganizeDim = new GameObject("QuartzReorganizeDim");
        reorganizeDim.transform.SetParent(MainCore.Root.transform, false);
        var dimCanvas = reorganizeDim.AddComponent<Canvas>();
        dimCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        dimCanvas.sortingOrder = 28700;
        reorganizeDimGroup = reorganizeDim.AddComponent<CanvasGroup>();
        reorganizeDimGroup.blocksRaycasts = false;
        reorganizeDimGroup.interactable = false;
        var dim = new GameObject("Dim").AddComponent<Image>();
        dim.transform.SetParent(reorganizeDim.transform, false);
        dim.color = new Color(0f, 0f, 0f, 0.45f);
        dim.raycastTarget = false;
        var dimRect = dim.rectTransform;
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = Vector2.zero;
        dimRect.offsetMax = Vector2.zero;
        reorganizeDim.SetActive(false);
    }
    // The Layouts button: shown only while the key viewer layout switcher can open, which a door can learn after startup.
    private static GameObject hubLayouts;
    // The switcher opened from the hub draws under the hub's canvas: the hub hides until the switcher does.
    private static bool hubUnderSwitcher;
    private static void FitHub() {
        if(reorganizeHub == null || hubLayouts == null) return;
        bool layouts = FacetBridge.KvSwitcherUsable();
        hubLayouts.SetActive(layouts);
        if(reorganizeHint != null) reorganizeHint.rectTransform.anchoredPosition = new Vector2(0f, layouts ? 324f : 260f);
        ((RectTransform)reorganizeHub.transform).sizeDelta = new Vector2(260f, layouts ? 568f : 504f);
    }
    private static void HubLayouts() {
        FacetBridge.OpenKvSwitcher();
        if(!FacetBridge.KvSwitcherVisible() || reorganizeHubGroup == null) return;
        hubUnderSwitcher = true;
        reorganizeSeq?.CompleteAndKill();   // a fade still running would bring the hub back over it
        reorganizeHubGroup.alpha = 0f;
        reorganizeHubGroup.blocksRaycasts = false;
    }
    // Per frame: the hub comes back once the switcher over it hides.
    private static void TickHubUnderSwitcher() {
        if(!hubUnderSwitcher || FacetBridge.KvSwitcherVisible()) return;
        hubUnderSwitcher = false;
        if(reorganizeHubGroup == null) return;
        reorganizeHubGroup.blocksRaycasts = true;
        if(IsReorganizing) reorganizeHubGroup.alpha = 1f;
    }
    /// <summary>The classic menu on a page: over the hub when arranging, else opened.</summary>
    internal static void OpenClassicAt(string pageKey) {
        if(IsReorganizing) ShowPanelOverHub();
        else if(!isOpen) Open();
        int state = Nav.NavRegistry.StateFor(pageKey);
        if(state >= 0) Factory.MenuFactory.SetState(state);
    }
    // The new menu when it is wanted, on pageKey (null: Home the first time and else the page left); its close comes back to
    // the hub. One that fails to build turned Facet off, and the classic panel opens over the hub instead.
    internal static void HubOpen(string pageKey) {
        if(NewMenuWanted) {
            FacetBridge.OpenNewMenu(pageKey, fromClassic: true);   // leaves reorganize mode first: previews refuse to lease while arranging
            if(FacetBridge.NewMenuVisible()) {
                MenuHandOff.FromHub = true;
                return;
            }
            if(!IsReorganizing) OpenToHub();   // a build that failed after the hand-off took the hub down
        }
        ShowPanelOverHub();
    }
    private static TextMeshProUGUI reorganizeHint;
    private static void ResetReorganizeHint() {
        if(reorganizeHint == null) return;
        reorganizeHint.text = MainCore.Tr.Get("REORGANIZE_HUB_HINT",
            "Drag an overlay to move it, or a corner to resize it. Hold Alt to stop snapping. Ctrl+Z undoes a move.");
    }
    private static void RecoverOverlays() {
        int moved = Reorganizer.PullAllOnScreen();
        if(reorganizeHint == null) return;
        reorganizeHint.text = moved > 0
            ? string.Format(MainCore.Tr.Get("REORGANIZE_RECOVERED", "Moved {0} overlay(s) back on screen."), moved)
            : MainCore.Tr.Get("REORGANIZE_RECOVERED_NONE", "Every overlay is already on screen.");
    }
    private static void ShowPanelOverHub() {
        if(!IsReorganizing || Panel == null) return;
        panelOverHub = true;
        Panel.gameObject.SetActive(true);
        panelCanvasGroup.interactable = true;
        panelCanvasGroup.blocksRaycasts = true;
        reorganizeSeq?.Kill();
        reorganizeSeq = panelCanvasGroup.GTFade(Mathf.Clamp01(MainCore.Conf.PanelOpacity), 0.2f).SetEasing(Easing.OutSine);
        MainCore.TC.Play(reorganizeSeq);
    }
    private static void HidePanelToHub() {
        if(!IsReorganizing || Panel == null) return;
        panelOverHub = false;
        panelCanvasGroup.interactable = false;
        panelCanvasGroup.blocksRaycasts = false;
        reorganizeSeq?.Kill();
        reorganizeSeq = GTweenSequenceBuilder.New()
            .Join(panelCanvasGroup.GTFade(0f, 0.2f).SetEasing(Easing.OutSine))
            .AppendCallback(() => {
                if(IsReorganizing && !panelOverHub && Panel != null) Panel.gameObject.SetActive(false);
            })
            .Build();
        MainCore.TC.Play(reorganizeSeq);
    }
    // A rebuild (a feature toggled from the panel) lands back in the hub as it was, without the fades.
    private static void RestoreHub(bool overHub) {
        if(SharedLayoutOpen) return;
        EnterReorganize();
        reorganizeSeq?.CompleteAndKill();
        if(!overHub || Panel == null) return;
        panelOverHub = true;
        Panel.gameObject.SetActive(true);
        panelCanvasGroup.interactable = true;
        panelCanvasGroup.blocksRaycasts = true;
        panelCanvasGroup.alpha = Mathf.Clamp01(MainCore.Conf.PanelOpacity);
    }
    [Obsolete("The movable exit button was replaced by the centred hub; this does nothing.")]
    public static void ResetExitReorganizePosition() { }
    internal static void OpenToHub() {
        if(SharedLayoutOpen) return; // EnterReorganize would be refused and leave an invisible menu
        Open(true);
        // Hidden before the fade so the panel doesn't flash on its way out.
        if(panelCanvasGroup != null) panelCanvasGroup.alpha = 0f;
        EnterReorganize();
    }
    public static event Action<bool> OnReorganizeChanged;
    private static void RaiseReorganize(bool entering) {
        try {
            OnReorganizeChanged?.Invoke(entering);
        } catch(Exception e) {
            MainCore.Log.Err($"[UI] reorganize listener threw: {e.Message}");
        }
    }
    /// <summary>PrismLib's shared layout editor is open (inferred from its box reads, see PrismBridge). Overlays show while it is.</summary>
    public static bool SharedLayoutOpen { get; private set; }
    /// <summary>Some editor is moving Quartz's overlays: the reorganize hub or the shared layout editor. Never both.</summary>
    public static bool IsArranging => IsReorganizing || SharedLayoutOpen;
    public static event Action<bool> OnArrangingChanged;
    private static void SetReorganizing(bool value) {
        bool was = IsArranging;
        IsReorganizing = value;
        RaiseArranging(was);
    }
    private static void RaiseArranging(bool was) {
        if(was == IsArranging) return;
        try {
            OnArrangingChanged?.Invoke(IsArranging);
        } catch(Exception e) {
            MainCore.Log.Err($"[UI] arranging listener threw: {e.Message}");
        }
    }
    // The flag goes up before the hub closes, so IsArranging stays true across the hand-over.
    internal static void SetSharedLayout(bool open) {
        if(SharedLayoutOpen == open) return;
        bool was = IsArranging;
        SharedLayoutOpen = open;
        if(open) {
            // Both menus shut for good: neither hands back to the other over another mod's session.
            Dismiss(); // the menu (or its hub): the hotkey is ignored during a session, so it would only close via its X
            ExitReorganize(); // Close does it when the menu is open; this covers a hub without one
        }
        RaiseArranging(was);
    }
    // Pinned in the empty right inset of every Overlay page, so it stays put while the page scrolls.
    public static void EnterReorganize() {
        if(IsReorganizing || SharedLayoutOpen) return;
        EnsureBuilt();
        if(Panel == null) return;
        SetReorganizing(true);
        panelOverHub = false;
        ResetReorganizeHint();
        RaiseReorganize(true);
        if(panelCanvasGroup != null) {
            panelCanvasGroup.interactable = false;
            panelCanvasGroup.blocksRaycasts = false;
        }
        if(reorganizeHub != null) reorganizeHub.SetActive(true);
        FitHub();
        if(reorganizeHubGroup != null) reorganizeHubGroup.alpha = 0f;
        if(reorganizeDim != null) reorganizeDim.SetActive(true);
        if(reorganizeDimGroup != null) reorganizeDimGroup.alpha = 0f;
        reorganizeSeq?.Kill();
        reorganizeSeq = GTweenSequenceBuilder.New()
            .Join(panelCanvasGroup.GTFade(0f, 0.2f).SetEasing(Easing.OutSine))
            .Join(reorganizeHubGroup.GTFade(1f, 0.2f).SetEasing(Easing.OutSine))
            .Join(reorganizeDimGroup.GTFade(1f, 0.2f).SetEasing(Easing.OutSine))
            .AppendCallback(() => {
                if(IsReorganizing && Panel != null) Panel.gameObject.SetActive(false);
            })
            .Build();
        MainCore.TC.Play(reorganizeSeq);
    }
    public static void ExitReorganize() {
        if(!IsReorganizing) return;
        SetReorganizing(false);
        panelOverHub = false;
        Reorganizer.Deselect();
        RaiseReorganize(false);
        if(Panel != null) Panel.gameObject.SetActive(true);
        if(panelCanvasGroup != null) {
            panelCanvasGroup.interactable = true;
            panelCanvasGroup.blocksRaycasts = true;
        }
        reorganizeSeq?.Kill();
        reorganizeSeq = GTweenSequenceBuilder.New()
            .Join(panelCanvasGroup.GTFade(Mathf.Clamp01(MainCore.Conf.PanelOpacity), 0.2f).SetEasing(Easing.OutSine))
            .Join(reorganizeHubGroup.GTFade(0f, 0.2f).SetEasing(Easing.OutSine))
            .Join(reorganizeDimGroup.GTFade(0f, 0.2f).SetEasing(Easing.OutSine))
            .AppendCallback(() => {
                if(IsReorganizing) return;
                if(reorganizeHub != null) reorganizeHub.SetActive(false);
                if(reorganizeDim != null) reorganizeDim.SetActive(false);
            })
            .Build();
        MainCore.TC.Play(reorganizeSeq);
    }
}
