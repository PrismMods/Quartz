using Quartz.UI.Generator;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Factory;
public static class PageFactory {
    public static RectTransform PagesContaner;
    private static readonly Dictionary<int, Quartz.UI.Nav.NavPage> unbuilt = [];
    // Set while a feature's page builds; its first scroll page gets the feature's on/off row on top.
    private static string switchFor;
    internal static void Clear() {
        unbuilt.Clear();
        Quartz.Features.FeaturePages.ClearSwitches();
        PagesContaner = null;
    }
    public static void EnsureBuilt(int state) {
        if(PagesContaner == null) return;
        if(!unbuilt.TryGetValue(state, out Quartz.UI.Nav.NavPage def)) return;
        unbuilt.Remove(state);
        RectTransform page = CreatePageBase(state);
        page.gameObject.SetActive(state == UICore.CurrentMenuState);
        switchFor = Quartz.Features.FeaturePages.FeatureOf(def);
        RectTransform target = null;
        try {
            target = def.OwnScroll ? page : CreateScrollablePage(page);
            def.Build(target);
        } catch(Exception e) {
            string owner = def.OwnerId == null ? "UI" : "Addon:" + def.OwnerId;
            Quartz.Core.MainCore.Log.Err($"[{owner}] page '{def.Key}' build threw: {e}");
            RectTransform fallback = def.OwnScroll || target == null ? CreateScrollablePage(page) : target;
            GenerateUI.AddMutedText(GenerateUI.Row(fallback, 40f)).text = $"'{def.Title}' failed to build — see log";
        } finally {
            switchFor = null;
        }
    }
    public static void EnsureAllBuilt() {
        if(unbuilt.Count == 0 || PagesContaner == null) return;
        int[] states = new int[unbuilt.Count];
        unbuilt.Keys.CopyTo(states, 0);
        for(int i = 0; i < states.Length; i++) EnsureBuilt(states[i]);
    }
    public static RectTransform CreatePages(GameObject panel) {
        GenerateUI.ClearSections();
        ToggleBinds.ClearLive();
        Quartz.Features.FeaturePages.ClearSwitches();
        UICore.Pages.Clear();
        unbuilt.Clear();
        GameObject pagesContainer = new("PagesContainer");
        pagesContainer.transform.SetParent(panel.transform, false);
        PagesContaner = pagesContainer.AddComponent<RectTransform>();
        PagesContaner.anchorMin = new Vector2(0, 0);
        PagesContaner.anchorMax = new Vector2(1, 1);
        PagesContaner.pivot = new Vector2(0.5f, 0.5f);
        PagesContaner.offsetMin = Vector2.zero;
        PagesContaner.offsetMax = new Vector2(0, -60);
        Quartz.UI.Nav.CorePages.EnsureRegistered();
        foreach(Quartz.UI.Nav.NavPage def in Quartz.UI.Nav.NavRegistry.AllVisible())
            unbuilt[def.State] = def;
        if(!unbuilt.ContainsKey(UICore.CurrentMenuState))
            UICore.CurrentMenuState = Quartz.UI.Nav.NavRegistry.FirstVisibleState();
        EnsureBuilt(UICore.CurrentMenuState);
        if(UICore.Pages.TryGetValue(UICore.CurrentMenuState, out RectTransform activePage)) {
            CanvasGroup cg = activePage.GetComponent<CanvasGroup>();
            cg.alpha = 1f;
            cg.interactable = true;
            cg.blocksRaycasts = true;
            activePage.gameObject.SetActive(true);
        }
        return PagesContaner;
    }
    public static RectTransform CreateScrollablePage(RectTransform parent) =>
        CreateScrollablePage(parent, out _);
    public static RectTransform CreateScrollablePage(RectTransform parent, out UIScrollController scrollController) {
        GameObject pad = new("Pad");
        pad.transform.SetParent(parent, false);
        RectTransform padRect = pad.AddComponent<RectTransform>();
        padRect.anchorMin = Vector2.zero;
        padRect.anchorMax = Vector2.one;
        padRect.pivot = new Vector2(0.5f, 0.5f);
        padRect.offsetMin = new Vector2(18f, 18f);
        padRect.offsetMax = new Vector2(-18f, -18f);
        GameObject viewport = new("Viewport");
        viewport.transform.SetParent(pad.transform, false);
        RectTransform viewportRect = viewport.AddComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = Vector2.zero;
        viewportRect.offsetMax = Vector2.zero;
        viewportRect.pivot = new Vector2(0.5f, 0.5f);
        viewport.AddComponent<EmptyGraphic>().raycastTarget = true;
        viewport.AddComponent<RectMask2D>();
        GameObject content = new("Content");
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRect = content.AddComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.offsetMin = Vector2.zero;
        contentRect.offsetMax = Vector2.zero;
        GenerateUI.FitVertical(content);
        scrollController = pad.AddComponent<UIScrollController>();
        scrollController.SetContent(contentRect, viewportRect);
        scrollController.gutter = -padRect.offsetMax.x;
        if(switchFor != null) {
            string id = switchFor;
            switchFor = null;
            Quartz.Features.FeaturePages.AddSwitch(contentRect, id);
        }
        return contentRect;
    }
    public static RectTransform CreatePageBase(int num) {
        GameObject obj = new($"Page{num}");
        obj.transform.SetParent(PagesContaner, false);
        // Keep InactiveOverlay as the last sibling on top of lazily built pages.
        obj.transform.SetAsFirstSibling();
        RectTransform rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        CanvasGroup cg = obj.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.interactable = false;
        cg.blocksRaycasts = false;
        Canvas pageCanvas = obj.AddComponent<Canvas>();
        pageCanvas.overrideSorting = false;
        obj.AddComponent<GraphicRaycaster>();
        UICore.Pages[num] = rt;
        return rt;
    }
}
