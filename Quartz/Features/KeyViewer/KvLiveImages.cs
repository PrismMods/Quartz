using Newtonsoft.Json.Linq;
using Quartz.Core;
using Quartz.Features.KeyViewer.Layout;
using Quartz.UI.Generator;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.Features.KeyViewer;
// Pictures addons hand the key viewer (AddonContext.RegisterKeyViewerImage), such as a camera. An image element shows
// one when its source is "addon://<addon id>/<name>"; without the addon it stays in the layout and draws nothing.
internal static class KvLiveImages {
    private const string Scheme = "addon://";
    private const float NewWidth = 240f;
    private static readonly Rect Whole = new(0f, 0f, 1f, 1f);
    private sealed class Entry {
        internal string Label;
        internal Func<Texture> Texture;
        internal Func<Rect> Uv;
    }
    private static readonly Dictionary<string, Entry> entries = new(StringComparer.Ordinal);
    internal static string SourceOf(string addonId, string name) => Scheme + addonId + "/" + name;
    internal static bool Is(string source) => source != null && source.StartsWith(Scheme, StringComparison.Ordinal);
    internal static bool Is(KvElement el) => el.Kind == KvElementKind.Image && Is(el.Raw["inactiveImage"]?.ToString());
    internal static void Register(string source, string label, Func<Texture> texture, Func<Rect> uv) =>
        entries[source] = new Entry { Label = label, Texture = texture, Uv = uv };
    internal static void Unregister(string source) => entries.Remove(source);
    internal static List<string> Sources => [.. entries.Keys];
    internal static string Label(string source) => entries.TryGetValue(source ?? "", out Entry e)
        ? MainCore.Tr.Get(GenerateUI.LocaleKeyFromText("ADDON_", e.Label), e.Label)
        : MainCore.Tr.Get("KVI_KIND_IMAGE", "image");
    internal static string AddLabel(string source) =>
        string.Format(MainCore.Tr.Get("KVI_ADD_LIVE", "Add {0}"), Label(source));
    // The picture now, or null while there is none; uv is the part of the texture it shows, negative sizes mirror it.
    internal static Texture Read(string source, out Rect uv) {
        uv = Whole;
        if(!entries.TryGetValue(source, out Entry e)) return null;
        try {
            Texture texture = e.Texture();
            if(texture == null) return null;
            if(e.Uv != null) uv = e.Uv();
            return texture;
        } catch(Exception ex) {
            entries.Remove(source);
            MainCore.Log.Err($"[KeyViewer] {source} threw, so it is no longer drawn: {ex}");
            return null;
        }
    }
    internal static float Aspect(Texture texture, Rect uv) =>
        Mathf.Max(1f, texture.width * Mathf.Abs(uv.width)) / Mathf.Max(1f, texture.height * Mathf.Abs(uv.height));
    // A new element for source, centred on at, in the picture's own shape (16:9 until there is one).
    internal static KvElement NewElement(string source, Vector2 at) {
        Texture texture = Read(source, out Rect uv);
        float height = Mathf.Round(NewWidth / (texture != null ? Aspect(texture, uv) : 16f / 9f));
        JObject raw = KvPresets.NewImage(at, NewWidth, height, "cover");
        raw["inactiveImage"] = source;
        return KvElement.Wrap(raw, KvElementKind.Image);
    }
}
// Keeps a RawImage on its live source. The addon owns the texture and may replace it, resize it or have none yet.
internal sealed class KvLiveImage : MonoBehaviour {
    internal Action ShowingChanged { get; set; }
    internal bool Showing { get; private set; }
    private RawImage image;
    private string source, fit;
    private float width, height;
    private bool stale;
    private Texture shown;
    private int shownWidth, shownHeight;
    private Rect shownUv;
    internal static KvLiveImage On(RawImage image) {
        KvLiveImage live = image.GetComponent<KvLiveImage>() ?? image.gameObject.AddComponent<KvLiveImage>();
        live.image = image;
        return live;
    }
    // A null source hands the RawImage back to a still picture.
    internal void Follow(string source, string fit, float width, float height) {
        this.source = source;
        this.fit = fit;
        this.width = width;
        this.height = height;
        stale = true;
        enabled = source != null;
        if(source != null) Sync();
    }
    private void LateUpdate() {
        bool was = Showing;
        Sync();
        if(was != Showing) ShowingChanged?.Invoke();
    }
    private void Sync() {
        Texture texture = KvLiveImages.Read(source, out Rect uv);
        Showing = texture != null;
        if(image.enabled != Showing) image.enabled = Showing;
        if(texture == null) return;
        if(!stale && ReferenceEquals(texture, shown) && texture.width == shownWidth && texture.height == shownHeight
            && uv.min == shownUv.min && uv.size == shownUv.size) return;
        stale = false;
        shown = texture;
        shownWidth = texture.width;
        shownHeight = texture.height;
        shownUv = uv;
        KeyViewerOverlay.ApplyImageFit(image, texture, uv, fit, width, height);
    }
}
