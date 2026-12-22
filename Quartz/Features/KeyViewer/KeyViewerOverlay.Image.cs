using Newtonsoft.Json.Linq;
using Quartz.Core;
using Quartz.Features.KeyViewer.Layout;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.Features.KeyViewer;
public static partial class KeyViewerOverlay {
    private static readonly Dictionary<KvImageCacheKey, Texture2D> cssImages = [];
    private static readonly HashSet<string> cssImagePending = new(StringComparer.Ordinal);
    private static readonly object cssImageLock = new();
    internal static Texture2D ResolveImage(string src, KvDocument document = null) {
        if(string.IsNullOrWhiteSpace(src)) return null;
        string key = src.Trim();
        try {
            document ??= KvStore.Current;
            if(document != null && document.TryEmbeddedImage(
                key, out string dataBase64, out _, out object contentScope
            )) {
                KvImageCacheKey embeddedKey = KvImageCacheKey.Embedded(key, document, contentScope);
                if(cssImages.TryGetValue(embeddedKey, out Texture2D embedded)) return embedded;
                return TryDecodeImageBase64(dataBase64, out byte[] bytes)
                    ? Cache(embeddedKey, DecodeTex(bytes))
                    : null;
            }
            KvImageCacheKey cacheKey = KvImageCacheKey.External(key);
            if(cssImages.TryGetValue(cacheKey, out Texture2D cached)) return cached;
            if(key.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) {
                int comma = key.IndexOf(',');
                int b64 = key.IndexOf("base64", StringComparison.OrdinalIgnoreCase);
                if(comma > 0 && b64 > 0 && b64 < comma
                    && TryDecodeImageBase64(key.Substring(comma + 1), out byte[] bytes))
                    return Cache(cacheKey, DecodeTex(bytes));
                return null;
            }
            if(key.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || key.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) {
                string path = ImageCachePath(key);
                if(File.Exists(path)) return Cache(cacheKey, DecodeTex(ReadImageFile(path)));
                StartImageDownload(key, path);
                return null;
            }
            if(KvImageSafety.TryLocalPath(key, out string file) && File.Exists(file))
                return Cache(cacheKey, DecodeTex(ReadImageFile(file)));
        } catch(Exception ex) {
            MainCore.Log.Msg("[KeyViewer] CSS image load failed: " + ex.Message);
        }
        return null;
    }
    private static Texture2D Cache(KvImageCacheKey key, Texture2D tex) {
        if(tex != null) cssImages[key] = tex;
        return tex;
    }
    private static bool TryDecodeImageBase64(string value, out byte[] bytes) {
        bytes = null;
        if(!KvImageSafety.CanDecodeBase64(value)) return false;
        try {
            bytes = Convert.FromBase64String(value);
            return bytes.Length <= KvImageSafety.MaxEncodedBytes;
        } catch(FormatException e) {
            Diag.Ignore(e);
            bytes = null;
            return false;
        }
    }
    // A read or decode failure was logged since a picture import began, so the import does not log it a second time.
    private static bool imageFailLogged;
    private static byte[] ReadImageFile(string path) {
        FileInfo info = new(path);
        if(!info.Exists || info.Length <= 0 || info.Length > KvImageSafety.MaxEncodedBytes) return null;
        return File.ReadAllBytes(path);
    }
    // No ImageSharp type in here: compiling LoadTex resolves ImageSharp, so the bundled copy has to be loaded first.
    private static Texture2D DecodeTex(byte[] bytes) => KvBundle.EnsureLoaded() ? LoadTex(bytes) : null;
    private static Texture2D LoadTex(byte[] bytes) {
        if(!KvImageSafety.TryIdentify(bytes, out _, out SixLabors.ImageSharp.Formats.IImageFormat format))
            return null;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };
        bool loaded = false;
        try {
            loaded = tex.LoadImage(bytes);
        } catch(Exception e) { Diag.Ignore(e); }
        if(loaded) return tex;
        UnityEngine.Object.Destroy(tex);
        return LoadTexWithImageSharp(bytes, format);
    }
    private static Texture2D LoadTexWithImageSharp(
        byte[] bytes, SixLabors.ImageSharp.Formats.IImageFormat format
    ) {
        try {
            using SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32> image =
                KvImageSafety.LoadFirstFrameRgba32(bytes, format);
            int w = image.Width;
            int h = image.Height;
            Color32[] pixels = new Color32[w * h];
            image.ProcessPixelRows(accessor => {
                for(int y = 0; y < h; y++) {
                    ReadOnlySpan<SixLabors.ImageSharp.PixelFormats.Rgba32> row = accessor.GetRowSpan(y);
                    int dstRow = (h - 1 - y) * w;
                    for(int x = 0; x < w; x++) {
                        SixLabors.ImageSharp.PixelFormats.Rgba32 px = row[x];
                        pixels[dstRow + x] = new Color32(px.R, px.G, px.B, px.A);
                    }
                }
            });
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false) {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        } catch(Exception ex) {
            MainCore.Log.Msg("[KeyViewer] Extended image decode failed: " + ex.Message);
            imageFailLogged = true;
        }
        return null;
    }
    private static string ImageCachePath(string url) {
        string dir = Path.Combine(MainCore.Paths.RootPath, "CssImages");
        Directory.CreateDirectory(dir);
        string ext = Path.GetExtension(new Uri(url).AbsolutePath);
        if(ext.Length is < 2 or > 5) ext = ".png";
        return Path.Combine(dir, Hash(url) + ext);
    }
    private static void StartImageDownload(string url, string path) {
        lock(cssImageLock) { if(!cssImagePending.Add(url)) return; }
        StartCssDownload(url, path, "CSS image download failed",
            "QuartzCssImage", cssImageLock, cssImagePending, url);
    }
    private static void DisposeCssImageCache() {
        foreach(Texture2D tex in cssImages.Values)
            if(tex != null) UnityEngine.Object.Destroy(tex);
        cssImages.Clear();
    }
    private static void BuildKeyImage(Box box, DmNoteSpec spec) {
        if(!spec.HasImage || box.Fill == null) return;
        spec.IdleTex = ResolveImage(spec.InactiveImage);
        spec.ActiveTex = ResolveImage(spec.ActiveImage);
        if(spec.IdleTex == null && spec.ActiveTex == null) return;
        Mask mask = box.Fill.GetComponent<Mask>() ?? box.Fill.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = true;
        box.FillGradMask = mask;
        GameObject obj = new("KeyImage");
        obj.transform.SetParent(box.Fill.transform, false);
        RawImage ri = obj.AddComponent<RawImage>();
        ri.raycastTarget = false;
        obj.transform.SetAsFirstSibling();
        box.KeyImage = ri;
    }
    private static DmNoteSpec ParseImageSpec(JObject p) {
        DmNoteSpec spec = new() {
            IsImage = true,
            X = JFloat(p, "dx", 0f),
            Y = JFloat(p, "dy", 0f),
            W = Mathf.Max(1f, JFloat(p, "width", 120f)),
            H = Mathf.Max(1f, JFloat(p, "height", 120f)),
            Bg = HexToColor(JStr(p, "backgroundColor", "rgba(0, 0, 0, 0)"), 0f),
            Outline = HexToColor(JStr(p, "borderColor", "rgba(255, 255, 255, 0)"), 0f),
            FillGradient = ParseDmGradient(p["backgroundGradient"]),
            BorderGradient = ParseDmGradient(p["borderGradient"]),
            BorderRadius = Mathf.Clamp(JFloat(p, "borderRadius", 0f), 0f, 100f),
            BoxBorderWidth = Mathf.Clamp(JFloat(p, "borderWidth", 0f), 0f, 20f),
            InactiveImage = JOptionalString(p, "inactiveImage") ?? "",
            ImageFitDefault = JStr(p, "imageFit", "contain"),
            ImageOpacity = Mathf.Clamp01(JFloat(p, "imageOpacity", 100f) / 100f),
            LabelEnabled = false,
            CounterEnabled = false,
            NoteEnabled = false,
            CountKey = "image",
            DisplayText = "",
        };
        if(spec.BoxBorderWidth <= 0.01f) spec.Outline.a = 0f;
        return spec;
    }
    private static void AddDmNoteImage(int index, DmNoteSpec spec) {
        (Image fill, Image border) = NewBoxVisual(
            "DmNoteImage_" + index, buildRoot, spec.X, spec.Y, spec.W, spec.H,
            spec.BorderRadius, spec.BoxBorderWidth);
        fill.color = spec.Bg;
        bool hasBorder = spec.BoxBorderWidth > 0.01f;
        border.color = hasBorder
            ? spec.Outline
            : new Color(spec.Outline.r, spec.Outline.g, spec.Outline.b, 0f);
        Mask mask = null;
        if(spec.FillGradient != null) {
            mask = fill.GetComponent<Mask>() ?? fill.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            fill.color = Color.white;
            GameObject gradObj = new("ImageFillGrad");
            gradObj.transform.SetParent(fill.transform, false);
            gradObj.AddComponent<RectTransform>();
            RawImage ri = gradObj.AddComponent<RawImage>();
            ri.raycastTarget = false;
            gradObj.transform.SetAsFirstSibling();
            ApplySurfaceGradient(ri, spec.FillGradient, spec.W, spec.H);
        }
        bool live = KvLiveImages.Is(spec.InactiveImage);
        Texture2D tex = live ? null : ResolveImage(spec.InactiveImage);
        if(live || tex != null) {
            mask ??= fill.GetComponent<Mask>() ?? fill.gameObject.AddComponent<Mask>();
            if(spec.FillGradient == null && spec.Bg.a <= 0.002f) {
                mask.showMaskGraphic = false;
                fill.color = Color.white;
            } else if(spec.FillGradient == null) {
                mask.showMaskGraphic = true;
            }
            GameObject imgObj = new("StandaloneImage");
            imgObj.transform.SetParent(fill.transform, false);
            RawImage ri = imgObj.AddComponent<RawImage>();
            ri.raycastTarget = false;
            string fit = spec.ImageFitDefault.Length > 0 ? spec.ImageFitDefault : "contain";
            if(live) KvLiveImage.On(ri).Follow(spec.InactiveImage, fit, spec.W, spec.H);
            else ApplyImageFit(ri, tex, fit, spec.W, spec.H);
            ri.color = new Color(1f, 1f, 1f, spec.ImageOpacity);
        }
        if(hasBorder && spec.BorderGradient != null) {
            border.enabled = false;
            GameObject maskObj = new("ImageBorderGradientMask");
            maskObj.transform.SetParent(fill.transform, false);
            RectTransform maskRt = maskObj.AddComponent<RectTransform>();
            maskRt.anchorMin = Vector2.zero;
            maskRt.anchorMax = Vector2.one;
            maskRt.offsetMin = Vector2.zero;
            maskRt.offsetMax = Vector2.zero;
            Image maskImg = maskObj.AddComponent<Image>();
            maskImg.sprite = MainCore.Spr.GetRing(
                Mathf.Max(0.5f, spec.BorderRadius), Mathf.Max(0.1f, spec.BoxBorderWidth));
            maskImg.type = Image.Type.Sliced;
            maskImg.raycastTarget = false;
            maskObj.AddComponent<Mask>().showMaskGraphic = false;
            GameObject gradObj = new("ImageBorderGradient");
            gradObj.transform.SetParent(maskObj.transform, false);
            gradObj.AddComponent<RectTransform>();
            RawImage ri = gradObj.AddComponent<RawImage>();
            ri.raycastTarget = false;
            ApplySurfaceGradient(ri, spec.BorderGradient, spec.W, spec.H);
        } else {
            border.transform.SetAsLastSibling();
        }
    }
    private static void BuildGraphImage(RectTransform parent, DmNoteSpec spec) {
        if(!spec.HasImage) return;
        Texture2D tex = ResolveImage(spec.InactiveImage) ?? ResolveImage(spec.ActiveImage);
        if(tex == null) return;
        GameObject obj = new("GraphImage");
        obj.transform.SetParent(parent, false);
        RawImage ri = obj.AddComponent<RawImage>();
        ri.raycastTarget = false;
        obj.transform.SetAsFirstSibling();
        string fit = spec.ImageFitDefault.Length > 0 ? spec.ImageFitDefault : "cover";
        ApplyImageFit(ri, tex, fit, spec.W, spec.H);
        ri.color = Color.white;
    }
    private static void ApplyImageState(Box box, DmNoteSpec spec, bool pressed) {
        if(box.KeyImage == null) return;
        bool usingActive = pressed && spec.ActiveTex != null;
        Texture2D tex = usingActive ? spec.ActiveTex : spec.IdleTex;
        if(tex == null) {
            box.KeyImage.enabled = false;
            return;
        }
        box.KeyImage.enabled = true;
        string fit = usingActive
            ? Pick(spec.ActiveImageFit, spec.ImageFitDefault)
            : Pick(spec.IdleImageFit, spec.ImageFitDefault);
        if(!ReferenceEquals(tex, box.LastImageTex) || !string.Equals(fit, box.LastImageFit, StringComparison.Ordinal)) {
            ApplyImageFit(box.KeyImage, tex, fit, spec.W, spec.H);
            box.LastImageTex = tex;
            box.LastImageFit = fit;
        }
        box.KeyImage.color = Color.white;
    }
    private static string Pick(string specific, string fallback) =>
        specific.Length > 0 ? specific : fallback.Length > 0 ? fallback : "cover";
    internal static void ApplyImageFit(RawImage ri, Texture tex, string fit, float rw, float rh) =>
        ApplyImageFit(ri, tex, new Rect(0f, 0f, 1f, 1f), fit, rw, rh);
    internal static void ApplyImageFit(RawImage ri, Texture tex, Rect uv, string fit, float rw, float rh) {
        Vector2 size = FitImage(tex, ref uv, fit, rw, rh);
        ri.texture = tex;
        ri.uvRect = uv;
        if(size.x == rw && size.y == rh) Stretch(ri.rectTransform);
        else Center(ri.rectTransform, size.x, size.y);
    }
    // The size a picture is drawn at, centred in an rw x rh box. uv: the part of tex that is the picture (a negative size
    // mirrors it), cut down here to the part that shows.
    internal static Vector2 FitImage(Texture tex, ref Rect uv, string fit, float rw, float rh) {
        bool Is(string name) => string.Equals(fit, name, StringComparison.OrdinalIgnoreCase);
        float tw = Mathf.Max(tex.width * Mathf.Abs(uv.width), 1f), th = Mathf.Max(tex.height * Mathf.Abs(uv.height), 1f);
        if(Is("fill")) return new Vector2(rw, rh);
        if(Is("none")) return new Vector2(tw, th);
        float ra = rw / rh, ta = tw / th;
        if(Is("contain")) return ta > ra ? new Vector2(rw, rw / ta) : new Vector2(rh * ta, rh);
        float w = Mathf.Min(1f, ra / ta), h = Mathf.Min(1f, ta / ra);
        uv = new Rect(uv.x + uv.width * (1f - w) * 0.5f, uv.y + uv.height * (1f - h) * 0.5f, uv.width * w, uv.height * h);
        return new Vector2(rw, rh);
    }
    private static void Stretch(RectTransform rt) {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.localRotation = Quaternion.identity;
    }
    private static void Center(RectTransform rt, float w, float h) {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(w, h);
        rt.localRotation = Quaternion.identity;
    }
}
