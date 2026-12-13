using Quartz.Core;
using Quartz.UI;
using UnityEngine;
using Object = UnityEngine.Object;
namespace Quartz.Resource;
public enum UISprite {
    QuartzLogo = 0,
    OV5LogoOutline256 = 1,
    Circle256 = 2,
    X128 = 3,
    Monitor128 = 4,
    Gear128 = 5,
    Text128 = 6,
    Image128 = 7,
    Book128 = 8,
    Star128 = 9,
    ToggleCircle128 = 10,
    Triangle128 = 11,
    Power128 = 12,
    MagnifyingGlass128 = 13,
    Gamepad128 = 14,
    Wrench128 = 15,
    AdjustmentsHorizontal128 = 16,
    Users128 = 17,
    ClockRewind128 = 18,
    Trash128 = 19,
    QuantumQ = 20,
    TufLogo = 21,
    Move128 = 22,
    Eraser128 = 23,
    Layer128 = 24,
    Primary128 = 25,
    Broom128 = 26,
    Grid128 = 27,
    Plus128 = 28,
    PlusBold128 = 29,
    Minus128 = 30,
    Reset128 = 31,
    TurnArrow128 = 32,
    EyeOpen128 = 33,
    EyeClosed128 = 34,
    Palette128 = 35,
    Note128 = 36,
    ChevronDown128 = 37,
    Folder128 = 38,
    QuestionMarkCircle128 = 39,
    House128 = 40,
    Sparkles128 = 41,
    Pencil128 = 42,
    Planet128 = 43,
    Message128 = 44,
    Code128 = 45,
    QuartzLogoFace = 46,
    QuartzLogoShade = 47,
    QuartzLogoTint = 48,
    QuartzLogoShard = 49,
}
public enum UISliceSprite {
    Circle256P1024 = 0,
    Circle256P2048 = 1,
    CircleHalf256P1024 = 2,
    CircleOutline256P1024 = 3,
    CircleOutline256P2048 = 4,
}
public sealed class SpriteManager(ResourceManager resource) : IDisposable {
    private readonly ResourceManager resource = resource;
    private readonly Dictionary<string, Sprite> namedCache = [];
    private readonly Dictionary<(string, float, Vector4), Sprite> namedSlicedCache = [];
    private readonly Dictionary<Asset, Sprite> assetCache = [];
    private readonly Dictionary<(Asset, float, Vector4), Sprite> assetSlicedCache = [];
    private readonly Dictionary<(UISprite, int), Sprite> downscaledCache = [];
    private readonly Dictionary<UISliceSprite, Sprite> sliceCache = [];
    private readonly Dictionary<float, Sprite> filledCache = [];
    private readonly Dictionary<(float, float, float), Sprite> ringCache = [];
    private readonly Dictionary<(float, float, float), Sprite> insetFillCache = [];
    private readonly Dictionary<(float, float, bool), Sprite> keyShapeCache = [];
    public static Sprite Create(Texture2D texture)
        => texture == null ? null : Sprite.Create(
            texture,
            new Rect(0, 0, texture.width, texture.height),
            new Vector2(0.5f, 0.5f)
        );
    public static Sprite CreateSliced(Texture2D texture, float ppui, Vector4 border)
        => texture == null ? null : Sprite.Create(
            texture,
            new Rect(0, 0, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            ppui,
            0,
            SpriteMeshType.FullRect,
            border
        );
    public Sprite Get(string assetName) {
        if(string.IsNullOrEmpty(assetName)) return null;
        if(namedCache.TryGetValue(assetName, out Sprite sprite)) return sprite;
        Texture2D tex = resource.Get<Texture2D>(assetName);
        if(tex == null) return null;
        sprite = Create(tex);
        namedCache[assetName] = sprite;
        return sprite;
    }
    public Sprite GetSliced(string assetName, float ppui, Vector4 border) {
        if(string.IsNullOrEmpty(assetName)) return null;
        (string, float, Vector4) key = (assetName, ppui, border);
        if(namedSlicedCache.TryGetValue(key, out Sprite sprite)) return sprite;
        Texture2D tex = resource.Get<Texture2D>(assetName);
        if(tex == null) return null;
        sprite = CreateSliced(tex, ppui, border);
        namedSlicedCache[key] = sprite;
        return sprite;
    }
    public Sprite Get(Asset asset) {
        if(assetCache.TryGetValue(asset, out Sprite sprite)) return sprite;
        Texture2D tex = resource.Get<Texture2D>(asset);
        if(tex == null) return null;
        sprite = Create(tex);
        assetCache[asset] = sprite;
        return sprite;
    }
    public Sprite GetSliced(Asset asset, float ppui, Vector4 border) {
        (Asset, float, Vector4) key = (asset, ppui, border);
        if(assetSlicedCache.TryGetValue(key, out Sprite sprite)) return sprite;
        Texture2D tex = resource.Get<Texture2D>(asset);
        if(tex == null) return null;
        sprite = CreateSliced(tex, ppui, border);
        assetSlicedCache[key] = sprite;
        return sprite;
    }
    public Sprite Get(UISprite sprite) => spriteMap.TryGetValue(sprite, out Asset asset) ? Get(Seasonal(asset)) : null;
    private Asset Seasonal(Asset asset) {
        if(asset != Asset.QuartzLogo || !AprilFools.Active) return asset;
        return resource.Get<Texture2D>(Asset.QuizLogo) == null ? asset : Asset.QuizLogo;
    }
    public Sprite Get(UISprite sprite, float units) {
        int target = Mathf.Max(2, Mathf.RoundToInt(units * UIPixelScale()));
        (UISprite, int) key = (sprite, target);
        if(downscaledCache.TryGetValue(key, out Sprite cached)) return cached;
        if(!spriteMap.TryGetValue(sprite, out Asset asset)) return null;
        asset = Seasonal(asset);
        Texture2D source = resource.Get<Texture2D>(asset);
        if(source == null) return null;
        if(target >= source.width) return Get(sprite);
        Texture2D tex = Downscale(source, target);
        generated.Add(tex);
        Sprite created = Create(tex);
        downscaledCache[key] = created;
        return created;
    }
    private static Texture2D Downscale(Texture2D src, int size) {
        int sw = src.width;
        int sh = src.height;
        float rx = (float)sw / size;
        float ry = (float)sh / size;
        Color32[] source = src.GetPixels32();
        Color32[] output = new Color32[size * size];
        for(int y = 0; y < size; y++) {
            float y0 = y * ry;
            float y1 = y0 + ry;
            int yi0 = (int)y0;
            int yi1 = Mathf.Min(sh, Mathf.CeilToInt(y1));
            int row = y * size;
            for(int x = 0; x < size; x++) {
                float x0 = x * rx;
                float x1 = x0 + rx;
                int xi0 = (int)x0;
                int xi1 = Mathf.Min(sw, Mathf.CeilToInt(x1));
                float r = 0f, g = 0f, b = 0f, a = 0f, w = 0f;
                for(int sy = yi0; sy < yi1; sy++) {
                    float wy = Mathf.Min(y1, sy + 1) - Mathf.Max(y0, sy);
                    int srcRow = sy * sw;
                    for(int sx = xi0; sx < xi1; sx++) {
                        float wx = Mathf.Min(x1, sx + 1) - Mathf.Max(x0, sx);
                        float ww = wx * wy;
                        Color32 c = source[srcRow + sx];
                        float ca = c.a * ww;
                        r += c.r * ca;
                        g += c.g * ca;
                        b += c.b * ca;
                        a += ca;
                        w += ww;
                    }
                }
                float invA = a > 0f ? 1f / a : 0f;
                output[row + x] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(r * invA), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(g * invA), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(b * invA), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(a / w), 0, 255));
            }
        }
        Texture2D tex = new(size, size, TextureFormat.RGBA32, false, true);
        tex.SetPixels32(output);
        tex.Apply(false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        return tex;
    }
    private const float CORNER_UNITS_P1024 = 12f; // radius-lg
    private const float CORNER_UNITS_P2048 = 8f; // radius-sm
    public Sprite Get(UISliceSprite sprite) {
        if(sliceCache.TryGetValue(sprite, out Sprite cached)) return cached;
        int r1 = CornerPixels(CORNER_UNITS_P1024);
        int r2 = CornerPixels(CORNER_UNITS_P2048);
        // Hover/focus rings are a 2-unit stroke whatever the corner.
        int ring = CornerPixels(2f);
        Sprite created = sprite switch {
            UISliceSprite.Circle256P1024 => SlicedShape(ProceduralTexture.Circle(r1), r1, CORNER_UNITS_P1024),
            UISliceSprite.Circle256P2048 => SlicedShape(ProceduralTexture.Circle(r2), r2, CORNER_UNITS_P2048),
            UISliceSprite.CircleHalf256P1024 => SlicedShape(ProceduralTexture.CircleHalfTop(r1), r1, CORNER_UNITS_P1024),
            UISliceSprite.CircleOutline256P1024 => SlicedShape(ProceduralTexture.CircleOutline(r1, Mathf.Min(r1, ring)), r1, CORNER_UNITS_P1024),
            UISliceSprite.CircleOutline256P2048 => SlicedShape(ProceduralTexture.CircleOutline(r2, Mathf.Min(r2, ring)), r2, CORNER_UNITS_P2048),
            _ => null,
        };
        if(created != null) sliceCache[sprite] = created;
        return created;
    }
    private static float UIPixelScale() {
        Vector2 reference = UICore.ReferenceResolution;
        float scale = Mathf.Sqrt(Screen.width / reference.x * (Screen.height / reference.y));
        if(!loggedScale) {
            loggedScale = true;
            MainCore.Log.Msg($"[Sprites] screen {Screen.width}x{Screen.height}, {scale:F3} px/unit");
        }
        return scale;
    }
    private static bool loggedScale;
    private static int CornerPixels(float units)
        => Mathf.Max(2, Mathf.RoundToInt(units * UIPixelScale()));
    public Sprite GetFilled(float cornerUnits) {
        if(filledCache.TryGetValue(cornerUnits, out Sprite cached)) return cached;
        int radius = CornerPixels(cornerUnits);
        Sprite created = SlicedShape(ProceduralTexture.Circle(radius), radius, cornerUnits);
        filledCache[cornerUnits] = created;
        return created;
    }
    private const int Supersample = 2;
    private static float ShapeScale(float displayScale) => Mathf.Max(0.05f, Mathf.Round(displayScale * 20f) / 20f);
    private static (int radius, int stroke, float cornerUnits) ShapePixels(float cornerUnits, float strokeUnits, float scale) {
        float px = UIPixelScale() * scale;
        int radius = Mathf.Max(2, Mathf.RoundToInt(cornerUnits * px)) * Supersample;
        int stroke = strokeUnits <= 0f ? 0 : Mathf.Min(radius, Mathf.Max(1, Mathf.RoundToInt(strokeUnits * px)) * Supersample);
        return (radius, stroke, radius / (Supersample * px));
    }
    public Sprite GetRing(float cornerUnits, float strokeUnits, float displayScale = 1f) {
        float scale = ShapeScale(displayScale);
        (float, float, float) key = (cornerUnits, strokeUnits, scale);
        if(ringCache.TryGetValue(key, out Sprite cached)) return cached;
        (int radius, int stroke, float units) = ShapePixels(cornerUnits, Mathf.Max(0.01f, strokeUnits), scale);
        Sprite created = SlicedShape(ProceduralTexture.CircleOutline(radius, stroke), radius, units);
        ringCache[key] = created;
        return created;
    }
    public Sprite GetInsetFill(float cornerUnits, float strokeUnits, float displayScale = 1f) {
        float scale = ShapeScale(displayScale);
        (float, float, float) key = (cornerUnits, strokeUnits, scale);
        if(insetFillCache.TryGetValue(key, out Sprite cached)) return cached;
        (int radius, int stroke, float units) = ShapePixels(cornerUnits, strokeUnits, scale);
        Sprite created = SlicedShape(ProceduralTexture.Circle(radius, stroke * 0.5f), radius, units);
        insetFillCache[key] = created;
        return created;
    }
    public Sprite GetKeyShape(float cornerUnits, float strokeUnits, bool fill) {
        (float, float, bool) key = (cornerUnits, strokeUnits, fill);
        if(keyShapeCache.TryGetValue(key, out Sprite cached)) return cached;
        int radius = Mathf.Max(2, Mathf.RoundToInt(cornerUnits * Supersample));
        int stroke = strokeUnits <= 0f ? 0 : Mathf.Clamp(Mathf.RoundToInt(strokeUnits * Supersample), 1, radius);
        Texture2D texture = fill ? ProceduralTexture.Circle(radius, stroke * 0.5f) : ProceduralTexture.CircleOutline(radius, stroke);
        Sprite created = SlicedShape(texture, radius, radius / (float)Supersample);
        keyShapeCache[key] = created;
        return created;
    }
    private Sprite SlicedShape(Texture2D texture, int border, float cornerUnits) {
        generated.Add(texture);
        return CreateSliced(texture, border * 100f / cornerUnits, new Vector4(border, border, border, border));
    }
    private readonly List<Texture2D> generated = [];
    private static void DestroyAll<TKey>(Dictionary<TKey, Sprite> map) {
        foreach(Sprite sprite in map.Values) Object.Destroy(sprite);
        map.Clear();
    }
    public void Dispose() {
        DestroyAll(namedCache);
        DestroyAll(namedSlicedCache);
        DestroyAll(assetCache);
        DestroyAll(assetSlicedCache);
        DestroyAll(downscaledCache);
        DestroyAll(sliceCache);
        DestroyAll(filledCache);
        DestroyAll(ringCache);
        DestroyAll(insetFillCache);
        DestroyAll(keyShapeCache);
        foreach(Texture2D texture in generated) Object.Destroy(texture);
        generated.Clear();
    }
    private readonly Dictionary<UISprite, Asset> spriteMap = new() {
        [UISprite.QuartzLogo] = Asset.QuartzLogo,
        [UISprite.OV5LogoOutline256] = Asset.OV5LogoOutline256,
        [UISprite.Circle256] = Asset.Circle256,
        [UISprite.X128] = Asset.X128,
        [UISprite.Monitor128] = Asset.Monitor128,
        [UISprite.Gear128] = Asset.Gear128,
        [UISprite.Text128] = Asset.Text128,
        [UISprite.Image128] = Asset.Image128,
        [UISprite.Book128] = Asset.Book128,
        [UISprite.Star128] = Asset.Star128,
        [UISprite.ToggleCircle128] = Asset.ToggleCircle128,
        [UISprite.Triangle128] = Asset.Triangle128,
        [UISprite.Power128] = Asset.Power128,
        [UISprite.MagnifyingGlass128] = Asset.MagnifyingGlass128,
        [UISprite.Gamepad128] = Asset.Gamepad128,
        [UISprite.Wrench128] = Asset.Wrench128,
        [UISprite.AdjustmentsHorizontal128] = Asset.AdjustmentsHorizontal128,
        [UISprite.Users128] = Asset.Users128,
        [UISprite.ClockRewind128] = Asset.ClockRewind128,
        [UISprite.Trash128] = Asset.Trash128,
        [UISprite.QuantumQ] = Asset.QuantumQ,
        [UISprite.TufLogo] = Asset.TufLogo,
        [UISprite.Move128] = Asset.Move128,
        [UISprite.Eraser128] = Asset.Eraser128,
        [UISprite.Layer128] = Asset.Layer128,
        [UISprite.Primary128] = Asset.Primary128,
        [UISprite.Broom128] = Asset.Broom128,
        [UISprite.Grid128] = Asset.Grid128,
        [UISprite.Plus128] = Asset.Plus128,
        [UISprite.PlusBold128] = Asset.PlusBold128,
        [UISprite.Minus128] = Asset.Minus128,
        [UISprite.Reset128] = Asset.Reset128,
        [UISprite.TurnArrow128] = Asset.TurnArrow128,
        [UISprite.EyeOpen128] = Asset.EyeOpen128,
        [UISprite.EyeClosed128] = Asset.EyeClosed128,
        [UISprite.Palette128] = Asset.Palette128,
        [UISprite.Note128] = Asset.Note128,
        [UISprite.ChevronDown128] = Asset.ChevronDown128,
        [UISprite.Folder128] = Asset.Folder128,
        [UISprite.QuestionMarkCircle128] = Asset.QuestionMarkCircle128,
        [UISprite.House128] = Asset.House128,
        [UISprite.Sparkles128] = Asset.Sparkles128,
        [UISprite.Pencil128] = Asset.Pencil128,
        [UISprite.Planet128] = Asset.Planet128,
        [UISprite.Message128] = Asset.Message128,
        [UISprite.Code128] = Asset.Code128,
        [UISprite.QuartzLogoFace] = Asset.QuartzLogoFace,
        [UISprite.QuartzLogoShade] = Asset.QuartzLogoShade,
        [UISprite.QuartzLogoTint] = Asset.QuartzLogoTint,
        [UISprite.QuartzLogoShard] = Asset.QuartzLogoShard
    };
}
