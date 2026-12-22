using Newtonsoft.Json.Linq;
using Quartz.Core;
using Quartz.Features.KeyViewer.Layout;
using Quartz.Resource;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Quartz.UI;
namespace Quartz.Features.KeyViewer.Editor;
internal sealed partial class KvCanvas {
    private const string DefaultBg = "rgba(46, 46, 47, 0.9)";
    private const string DefaultBorder = "rgba(113, 113, 113, 0.9)";
    private const string DefaultFont = "rgba(121, 121, 121, 0.9)";
    private TextMeshProUGUI zoomLabel;
    private int shownZoom = -1;
    private Visual BuildVisual(KvElement el) {
        bool image = el.Kind == KvElementKind.Image;
        float defaultRadius = image ? 0f : el.Kind == KvElementKind.Graph ? 8f : 10f;
        float defaultBorderWidth = image ? 0f : 3f;
        float radius = Mathf.Clamp(RawFloat(el, "borderRadius", defaultRadius), 0f, 100f);
        float borderWidth = Mathf.Clamp(RawFloat(el, "borderWidth", defaultBorderWidth), 0f, 20f);
        (Image fill, Image border) = KeyViewerOverlay.NewBoxVisual(
            "Kv_" + el.Kind, content, el.X, el.Y, el.W, el.H, radius, borderWidth
        );
        Visual v = new() {
            El = el,
            Rect = fill.rectTransform,
            Fill = fill,
            Border = border,
            Radius = radius,
            BorderWidth = borderWidth,
        };
        bool stat = el.Kind != KvElementKind.Key;
        v.Label = KeyViewerOverlay.NewText(fill.transform, "Label", "", RawFloat(el, "fontSize", stat ? 16f : 18f));
        RectTransform labelRect = v.Label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        if(el.Kind is KvElementKind.Key or KvElementKind.Stat) {
            v.Counter = KeyViewerOverlay.NewText(fill.transform, "Counter", "0", 16f);
            v.Counter.raycastTarget = false;
        }
        GameObject outlineObj = new("Selected");
        outlineObj.transform.SetParent(fill.transform, false);
        RectTransform outlineRect = outlineObj.AddComponent<RectTransform>();
        outlineRect.anchorMin = Vector2.zero;
        outlineRect.anchorMax = Vector2.one;
        outlineRect.offsetMin = new Vector2(-3f, -3f);
        outlineRect.offsetMax = new Vector2(3f, 3f);
        v.Outline = outlineObj.AddComponent<Image>();
        v.Outline.sprite = MainCore.Spr.Get(UISliceSprite.CircleOutline256P2048);
        v.Outline.type = Image.Type.Sliced;
        v.Outline.color = UIColors.ObjectActive;
        v.Outline.raycastTarget = false;
        v.Outline.enabled = false;
        return v;
    }
    private void Paint(Visual v, float scale = 1f) {
        KvElement el = v.El;
        bool image = el.Kind == KvElementKind.Image;
        v.Rect.anchoredPosition = new Vector2(el.X, -el.Y);
        v.Rect.sizeDelta = new Vector2(el.W, el.H);
        ApplyShape(v, el);
        float dim = (el.Hidden ? DimAlpha : 1f) * scale;
        bool hasImage = PaintImage(v, el, dim);
        Color bg = image
            ? KeyViewerOverlay.HexToColor(RawStr(el, "backgroundColor", "rgba(0, 0, 0, 0)"), 0f)
            : KeyViewerOverlay.HexToColor(RawStr(el, "backgroundColor", DefaultBg), 0.9f);
        if(!image && el.Raw["idleTransparent"] is JValue { Type: JTokenType.Boolean } it && it.ToObject<bool>())
            bg.a = 0f;
        if(image && !hasImage && bg.a <= 0.002f && el.Raw["backgroundGradient"] == null)
            bg = new Color(0.18f, 0.18f, 0.2f, 0.45f);
        v.Fill.color = Fade(bg, dim);
        bool hasBorder = v.BorderWidth > 0.01f;
        Color borderColor = image
            ? KeyViewerOverlay.HexToColor(RawStr(el, "borderColor", "rgba(255, 255, 255, 0)"), 0f)
            : KeyViewerOverlay.HexToColor(RawStr(el, "borderColor", DefaultBorder), 0.9f);
        if(!hasBorder) borderColor.a = 0f;
        if(image && !hasImage && borderColor.a <= 0.002f && el.Raw["borderGradient"] == null) {
            borderColor = new Color(0.6f, 0.6f, 0.65f, 0.55f);
            hasBorder = true;
        }
        v.Border.color = Fade(borderColor, dim);
        PaintGradients(v, el, dim, hasBorder);
        if(image) {
            bool showPlaceholder = !hasImage;
            if(v.Label != null) {
                v.Label.gameObject.SetActive(showPlaceholder);
                if(showPlaceholder) {
                    v.Label.color = Fade(new Color(0.8f, 0.8f, 0.85f, 0.8f), dim);
                    v.Label.text = KvLiveImages.Label(RawStr(el, "inactiveImage", ""));
                    v.Label.alignment = TextAlignmentOptions.Center;
                }
            }
            if(v.Outline != null) {
                v.Outline.enabled = scale >= 1f && selection.Contains(el);
                v.Outline.transform.SetAsLastSibling();
            }
            return;
        }
        KeyViewerOverlay.DmNoteSpec spec = CounterSpec(el);
        if(v.Label != null && v.Label.gameObject.activeSelf != el.LabelEnabled)
            v.Label.gameObject.SetActive(el.LabelEnabled);
        if(v.Label != null && el.LabelEnabled) {
            v.Label.text = LabelOf(el);
            KeyViewerOverlay.LayoutDmText(v.Label.rectTransform, spec);
            v.Label.alignment = KeyViewerOverlay.DmCounterAlignment(spec, false);
            KeyViewerOverlay.CssAnimGradient labelGrad = KeyViewerOverlay.ParseDmGradient(el.Raw["fontGradient"], dim);
            if(labelGrad != null) {
                v.Label.color = Color.white;
                string last = null;
                KeyViewerOverlay.ApplyGlyphGradient(v.Label, labelGrad, 0f, ref last);
            } else {
                v.Label.color = Fade(KeyViewerOverlay.HexToColor(RawStr(el, "fontColor", DefaultFont), 1f), dim);
                v.Label.ForceMeshUpdate();
            }
        }
        PaintCounter(v, el, spec, dim);
        if(v.Outline != null) {
            v.Outline.enabled = scale >= 1f && selection.Contains(el);
            v.Outline.transform.SetAsLastSibling();
        }
    }
    private void PaintGradients(Visual v, KvElement el, float dim, bool hasBorder) {
        KeyViewerOverlay.CssAnimGradient fillGrad = KeyViewerOverlay.ParseDmGradient(el.Raw["backgroundGradient"], dim);
        bool fillGradOn = fillGrad != null;
        if(fillGradOn) {
            EnsureFillMask(v);
            if(v.FillGrad == null) {
                GameObject obj = new("FillGrad");
                obj.transform.SetParent(v.Fill.transform, false);
                obj.AddComponent<RectTransform>();
                v.FillGrad = obj.AddComponent<RawImage>();
                v.FillGrad.raycastTarget = false;
                obj.transform.SetAsFirstSibling();
            }
            v.FillGrad.enabled = true;
            KeyViewerOverlay.ApplySurfaceGradient(v.FillGrad, fillGrad, el.W, el.H);
        } else if(v.FillGrad != null) {
            v.FillGrad.enabled = false;
        }
        if(v.FillMask != null) {
            bool hideFill = fillGradOn || v.Fill.color.a <= 0.002f;
            v.FillMask.showMaskGraphic = !hideFill;
            if(hideFill) v.Fill.color = Color.white;
        }
        KeyViewerOverlay.CssAnimGradient borderGrad = hasBorder
            ? KeyViewerOverlay.ParseDmGradient(el.Raw["borderGradient"], dim)
            : null;
        bool borderGradOn = borderGrad != null;
        if(borderGradOn) {
            if(v.BorderGradMask == null) {
                GameObject maskObj = new("BorderGradMask");
                maskObj.transform.SetParent(v.Fill.transform, false);
                RectTransform maskRt = maskObj.AddComponent<RectTransform>();
                maskRt.anchorMin = Vector2.zero;
                maskRt.anchorMax = Vector2.one;
                maskRt.offsetMin = Vector2.zero;
                maskRt.offsetMax = Vector2.zero;
                v.BorderGradMaskImage = maskObj.AddComponent<Image>();
                v.BorderGradMaskImage.type = Image.Type.Sliced;
                v.BorderGradMaskImage.raycastTarget = false;
                maskObj.AddComponent<Mask>().showMaskGraphic = false;
                GameObject gradObj = new("BorderGrad");
                gradObj.transform.SetParent(maskObj.transform, false);
                gradObj.AddComponent<RectTransform>();
                v.BorderGrad = gradObj.AddComponent<RawImage>();
                v.BorderGrad.raycastTarget = false;
                v.BorderGradMask = maskObj;
            }
            v.BorderGradMaskImage.sprite = MainCore.Spr.GetRing(
                Mathf.Max(0.5f, v.Radius), Mathf.Max(0.1f, v.BorderWidth));
            v.BorderGradMask.SetActive(true);
            KeyViewerOverlay.ApplySurfaceGradient(v.BorderGrad, borderGrad, el.W, el.H);
            v.Border.enabled = false;
        } else {
            if(v.BorderGradMask != null) v.BorderGradMask.SetActive(false);
            v.Border.enabled = true;
        }
    }
    private static void EnsureFillMask(Visual v) {
        if(v.FillMask != null) return;
        v.FillMask = v.Fill.GetComponent<Mask>() ?? v.Fill.gameObject.AddComponent<Mask>();
        v.FillMask.showMaskGraphic = true;
    }
    private bool PaintImage(Visual v, KvElement el, float dim) {
        string inactive = RawStr(el, "inactiveImage", "").Trim();
        string active = el.Kind == KvElementKind.Image ? "" : RawStr(el, "activeImage", "").Trim();
        string source = inactive.Length > 0 ? inactive : active;
        bool live = KvLiveImages.Is(el);
        if(!live) v.Live?.Follow(null, null, 0f, 0f);
        if(source.Length == 0) {
            if(v.KeyImage != null) v.KeyImage.enabled = false;
            return false;
        }
        Texture2D texture = live ? null : KeyViewerOverlay.ResolveImage(source, doc);
        if(!live && texture == null) {
            if(v.KeyImage != null) v.KeyImage.enabled = false;
            return false;
        }
        if(v.KeyImage == null) {
            EnsureFillMask(v);
            GameObject imageObj = new("KeyImage");
            imageObj.transform.SetParent(v.Fill.transform, false);
            v.KeyImage = imageObj.AddComponent<RawImage>();
            v.KeyImage.raycastTarget = false;
            imageObj.transform.SetSiblingIndex(v.FillGrad != null ? 1 : 0);
        }
        string specificFit = inactive.Length > 0
            ? RawStr(el, "idleImageFit", "")
            : RawStr(el, "activeImageFit", "");
        string defaultFit = el.Kind == KvElementKind.Image ? "contain" : "cover";
        string fit = specificFit.Length > 0 ? specificFit : RawStr(el, "imageFit", defaultFit);
        if(live) {
            LiveOf(v).Follow(source, fit, el.W, el.H);
        } else {
            KeyViewerOverlay.ApplyImageFit(v.KeyImage, texture, fit, el.W, el.H);
        }
        float opacity = el.Kind == KvElementKind.Image
            ? Mathf.Clamp01(RawFloat(el, "imageOpacity", 100f) / 100f)
            : 1f;
        v.KeyImage.color = new Color(1f, 1f, 1f, dim * opacity);
        if(live) return LiveOf(v).Showing;
        v.KeyImage.enabled = true;
        return true;
    }
    private KvLiveImage LiveOf(Visual v) {
        if(v.Live == null) {
            v.Live = KvLiveImage.On(v.KeyImage);
            v.Live.ShowingChanged = () => Paint(v, ghosts.Contains(v) ? GhostAlpha : 1f);
        }
        return v.Live;
    }
    private void PaintCounter(Visual v, KvElement el, KeyViewerOverlay.DmNoteSpec spec, float dim) {
        if(v.Counter == null) return;
        bool show = spec.CounterEnabled;
        v.Counter.gameObject.SetActive(show);
        if(!show) return;
        Transform parent = spec.CounterOutside ? content : v.Fill.transform;
        if(v.Counter.transform.parent != parent) v.Counter.transform.SetParent(parent, false);
        if(spec.CounterOutside) {
            KeyViewerOverlay.LayoutDmOutsideCounter(v.Counter.rectTransform, spec);
            v.Counter.alignment = TextAlignmentOptions.Center;
        } else {
            KeyViewerOverlay.LayoutDmText(v.Counter.rectTransform, spec);
            v.Counter.alignment = KeyViewerOverlay.DmCounterAlignment(spec, true);
        }
        v.Counter.fontSize = spec.CounterFontSize;
        KeyViewerOverlay.CssAnimGradient counterGrad = KeyViewerOverlay.ParseDmGradient(
            el.Raw["counter"]?["fillIdleGradient"], dim);
        if(counterGrad != null) {
            v.Counter.color = Color.white;
            string last = null;
            KeyViewerOverlay.ApplyGlyphGradient(v.Counter, counterGrad, 0f, ref last);
        } else {
            v.Counter.color = Fade(CounterColor(el), dim);
            v.Counter.ForceMeshUpdate();
        }
    }
    private static Color CounterColor(KvElement el) {
        string fontHex = RawStr(el, "fontColor", DefaultFont);
        string idle = el.Raw["counter"]?["fill"]?["idle"]?.ToString();
        return KeyViewerOverlay.HexToColor(string.IsNullOrEmpty(idle) ? fontHex : idle, 1f);
    }
    private static KeyViewerOverlay.DmNoteSpec CounterSpec(KvElement el) {
        JObject c = el.Raw["counter"] as JObject;
        bool stat = el.Kind == KvElementKind.Stat;
        KeyViewerOverlay.DmNoteSpec spec = new() {
            X = el.X,
            Y = el.Y,
            W = el.W,
            H = el.H,
            DisplayText = el.LabelEnabled ? LabelOf(el) : "",
            FontSize = Mathf.RoundToInt(RawFloat(el, "fontSize", stat ? 16f : 18f)),
            CounterEnabled = (el.Kind == KvElementKind.Key || stat)
                && (c?["enabled"] is not JValue { Type: JTokenType.Boolean } enabled || enabled.ToObject<bool>()),
            CounterFontSize = c?["fontSize"] is JValue { Type: JTokenType.Integer or JTokenType.Float } size
                ? size.ToObject<int>() : 16,
            CounterAlign = c?["align"]?.ToString() is { Length: > 0 } align ? align : "top",
            CounterGap = c?[KvCounterMigration.EdgeSpacing] is JValue { Type: JTokenType.Integer or JTokenType.Float } gap
                ? gap.ToObject<float>() : 6f,
            CounterOutside = string.Equals(c?["placement"]?.ToString(), "outside", StringComparison.OrdinalIgnoreCase),
        };
        return spec;
    }
    private void ApplyShape(Visual v, KvElement el) {
        if(v?.Fill == null || v.Border == null || el == null) return;
        bool image = el.Kind == KvElementKind.Image;
        float defaultRadius = image ? 0f : el.Kind == KvElementKind.Graph ? 8f : 10f;
        float defaultBorderWidth = image ? 0f : 3f;
        float radius = Mathf.Clamp(RawFloat(el, "borderRadius", defaultRadius), 0f, 100f);
        float borderWidth = Mathf.Clamp(RawFloat(el, "borderWidth", defaultBorderWidth), 0f, 20f);
        if(v.Label != null) v.Label.fontSize = RawFloat(el, "fontSize", el.Kind == KvElementKind.Key ? 18f : 16f);
        if(Mathf.Approximately(radius, v.Radius) && Mathf.Approximately(borderWidth, v.BorderWidth)
            && Mathf.Approximately(zoom, v.ShapeZoom)) return;
        v.Radius = radius;
        v.BorderWidth = borderWidth;
        v.ShapeZoom = zoom;
        v.Fill.sprite = MainCore.Spr.GetInsetFill(Mathf.Max(0.5f, radius), borderWidth > 0.01f ? borderWidth : 0f, zoom);
        v.Fill.pixelsPerUnitMultiplier = 1f;
        v.Border.sprite = MainCore.Spr.GetRing(Mathf.Max(0.5f, radius), Mathf.Max(0.1f, borderWidth), zoom);
    }
    private static Color Fade(Color c, float mul) {
        c.a *= mul;
        return c;
    }
    private static string LabelOf(KvElement el) {
        string text = el.DisplayText;
        if(!string.IsNullOrEmpty(text)) return text;
        return el.Kind switch {
            KvElementKind.Key => KeyViewerOverlay.KeyCodeShortLabel(el.KeyCodeValue),
            KvElementKind.Graph => "Graph",
            KvElementKind.Image => "Image",
            KvElementKind.Knob => "Knob",
            _ => string.IsNullOrEmpty(el.StatType) ? "Stat" : el.StatType,
        };
    }
    private static float RawFloat(KvElement el, string key, float fallback) {
        JToken t = el.Raw[key];
        if(t == null || t.Type == JTokenType.Null) return fallback;
        try {
            return t.ToObject<float>();
        } catch(Exception e) {
            Diag.Ignore(e);
            return fallback;
        }
    }
    private static string RawStr(KvElement el, string key, string fallback) {
        JToken t = el.Raw[key];
        return t == null || t.Type == JTokenType.Null ? fallback : t.ToString();
    }
    private void BuildZoomLabel() {
        GameObject pillObj = new("ZoomIndicator");
        pillObj.transform.SetParent(viewport, false);
        RectTransform pill = pillObj.AddComponent<RectTransform>();
        pill.anchorMin = Vector2.zero;
        pill.anchorMax = Vector2.zero;
        pill.pivot = Vector2.zero;
        pill.anchoredPosition = new Vector2(8f, 8f);
        pill.sizeDelta = new Vector2(52f, 24f);
        Image bg = pillObj.AddComponent<Image>();
        bg.sprite = MainCore.Spr.GetFilled(4f);
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0f, 0f, 0f, 0.5f);
        bg.raycastTarget = false;
        zoomLabel = KeyViewerOverlay.NewText(pill, "Zoom", "100%", 14f);
        RectTransform rect = zoomLabel.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        zoomLabel.alignment = TextAlignmentOptions.Center;
        zoomLabel.color = KvPalette.TextWhite;
        zoomLabel.raycastTarget = false;
    }
    private void SyncZoomLabel() {
        if(zoomLabel == null) return;
        int shown = Mathf.RoundToInt(zoom * 100f);
        if(shown == shownZoom) return;
        shownZoom = shown;
        zoomLabel.text = shown + "%";
    }
}
