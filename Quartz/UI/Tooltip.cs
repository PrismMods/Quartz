using Quartz.Core;
using Quartz.Compat.Game;
using Quartz.Resource;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using GTweens.Tweens;
using TMPro;
namespace Quartz.UI;
public class Tooltip {
    private static GameObject obj;
    private static RectTransform rect;
    private static CanvasGroup canvas;
    private static TextMeshProUGUI text;
    private static Vector2 velocity;
    private static bool visible = false;
    private const float ShowDelay = 0.14f;
    private static float showTimer;
    public static void Initialize(Transform parent) {
        obj = new GameObject("Tooltip");
        obj.transform.SetParent(parent, false);
        rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = new(0.5f, 0.5f);
        rect.anchorMax = new(0.5f, 0.5f);
        rect.pivot = new(0f, 1f);
        canvas = obj.AddComponent<CanvasGroup>();
        canvas.alpha = 0f;
        canvas.blocksRaycasts = false;
        GameObject bg = new("Bg");
        bg.transform.SetParent(obj.transform, false);
        RectTransform bgRect = bg.AddComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        Image img = bg.AddComponent<Image>();
        img.color = new(0f, 0f, 0f, 0.85f);
        img.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        img.type = Image.Type.Sliced;
        GameObject t = new("Text");
        t.transform.SetParent(obj.transform, false);
        RectTransform tr = t.AddComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new(16f, 16f);
        tr.offsetMax = new(-16f, -16f);
        text = t.AddComponent<TextMeshProUGUI>();
        text.font = FontManager.MenuFontAsset;
        text.fontSize = 20f;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Left;
        text.characterSpacing = -3f;
        // Explicit: a fresh TMP text takes the game's TMP_Settings default, which may be no-wrap.
        TextCompat.Wrap(text);
    }
    public static void Tick() {
        if(!MainCore.Conf.Tooltip || !visible || obj == null) return;
        if(showTimer > 0f) {
            showTimer -= Time.unscaledDeltaTime;
            if(showTimer > 0f) return;
            seq?.Kill();
            seq = UITween.Float(() => canvas == null ? 1f : canvas.alpha, x => { if(canvas != null) canvas.alpha = x; }, 1f, 0.16f);
            return;
        }
        Vector2 target = ClampToScreen((Vector2)Input.mousePosition + (new Vector2(24f, -28f) * MainCore.Conf.UIScale));
        rect.position = Vector2.SmoothDamp(
            rect.position, target, ref velocity, 0.02f, float.PositiveInfinity, Time.unscaledDeltaTime);
    }
    // Keeps the whole box on screen; an overlay canvas maps world units to pixels.
    private static Vector2 ClampToScreen(Vector2 topLeft) {
        Vector2 size = rect.sizeDelta * rect.lossyScale.x;
        topLeft.x = Mathf.Clamp(topLeft.x, 0f, Mathf.Max(0f, Screen.width - size.x));
        topLeft.y = Mathf.Clamp(topLeft.y, Mathf.Min(size.y, Screen.height), Screen.height);
        return topLeft;
    }
    private static GTween seq;
    private const float TooltipMaxWidth = 560f;
    public static void Show(string tip) {
        if(!MainCore.Conf.Tooltip || obj == null) return;
        seq?.Kill();
        obj.SetActive(true);
        obj.transform.SetAsLastSibling();
        text.text = tip;
        Vector2 size = text.GetPreferredValues(tip, TooltipMaxWidth, 0f);
        size.x = Mathf.Min(size.x, TooltipMaxWidth);
        rect.sizeDelta = new(size.x + 32f, size.y + 32f);
        rect.position = ClampToScreen((Vector2)Input.mousePosition + new Vector2(20f, -20f));
        canvas.alpha = 0f;
        visible = true;
        showTimer = ShowDelay;
    }
    public static void Hide() {
        if(!MainCore.Conf.Tooltip || obj == null) return;
        seq?.Kill();
        showTimer = 0f;
        seq = UITween.Float(() => canvas == null ? 0f : canvas.alpha, x => { if(canvas != null) canvas.alpha = x; }, 0f, 0.16f,
            onComplete: () => {
                visible = false;
                if(obj != null) obj.SetActive(false);
            });
    }
    public static void Dispose() {
        visible = false;
        velocity = Vector2.zero;
        if(obj != null) Object.Destroy(obj);
        obj = null;
        rect = null;
        canvas = null;
        text = null;
    }
}
