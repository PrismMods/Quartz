using Newtonsoft.Json.Linq;
using Quartz.Compat.Game;
using Quartz.Core;
using Quartz.Features.KeyViewer.Layout;
using Quartz.UI.Generator;
using Quartz.UI.Objects;
using Quartz.UI.Objects.Impl;
using UnityEngine;
namespace Quartz.Features.KeyViewer.Editor;
internal sealed partial class KvInspector {
    private const string DefBg = "rgba(46, 46, 47, 0.9)";
    private const string DefBgActive = "rgba(121, 121, 121, 0.9)";
    private const string DefBorder = "rgba(113, 113, 113, 0.9)";
    private const string DefBorderActive = "rgba(255, 255, 255, 0.9)";
    private const string DefFont = "rgba(121, 121, 121, 0.9)";
    private const string DefFontActive = "#FFFFFF";
    private const string DefGraphBg = "rgba(17, 17, 20, 0.9)";
    private const string DefGraphBorder = "rgba(255, 255, 255, 0.1)";
    private const string DefImageBg = "rgba(0, 0, 0, 0)";
    private const string DefImageBorder = "rgba(255, 255, 255, 0)";
    private void BuildStyleTab(RectTransform root, List<UIObject> tracked, KvElement[] batch) {
        if(AllGraphs(batch)) {
            BuildGraphStyle(root, tracked, batch);
            return;
        }
        if(AllImages(batch)) {
            BuildImageStyle(root, tracked, batch);
            return;
        }
        KvElement[] boxes = NonGraphs(batch);
        Header(root, "KVI_SEC_COLORS", "Colors");
        ColorOrGradient(root, tracked, batch, "Background", "kvi_bg", "backgroundColor", "backgroundGradient", DefBg, 0.9f);
        if(boxes.Length > 0) ColorOrGradient(root, tracked, boxes, "Background (Pressed)", "kvi_bg_active", "activeBackgroundColor", "activeBackgroundGradient", DefBgActive, 0.9f);
        ColorOrGradient(root, tracked, batch, "Border", "kvi_border", "borderColor", "borderGradient", DefBorder, 0.9f);
        if(boxes.Length > 0) ColorOrGradient(root, tracked, boxes, "Border (Pressed)", "kvi_border_active", "activeBorderColor", "activeBorderGradient", DefBorderActive, 0.9f);
        if(boxes.Length > 0) ColorOrGradient(root, tracked, boxes, "Text", "kvi_font_color", "fontColor", "fontGradient", DefFont, 1f);
        if(boxes.Length > 0) ColorOrGradient(root, tracked, boxes, "Text (Pressed)", "kvi_font_color_active", "activeFontColor", "activeFontGradient", DefFontActive, 1f);
        if(boxes.Length > 0) {
            Flag(
                root, tracked, "Transparent When Idle", "kvi_idle_transparent", false,
                boxes, el => KvProps.Bool(el.Raw, "idleTransparent", false),
                (el, v) => el.Raw["idleTransparent"] = v
            ).Rect.AddToolTip(
                "DESC_KVI_IDLE_TRANSPARENT",
                "Hide the background while the key is up, keeping its border and label. The background colour is remembered."
            );
            Flag(
                root, tracked, "Transparent When Pressed", "kvi_active_transparent", false,
                boxes, el => KvProps.Bool(el.Raw, "activeTransparent", false),
                (el, v) => el.Raw["activeTransparent"] = v
            ).Rect.AddToolTip(
                "DESC_KVI_ACTIVE_TRANSPARENT",
                "Hide the background while the key is held, keeping its border and label."
            );
        }
        Header(root, "KVI_SEC_SHAPE", "Shape");
        Num(root, tracked, "Corner Radius", "kvi_radius", 10f, 0f, 100f, "0 px", 1f,
            batch, el => KvProps.Float(el.Raw, "borderRadius", 10f),
            (el, v) => el.Raw["borderRadius"] = v);
        Num(root, tracked, "Border Width", "kvi_border_width", 3f, 0f, 20f, "0.# px", 0.5f,
            batch, el => KvProps.Float(el.Raw, "borderWidth", 3f),
            (el, v) => el.Raw["borderWidth"] = v);
        if(boxes.Length > 0) {
            float defFont = boxes[0].Kind == KvElementKind.Key ? 18f : 16f;
            Num(root, tracked, "Font Size", "kvi_font_size", defFont, 1f, 200f, "0 px", 1f,
                boxes, el => KvProps.Int(el.Raw, "fontSize", (int)defFont),
                (el, v) => KvProps.SetInt(el.Raw, "fontSize", v));
            Num(root, tracked, "Press Scale", "kvi_press_scale", 100f, 25f, 200f, "0' %'", 1f,
                boxes, el => KvProps.Float(el.Raw, "quartzPressScale", 1f) * 100f,
                (el, v) => {
                    if(Mathf.Abs(v - 100f) < 0.5f) el.Raw.Remove("quartzPressScale");
                    else el.Raw["quartzPressScale"] = v / 100f;
                });
            Header(root, "KVI_SEC_FONT_STYLE", "Font Style");
            FontStyleRows(root, tracked, boxes, "kvi_font", el => el.Raw, el => el.Raw);
        }
        ImageRows(root, tracked, batch, boxes.Length > 0);
        CssRows(root, tracked, batch);
    }
    private const int ImagePathLimit = 1024;
    private static readonly string[] ImageFits = ["cover", "contain", "fill", "none"];
    private static readonly string[] ImagePickerExtensions = ["png", "jpg", "jpeg", "webp", "gif", "bmp"];
    private void ImageRows(RectTransform root, List<UIObject> tracked, KvElement[] batch, bool includeActive) {
        Header(root, "KVI_SEC_IMAGE", "Image");
        ImageField(root, tracked, batch, "kvi_image_idle", "Image (path or URL)", "inactiveImage")
            .Rect.AddToolTip(
                "DESC_KVI_IMAGE_IDLE",
                "Absolute file path, file:// or http(s):// URL, or data: URI. Web images download once and are cached. The image is clipped to the element's shape."
            );
        Btn(root, tracked, "Pick Image File", "kvi_image_pick", () => PickImageInto(batch, "inactiveImage"));
        if(includeActive) {
            ImageField(
                root, tracked, batch, "kvi_image_active", "Image While Pressed (path or URL)", "activeImage"
            ).Rect.AddToolTip(
                "DESC_KVI_IMAGE_ACTIVE",
                "Shown only while the key is held. Leave empty to keep the idle image while pressed."
            );
            Btn(root, tracked, "Pick Pressed Image", "kvi_image_pick_active", () => PickImageInto(batch, "activeImage"));
        }
        ImageFitSegments(root, batch, "cover");
    }
    private void PickImageInto(KvElement[] batch, string field) {
        string picked;
        try {
            picked = FileDialog.PickFile(
                "", "Image", ImagePickerExtensions,
                MainCore.Tr.Get("KVI_IMAGE_PICK_TITLE", "Select image")
            );
        } catch(Exception ex) {
            MainCore.Log.Msg("[KeyViewer] Image picker failed: " + ex.Message);
            return;
        }
        if(string.IsNullOrEmpty(picked)) return;
        Edit(() => {
            foreach(KvElement el in batch) el.Raw[field] = picked;
        });
        Push();
    }
    private void ImageFitSegments(RectTransform root, KvElement[] batch, string fallbackFit) => Segments(
        root, ImageFits, ImageFitName, ImageFitKey,
        MatchMulti(ImageFits, batch, el => KvProps.Str(el.Raw, "imageFit", fallbackFit), fallbackFit),
        v => {
            Edit(() => {
                foreach(KvElement el in batch) {
                    if(v == fallbackFit) el.Raw.Remove("imageFit");
                    else el.Raw["imageFit"] = v;
                }
            });
            Push();
        }
    );
    private UIInput ImageField(
        RectTransform root, List<UIObject> tracked, KvElement[] batch,
        string id, string placeholder, string field
    ) => TextField(
        root, tracked, batch, id, placeholder,
        el => KvProps.Str(el.Raw, field, ""),
        (el, v) => {
            string s = (v ?? "").Trim();
            if(s.Length == 0) el.Raw.Remove(field);
            else el.Raw[field] = s;
        }, ImagePathLimit
    );
    private static string ImageFitName(string s) => s switch {
        "contain" => MainCore.Tr.Get("KVI_IMGFIT_CONTAIN", "Contain"),
        "fill" => MainCore.Tr.Get("KVI_IMGFIT_FILL", "Stretch"),
        "none" => MainCore.Tr.Get("KVI_IMGFIT_NONE", "None"),
        _ => MainCore.Tr.Get("KVI_IMGFIT_COVER", "Cover"),
    };
    private static string ImageFitKey(string s) => s switch {
        "contain" => "KVI_IMGFIT_CONTAIN",
        "fill" => "KVI_IMGFIT_FILL",
        "none" => "KVI_IMGFIT_NONE",
        _ => "KVI_IMGFIT_COVER",
    };
    private const int ClassNameLimit = 96;
    private void CssRows(RectTransform root, List<UIObject> tracked, KvElement[] batch) {
        Header(root, "KVI_SEC_CSS", "Custom CSS");
        Flag(
            root, tracked, "Inline Styles Priority", "kvi_inline_priority", false,
            batch, el => el.UseInlineStyles,
            (el, v) => el.UseInlineStyles = v
        ).Rect.AddToolTip(
            "DESC_KVI_INLINE_PRIORITY",
            "Keep this element's own colours, sizes and press scale even when the custom stylesheet sets them. CSS-only effects such as gradients, glows and pseudo layers still apply."
        );
        TextField(
            root, tracked, batch, "kvi_class", "Class (custom CSS)",
            el => el.ClassName, (el, v) => el.ClassName = v, ClassNameLimit
        ).Rect.AddToolTip(
            "DESC_KVI_CLASS",
            "Space-separated class names for the custom stylesheet. A rule such as .blue[data-state=\"active\"] then targets this element."
        );
    }
    private void FontStyleRows(RectTransform root, List<UIObject> tracked, KvElement[] batch,
        string idPrefix, Func<KvElement, JObject> read, Func<KvElement, JObject> write) {
        Flag(root, tracked, "Bold", idPrefix + "_bold", false,
            batch, el => KvProps.Int(read(el), "fontWeight", 400) >= 600,
            (el, v) => {
                if(v) write(el)["fontWeight"] = 700;
                else write(el).Remove("fontWeight");
            });
        FontStyleFlag(root, tracked, batch, "Italic", idPrefix + "_italic", "fontItalic", read, write);
        FontStyleFlag(root, tracked, batch, "Underline", idPrefix + "_underline", "fontUnderline", read, write);
        FontStyleFlag(root, tracked, batch, "Strikethrough", idPrefix + "_strikethrough", "fontStrikethrough", read, write);
    }
    private void FontStyleFlag(RectTransform root, List<UIObject> tracked, KvElement[] batch,
        string label, string id, string field, Func<KvElement, JObject> read, Func<KvElement, JObject> write)
        => Flag(root, tracked, label, id, false,
            batch, el => KvProps.Bool(read(el), field, false),
            (el, v) => {
                if(v) write(el)[field] = true;
                else write(el).Remove(field);
            });
    private void BuildGraphStyle(RectTransform root, List<UIObject> tracked, KvElement[] batch) {
        Header(root, "KVI_SEC_COLORS", "Colors");
        ColorOrGradient(root, tracked, batch, "Background", "kvi_bg", "backgroundColor", "backgroundGradient", DefGraphBg, 0.9f);
        ColorOrGradient(root, tracked, batch, "Border", "kvi_border", "borderColor", "borderGradient", DefGraphBorder, 0.1f);
        Header(root, "KVI_SEC_SHAPE", "Shape");
        Num(root, tracked, "Corner Radius", "kvi_radius", 8f, 0f, 100f, "0 px", 1f,
            batch, el => KvProps.Float(el.Raw, "borderRadius", 8f),
            (el, v) => el.Raw["borderRadius"] = v);
        Num(root, tracked, "Border Width", "kvi_border_width", 3f, 0f, 20f, "0.# px", 0.5f,
            batch, el => KvProps.Float(el.Raw, "borderWidth", 3f),
            (el, v) => el.Raw["borderWidth"] = v);
        ImageRows(root, tracked, batch, false);
        CssRows(root, tracked, batch);
    }
    private void BuildImageStyle(RectTransform root, List<UIObject> tracked, KvElement[] batch) {
        Header(root, "KVI_SEC_IMAGE", "Image");
        Num(root, tracked, "Image Opacity", "kvi_image_opacity", 100f, 0f, 100f, "0' %'", 1f,
            batch, el => KvProps.Int(el.Raw, "imageOpacity", 100),
            (el, v) => KvProps.SetInt(el.Raw, "imageOpacity", v));
        Header(root, "KVI_SEC_COLORS", "Colors");
        ColorOrGradient(root, tracked, batch, "Background", "kvi_bg", "backgroundColor", "backgroundGradient", DefImageBg, 0f);
        ColorOrGradient(root, tracked, batch, "Border", "kvi_border", "borderColor", "borderGradient", DefImageBorder, 0f);
        Header(root, "KVI_SEC_SHAPE", "Shape");
        Num(root, tracked, "Corner Radius", "kvi_radius", 0f, 0f, 100f, "0 px", 1f,
            batch, el => KvProps.Float(el.Raw, "borderRadius", 0f),
            (el, v) => el.Raw["borderRadius"] = v);
        Num(root, tracked, "Border Width", "kvi_border_width", 0f, 0f, 20f, "0 px", 1f,
            batch, el => KvProps.Float(el.Raw, "borderWidth", 0f),
            (el, v) => el.Raw["borderWidth"] = v);
    }
    private void ColorOrGradient(
        RectTransform root, List<UIObject> tracked, KvElement[] batch,
        string label, string id, string solidField, string gradField, string def, float defAlpha
    ) => ColorOrGradient(
        root, tracked, batch, label, id,
        el => el.Raw, el => el.Raw,
        el => el.Raw, el => el.Raw,
        solidField, gradField, _ => def, defAlpha
    );
    private void ColorOrGradient(
        RectTransform root, List<UIObject> tracked, KvElement[] batch,
        string label, string id,
        Func<KvElement, JObject> readSolidObj, Func<KvElement, JObject> writeSolidObj,
        Func<KvElement, JObject> readGradObj, Func<KvElement, JObject> writeGradObj,
        string solidField, string gradField, Func<KvElement, string> def, float defAlpha
    ) {
        bool anyGradient = false;
        foreach(KvElement el in batch) {
            if(KvProps.HasDmGradient(readGradObj(el), gradField)) {
                anyGradient = true;
                break;
            }
        }
        Flag(
            root, tracked, label + " Gradient", id + "_grad", false,
            batch, el => KvProps.HasDmGradient(readGradObj(el), gradField),
            (el, on) => {
                if(on) {
                    JObject target = writeGradObj(el);
                    string fallback = def(el);
                    Color baseColor = KvProps.Color(readSolidObj(el), solidField, fallback, defAlpha);
                    KvProps.EnableDmGradient(target, gradField, solidField, KvProps.ToCss(baseColor), baseColor.a);
                } else {
                    KvProps.DisableDmGradient(readGradObj(el), gradField);
                }
            },
            rebuild: true
        );
        Color defColor = KeyViewerOverlay.HexToColor(def(batch[0]), defAlpha);
        if(!anyGradient) {
            Colour(
                root, tracked, label, id, defColor, batch,
                el => KvProps.Color(readSolidObj(el), solidField, def(el), defAlpha),
                (el, c) => KvProps.SetColor(writeSolidObj(el), solidField, c), true
            );
            return;
        }
        Colour(
            root, tracked, label + " (Start)", id + "_grad_start", defColor, batch,
            el => KvProps.DmGradientStopColor(readGradObj(el), gradField, false, solidField, def(el), defAlpha),
            (el, c) => KvProps.SetDmGradientStop(writeGradObj(el), gradField, false, c, solidField, def(el), defAlpha), true
        );
        Colour(
            root, tracked, label + " (End)", id + "_grad_end", defColor, batch,
            el => KvProps.DmGradientStopColor(readGradObj(el), gradField, true, solidField, def(el), defAlpha),
            (el, c) => KvProps.SetDmGradientStop(writeGradObj(el), gradField, true, c, solidField, def(el), defAlpha), true
        );
        Num(
            root, tracked, label + " Angle", id + "_grad_angle", 90f, 0f, 360f, "0°", 5f,
            batch, el => KvProps.DmGradientAngle(readGradObj(el), gradField),
            (el, v) => KvProps.SetDmGradientAngle(writeGradObj(el), gradField, v, solidField, def(el), defAlpha)
        );
    }
}
