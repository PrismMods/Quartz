using Newtonsoft.Json.Linq;
using Quartz.Core;
using Quartz.Features.KeyViewer.Layout;
using Quartz.Resource;
using Quartz.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.Features.KeyViewer.Editor;
internal sealed class KvQuickPreview : MonoBehaviour {
    private const float Padding = 16f;
    private const float MaxScale = 1.6f;
    private sealed class Item {
        internal KvElement El;
        internal Image Fill;
        internal Image Border;
        internal Image Cursor;
        internal TextMeshProUGUI Label;
        internal Color Bg, BgOn, Edge, EdgeOn, Text, TextOn;
        internal KeyCode Key;
        internal bool Lit;
    }
    private RectTransform frame;
    private RectTransform content;
    private readonly List<Item> items = [];
    private float minX, minY, maxX, maxY;
    private Vector2 fittedFor = new(-1f, -1f);
    private KvElement highlight;
    internal static KvQuickPreview Create(RectTransform row, float rightInset) {
        GameObject obj = new("KvQuickPreview");
        obj.transform.SetParent(row, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = new Vector2(-rightInset, 0f);
        Image bg = obj.AddComponent<Image>();
        bg.sprite = MainCore.Spr.Get(UISliceSprite.Circle256P2048);
        bg.type = Image.Type.Sliced;
        bg.color = KvPalette.CanvasWell;
        bg.raycastTarget = false;
        obj.AddComponent<RectMask2D>();
        GameObject contentObj = new("Content");
        contentObj.transform.SetParent(rect, false);
        RectTransform content = contentObj.AddComponent<RectTransform>();
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
        content.pivot = new Vector2(0f, 1f);
        content.sizeDelta = Vector2.zero;
        contentObj.AddComponent<OverlayFontScope>().Key = KeyViewerOverlay.FontKey;
        KvQuickPreview preview = obj.AddComponent<KvQuickPreview>();
        preview.frame = rect;
        preview.content = content;
        return preview;
    }
    internal RectTransform Rect => frame;
    internal KvElement Highlight {
        get => highlight;
        set {
            highlight = value;
            foreach(Item item in items) if(item.Cursor != null) item.Cursor.enabled = ReferenceEquals(item.El, value);
        }
    }
    internal void Rebuild() {
        if(content == null) return;
        for(int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
        items.Clear();
        KvDocument doc = KvStore.Current;
        bool any = false;
        minX = minY = maxX = maxY = 0f;
        foreach(string tab in new[] { doc.SelectedTab, doc.SelectedFootTab }) {
            if(tab == null || !doc.HasTab(tab)) continue;
            foreach(KvElement el in doc.AllElements(tab)) {
                if(el.Hidden) continue;
                items.Add(Build(el));
                if(!any) {
                    minX = el.X;
                    minY = el.Y;
                    maxX = el.X + el.W;
                    maxY = el.Y + el.H;
                    any = true;
                    continue;
                }
                minX = Mathf.Min(minX, el.X);
                minY = Mathf.Min(minY, el.Y);
                maxX = Mathf.Max(maxX, el.X + el.W);
                maxY = Mathf.Max(maxY, el.Y + el.H);
            }
        }
        fittedFor = new Vector2(-1f, -1f);
        Highlight = highlight;
    }
    private Item Build(KvElement el) {
        bool boxed = el.Kind is KvElementKind.Key or KvElementKind.Stat;
        float radius = Mathf.Clamp(Float(el, "borderRadius", 10f), 0f, 100f);
        float width = Mathf.Clamp(Float(el, "borderWidth", 3f), 0f, 20f);
        (Image fill, Image border) = KeyViewerOverlay.NewBoxVisual(
            "Preview_" + el.Kind, content, el.X, el.Y, el.W, el.H, radius, Mathf.Max(0.1f, width)
        );
        Item item = new() {
            El = el,
            Fill = fill,
            Border = border,
            Key = el.Kind == KvElementKind.Key ? el.KeyCodeValue : KeyCode.None,
        };
        if(boxed) {
            item.Bg = KeyViewerOverlay.HexToColor(Str(el, "backgroundColor", "rgba(46, 46, 47, 0.9)"), 0.9f);
            item.BgOn = KeyViewerOverlay.HexToColor(Str(el, "activeBackgroundColor", "rgba(121, 121, 121, 0.9)"), 0.9f);
            item.Edge = KeyViewerOverlay.HexToColor(Str(el, "borderColor", "rgba(113, 113, 113, 0.9)"), 0.9f);
            item.EdgeOn = KeyViewerOverlay.HexToColor(Str(el, "activeBorderColor", "rgba(255, 255, 255, 0.9)"), 0.9f);
            item.Text = KeyViewerOverlay.HexToColor(Str(el, "fontColor", "rgba(121, 121, 121, 0.9)"), 1f);
            item.TextOn = KeyViewerOverlay.HexToColor(Str(el, "activeFontColor", "#FFFFFF"), 1f);
            if(width <= 0.01f) item.Edge.a = item.EdgeOn.a = 0f;
        } else {
            item.Bg = item.BgOn = new Color(0.18f, 0.18f, 0.2f, 0.45f);
            item.Edge = item.EdgeOn = new Color(0.6f, 0.6f, 0.65f, 0.4f);
            item.Text = item.TextOn = new Color(0.8f, 0.8f, 0.85f, 0.8f);
        }
        item.Label = KeyViewerOverlay.NewText(fill.transform, "Label", LabelOf(el), Float(el, "fontSize", 18f));
        RectTransform labelRect = item.Label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(2f, 2f);
        labelRect.offsetMax = new Vector2(-2f, -2f);
        item.Label.enableAutoSizing = true;
        item.Label.fontSizeMin = 0f;
        item.Label.fontSizeMax = Mathf.Max(8f, Float(el, "fontSize", 18f));
        GameObject cursorObj = new("Cursor");
        cursorObj.transform.SetParent(fill.transform, false);
        RectTransform cursorRect = cursorObj.AddComponent<RectTransform>();
        cursorRect.anchorMin = Vector2.zero;
        cursorRect.anchorMax = Vector2.one;
        cursorRect.offsetMin = new Vector2(-4f, -4f);
        cursorRect.offsetMax = new Vector2(4f, 4f);
        item.Cursor = cursorObj.AddComponent<Image>();
        item.Cursor.sprite = MainCore.Spr.Get(UISliceSprite.CircleOutline256P2048);
        item.Cursor.type = Image.Type.Sliced;
        item.Cursor.color = UIColors.ObjectActive;
        item.Cursor.raycastTarget = false;
        item.Cursor.enabled = false;
        Paint(item, false);
        return item;
    }
    private static void Paint(Item item, bool lit) {
        item.Lit = lit;
        item.Fill.color = lit ? item.BgOn : item.Bg;
        item.Border.color = lit ? item.EdgeOn : item.Edge;
        item.Label.color = lit ? item.TextOn : item.Text;
    }
    private void LateUpdate() {
        if(frame == null || content == null) return;
        Vector2 size = frame.rect.size;
        if(size != fittedFor && size.x > 1f && size.y > 1f) Fit(size);
        foreach(Item item in items) {
            if(item.Key == KeyCode.None) continue;
            bool held = Quartz.Game.HookKeys.Held(item.Key) || Input.GetKey(item.Key);
            if(held != item.Lit) Paint(item, held);
        }
        if(highlight != null) {
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f);
            foreach(Item item in items)
                if(item.Cursor != null && item.Cursor.enabled) {
                    Color c = UIColors.ObjectActive;
                    c.a = pulse;
                    item.Cursor.color = c;
                }
        }
    }
    private void Fit(Vector2 size) {
        fittedFor = size;
        float bw = Mathf.Max(1f, maxX - minX);
        float bh = Mathf.Max(1f, maxY - minY);
        float scale = Mathf.Min(MaxScale, Mathf.Min(
            Mathf.Max(1f, size.x - Padding * 2f) / bw,
            Mathf.Max(1f, size.y - Padding * 2f) / bh
        ));
        content.localScale = new Vector3(scale, scale, 1f);
        content.anchoredPosition = new Vector2(-(minX + maxX) * 0.5f * scale, (minY + maxY) * 0.5f * scale);
    }
    internal static string LabelOf(KvElement el) {
        string text = el.DisplayText;
        if(!string.IsNullOrEmpty(text)) return text;
        return el.Kind switch {
            KvElementKind.Key => el.KeyCodeValue == KeyCode.None
                ? MainCore.Tr.Get("KVQ_UNBOUND", "?")
                : KeyViewerOverlay.KeyCodeShortLabel(el.KeyCodeValue),
            KvElementKind.Stat => string.IsNullOrEmpty(el.StatType) ? "KPS" : el.StatType.ToUpperInvariant(),
            _ => "",
        };
    }
    private static float Float(KvElement el, string key, float fallback) => KvProps.Float(el.Raw, key, fallback);
    private static string Str(KvElement el, string key, string fallback) {
        JToken t = el.Raw[key];
        return t == null || t.Type != JTokenType.String ? fallback : t.ToString();
    }
}
