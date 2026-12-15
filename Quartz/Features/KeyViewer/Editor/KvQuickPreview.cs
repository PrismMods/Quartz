using Newtonsoft.Json.Linq;
using Quartz.Core;
using Quartz.Features.KeyViewer.Layout;
using Quartz.Resource;
using Quartz.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.Features.KeyViewer.Editor;
internal enum KvPreviewMode { Layout, Demo, Held }
internal sealed class KvQuickPreview : MonoBehaviour {
    private const float Padding = 16f;
    private const float MaxScale = 1.6f;
    private const float DemoStep = 0.1f;
    private const float DemoHold = 0.14f;
    private const float DemoRest = 1.5f;
    private const float HeldRainRows = 1.5f;
    private const string DemoWord = "QUARTZ";
    private sealed class Item {
        internal KvElement El;
        internal Image Fill;
        internal Image Border;
        internal Image Cursor;
        internal TextMeshProUGUI Label;
        internal Color Bg, BgOn, Edge, EdgeOn, Text, TextOn;
        internal bool Lit;
        internal int Order = -1;
        internal int Count;
        internal int ShownCount = -1;
        internal TextMeshProUGUI Counter;
        internal KeyViewerOverlay.DmNoteSpec Spec;
        internal RawRain Drop;
    }
    private RectTransform frame;
    private RectTransform content;
    private readonly List<Item> items = [];
    private float minX, minY, maxX, maxY;
    private Vector2 fittedFor = new(-1f, -1f);
    private KvElement highlight;
    private KvPreviewMode mode;
    private Action<KvElement> onKeyClick;
    private RectTransform rainLayer;
    private RainManager rain;
    private float demoStart;
    private int keyCount;
    private (bool, bool, float, float, float, bool) builtFor;
    internal static KvQuickPreview Create(RectTransform row, float rightInset, KvPreviewMode mode = KvPreviewMode.Layout) {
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
        preview.mode = mode;
        return preview;
    }
    internal RectTransform Rect => frame;
    internal Action<KvElement> OnKeyClick {
        set => onKeyClick = value;
    }
    internal KvElement Highlight {
        get => highlight;
        set {
            highlight = value;
            foreach(Item item in items) if(item.Cursor != null) item.Cursor.enabled = ReferenceEquals(item.El, value);
        }
    }
    private static (bool, bool, float, float, float, bool) SettingsKey() {
        KeyViewerSettings conf = KeyViewerOverlay.Conf;
        return conf == null
            ? default
            : (conf.DmShowCounter, conf.DmNoteEffect, conf.DmNoteSpeed, conf.DmTrackHeight, conf.DmFadePx, conf.DmNoteReverse);
    }
    internal void Rebuild() {
        if(content == null) return;
        for(int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
        items.Clear();
        builtFor = SettingsKey();
        demoStart = KvClock.Now;
        keyCount = 0;
        KvDocument doc = KvStore.Current;
        List<KvElement> source = [];
        foreach(string tab in new[] { doc.SelectedTab, doc.SelectedFootTab }) {
            if(tab == null || !doc.HasTab(tab)) continue;
            foreach(KvElement el in doc.AllElements(tab)) if(!el.Hidden) source.Add(el);
        }
        if(mode != KvPreviewMode.Layout) source = DemoKeys(source);
        GameObject rainObj = new("Rain");
        rainObj.transform.SetParent(content, false);
        rainLayer = rainObj.AddComponent<RectTransform>();
        rainLayer.anchorMin = rainLayer.anchorMax = rainLayer.pivot = new Vector2(0f, 1f);
        rain = mode == KvPreviewMode.Layout ? null : rainObj.AddComponent<RainManager>();
        rain?.SetLayer(rainLayer);
        bool any = false;
        minX = minY = maxX = maxY = 0f;
        foreach(KvElement el in source) {
            Item built = Build(el);
            if(el.Kind == KvElementKind.Key) built.Order = keyCount++;
            items.Add(built);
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
        rainLayer.sizeDelta = new Vector2(Mathf.Max(1f, maxX), Mathf.Max(1f, maxY));
        if(rain != null) {
            List<KeyViewerOverlay.DmNoteSpec> specs = KeyViewerOverlay.PreviewKeySpecs(source);
            for(int i = 0; i < items.Count && i < specs.Count; i++) items[i].Spec = specs[i];
            if(mode == KvPreviewMode.Held && KeyViewerOverlay.PreviewTrackHeight > 0f)
                foreach(Item item in items) item.Drop = KeyViewerOverlay.SpawnPreviewRain(rain, item.Spec, demoStart - 1000f);
        }
        fittedFor = new Vector2(-1f, -1f);
        Highlight = highlight;
    }
    private static List<KvElement> DemoKeys(List<KvElement> layout) {
        List<KvElement> keys = layout.FindAll(el => el.Kind == KvElementKind.Key);
        keys.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
        List<KvElement> demo = [];
        if(keys.Count == 0) return demo;
        float x = 0f;
        foreach(char letter in DemoWord) {
            KvElement key = keys[demo.Count % keys.Count].Clone();
            float gap = Mathf.Max(2f, key.W * 0.08f);
            key.MoveTo(x, 0f);
            key.DisplayText = letter.ToString();
            key.Count = 0;
            demo.Add(key);
            x += key.W + gap;
        }
        return demo;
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
        item.Label = KeyViewerOverlay.NewText(fill.transform, "Label", onKeyClick != null ? BindingLabel(el) : LabelOf(el), Float(el, "fontSize", 18f));
        RectTransform labelRect = item.Label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(2f, 2f);
        labelRect.offsetMax = new Vector2(-2f, -2f);
        item.Label.enableAutoSizing = true;
        item.Label.fontSizeMin = 0f;
        item.Label.fontSizeMax = Mathf.Max(8f, Float(el, "fontSize", 18f));
        if(el.Kind == KvElementKind.Key) {
            item.Count = el.Count;
            if(builtFor.Item1 && mode == KvPreviewMode.Layout && onKeyClick == null) {
                labelRect.anchorMin = new Vector2(0f, 0.4f);
                item.Counter = KeyViewerOverlay.NewText(fill.transform, "Counter", "", Float(el, "fontSize", 18f) * 0.7f);
                RectTransform counterRect = item.Counter.rectTransform;
                counterRect.anchorMin = Vector2.zero;
                counterRect.anchorMax = new Vector2(1f, 0.45f);
                counterRect.offsetMin = new Vector2(2f, 2f);
                counterRect.offsetMax = new Vector2(-2f, 0f);
                item.Counter.enableAutoSizing = true;
                item.Counter.fontSizeMin = 0f;
                item.Counter.fontSizeMax = Mathf.Max(6f, Float(el, "fontSize", 18f) * 0.7f);
            }
        }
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
        if(onKeyClick != null && el.Kind == KvElementKind.Key) {
            fill.raycastTarget = true;
            KvElement target = el;
            Quartz.UI.Generator.GenerateUI.AddButton(fill.gameObject, b => {
                if(b == UnityEngine.EventSystems.PointerEventData.InputButton.Left) onKeyClick(target);
            });
        }
        return item;
    }
    private static void Paint(Item item, bool lit) {
        item.Lit = lit;
        item.Fill.color = lit ? item.BgOn : item.Bg;
        item.Border.color = lit ? item.EdgeOn : item.Edge;
        item.Label.color = lit ? item.TextOn : item.Text;
        if(item.Counter != null) item.Counter.color = item.Label.color;
    }
    private bool Down(Item item, float now) {
        if(mode == KvPreviewMode.Held) return true;
        if(mode != KvPreviewMode.Demo) return false;
        float period = Mathf.Max(2.5f, keyCount * DemoStep + DemoRest);
        float phase = (now - demoStart) % period;
        float at = item.Order * DemoStep;
        return phase >= at && phase < at + DemoHold;
    }
    private void LateUpdate() {
        if(frame == null || content == null) return;
        if(!SettingsKey().Equals(builtFor)) Rebuild();
        Vector2 size = frame.rect.size;
        if(size != fittedFor && size.x > 1f && size.y > 1f) Fit(size);
        KeyViewerSettings conf = KeyViewerOverlay.Conf;
        float now = KvClock.Now;
        bool rainOn = rain != null && KeyViewerOverlay.PreviewTrackHeight > 0f;
        foreach(Item item in items) {
            if(item.Order < 0) continue;
            bool down = Down(item, now);
            if(down != item.Lit) {
                Paint(item, down);
                if(down) {
                    item.Count++;
                    if(rainOn && item.Spec != null && item.Drop == null) item.Drop = KeyViewerOverlay.SpawnPreviewRain(rain, item.Spec, now);
                } else if(item.Drop != null) {
                    item.Drop.EndTime = now;
                    item.Drop = null;
                }
            }
            if(item.Counter != null && item.ShownCount != item.Count) {
                item.ShownCount = item.Count;
                item.Counter.SetText(conf != null && conf.CountFormatting ? item.Count.ToString("N0") : item.Count.ToString());
            }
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
        float track = rain != null ? KeyViewerOverlay.PreviewTrackHeight : 0f;
        if(mode == KvPreviewMode.Held) track = Mathf.Min(track, (maxY - minY) * HeldRainRows);
        float top = minY - track;
        float bw = Mathf.Max(1f, maxX - minX);
        float bh = Mathf.Max(1f, maxY - top);
        float scale = Mathf.Min(MaxScale, Mathf.Min(
            Mathf.Max(1f, size.x - Padding * 2f) / bw,
            Mathf.Max(1f, size.y - Padding * 2f) / bh
        ));
        content.localScale = new Vector3(scale, scale, 1f);
        content.anchoredPosition = new Vector2(-(minX + maxX) * 0.5f * scale, (top + maxY) * 0.5f * scale);
    }
    private static string BindingLabel(KvElement el) => el.Kind != KvElementKind.Key
        ? LabelOf(el)
        : el.KeyCodeValue == KeyCode.None
            ? MainCore.Tr.Get("KVQ_UNBOUND", "?")
            : KeyViewerOverlay.KeyCodeShortLabel(el.KeyCodeValue);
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
