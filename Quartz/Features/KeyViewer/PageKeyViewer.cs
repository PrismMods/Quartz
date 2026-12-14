using Quartz.Overlay;
using Quartz.Resource;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using Quartz.UI.Utility;
using UnityEngine;
namespace Quartz.Features.KeyViewer;
internal static partial class PageKeyViewer {
    private const float GutterWidth = 250f;
    private static Action<string, bool> activeShow;
    internal static void ShowQuickView() {
        if(KeyViewerOverlay.Conf != null && KvPageView.Normalize(KeyViewerOverlay.Conf.PageView) != KvPageView.Quick)
            activeShow?.Invoke(KvPageView.Quick, true);
    }
    public static void AppendTo(Transform content, UIScrollController pageScroll = null) {
        KeyViewerOverlay.EnsureConf();
        KeyViewerSettings conf = KeyViewerOverlay.Conf;
        RectTransform host = GenerateUI.MakeBody(content, "KvViewHost");
        void Show(string view, bool remember) {
            if(remember) {
                conf.PageView = KvPageView.Normalize(view);
                KeyViewerOverlay.Save();
            }
            for(int i = host.childCount - 1; i >= 0; i--) {
                GameObject old = host.GetChild(i).gameObject;
                old.SetActive(false);
                UnityEngine.Object.Destroy(old);
            }
            GenerateUI.PruneSections();
            if(KvPageView.Normalize(view) == KvPageView.Advanced) AppendAdvanced(host, conf, pageScroll, () => Show(KvPageView.Quick, true));
            else AppendQuick(host, conf, () => Show(KvPageView.Advanced, true));
            pageScroll?.ScrollTo(0f);
        }
        activeShow = Show;
        host.gameObject.AddComponent<KvCanvasTeardown>().OnDestroyed = () => {
            if(activeShow == (Action<string, bool>)Show) activeShow = null;
        };
        Show(conf.PageView, false);
        KvQuickTour.Hook(host);
    }
    private static void AppendAdvanced(RectTransform host, KeyViewerSettings conf, UIScrollController pageScroll, Action toQuick) {
        OverlayFontPicker.Dropdown(host, KeyViewerOverlay.FontKey, "keyviewer_font");
        RectTransform fontRow = (RectTransform)host.GetChild(host.childCount - 1);
        GutterButton(fontRow, toQuick, "Back to Quick Setup", "kvq_to_quick", "KvQuickBackButton").Rect.AddToolTip(
            "DESC_KVQ_TO_QUICK",
            "Go back to the simple page: pick a layout, press your keys, choose a look. Your layout stays as it is."
        );
        RectTransform editorBody = GenerateUI.MakeBody(host, "EditorMode");
        Action onEditorShown = AppendEditor(editorBody, conf, pageScroll);
        onEditorShown();
    }
    private static UIButton GutterButton(RectTransform row, Action onClick, string text, string id, string name, float right = 0f, float width = GutterWidth - 14f) {
        UIButton button = GenerateUI.Button(row, onClick, text, id, 0f);
        RectTransform rect = button.Rect;
        rect.name = name;
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.sizeDelta = new Vector2(width, 0f);
        rect.anchoredPosition = new Vector2(-right, 0f);
        return button;
    }
    private static UIButton IconGutterButton(RectTransform row, Action onClick, UISprite icon, string name, float right) {
        UIButton button = GutterButton(row, onClick, "", null, name, right, 50f);
        button.Label.text = "";
        GameObject iconObj = new("Icon");
        iconObj.transform.SetParent(button.Rect, false);
        RectTransform iconRect = iconObj.AddComponent<RectTransform>();
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.sizeDelta = new Vector2(26f, 26f);
        UnityEngine.UI.Image img = iconObj.AddComponent<UnityEngine.UI.Image>();
        img.sprite = Quartz.Core.MainCore.Spr.Get(icon);
        img.raycastTarget = false;
        return button;
    }
}
