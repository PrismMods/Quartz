#nullable enable
using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using Newtonsoft.Json.Linq;
using Quartz.Async;
using Quartz.Core;
using UnityEngine;
using static Quartz.Features.Tuf.TufThumbnail;
namespace Quartz.Features.Tuf;
public readonly struct TufPreviewSource {
    internal readonly string? VideoLink;
    internal readonly string? IconUrl;
    internal readonly int LevelId;
    private TufPreviewSource(string? videoLink, string? iconUrl, int levelId) {
        VideoLink = videoLink; IconUrl = iconUrl; LevelId = levelId;
    }
    public static TufPreviewSource Video(string? videoLink) => new(videoLink, null, 0);
    public static TufPreviewSource Icon(string? iconUrl) => new(null, iconUrl, 0);
    public static TufPreviewSource Level(int levelId) => new(null, null, levelId);
    public static TufPreviewSource ForPack(string? iconUrl, int firstLevelId) =>
        !string.IsNullOrWhiteSpace(iconUrl) ? Icon(iconUrl)
        : firstLevelId > 0 ? Level(firstLevelId)
        : default;
    public bool HasThumbnail =>
        IconUrl != null ? TufPreviewCache.NormalizeIconUrl(IconUrl) != null :
        LevelId > 0 ? true :
        Resolve(VideoLink).HasThumbnail;
}
public static class TufPreviewCache {
    private const float BlurPx = 8f;
    private const float NominalCardWidth = 880f;
    private const int MaxJpegBytes = 1024 * 1024;
    private const int MaxApiJsonBytes = 512 * 1024;
    private const int MaxTextures = 300;
    private const int MaxBlurDim = 512;
    private const int MaxOpsPerFrame = 3;
    private const double MaxMillisPerFrame = 1.5;
    private const int MaxRedirects = 3;
    private enum Status { Pending, Ready, Failed }
    private sealed class Entry {
        public Status Status;
        public Texture2D? Texture;
    }
    private static readonly object gate = new();
    private static readonly Dictionary<string, Entry> entries = new(StringComparer.Ordinal);
    private static readonly Queue<string> insertionOrder = new();
    private static readonly SemaphoreSlim network = new(3, 3);
    private static readonly ConcurrentQueue<Action> mainQueue = new();
    private static readonly object httpGate = new();
    private static HttpClient? http;
    private static TufPreviewPump? pump;
    private static int generation;
    public static event Action? Changed;
    public static bool TryGet(string key, out Texture2D? texture) {
        lock(gate) {
            if(entries.TryGetValue(key, out Entry? entry) && entry.Status == Status.Ready) {
                texture = entry.Texture;
                return texture != null;
            }
        }
        texture = null;
        return false;
    }
    public static void Request(string key, TufPreviewSource source) {
        EnsurePump();
#if DEBUG
        if(SelfTestDoor.Preview is { } door) {
            RequestFromDoor(key, door);
            return;
        }
#endif
        int gen;
        lock(gate) {
            if(entries.ContainsKey(key)) return;
            if(!source.HasThumbnail) {
                entries[key] = new Entry { Status = Status.Failed };
                return;
            }
            entries[key] = new Entry { Status = Status.Pending };
            gen = generation;
        }
        _ = Task.Run(() => DownloadAndBlur(key, source, gen));
    }
#if DEBUG
    // A self-test's thumbnail: the door's bytes go through the real decode, blur, upload and eviction; the disk cache and
    // the network are never touched.
    private static void RequestFromDoor(string key, Func<string, byte[]?> door) {
        int gen;
        lock(gate) {
            if(entries.ContainsKey(key)) return;
            entries[key] = new Entry { Status = Status.Pending };
            gen = generation;
        }
        SelfTestDoor.Previews++;
        byte[]? bytes = door(key);
        if(bytes == null) Fail(key, gen);
        else mainQueue.Enqueue(() => DecodeOnMain(key, bytes, gen));
    }
#endif
    public static void Clear() {
        lock(gate) {
            generation++;
            foreach(Entry entry in entries.Values)
                if(entry.Texture != null) UnityEngine.Object.Destroy(entry.Texture);
            entries.Clear();
            insertionOrder.Clear();
        }
        while(mainQueue.TryDequeue(out _)) { }
    }
    internal static void Pump() {
        if(mainQueue.IsEmpty) return;
        // In a level only while a menu shows the thumbnails: the classic menu or the new one.
        if(Quartz.Game.Stats.GameStats.InGame && !Quartz.UI.UICore.MenuShowing) return;
        long startedAt = Stopwatch.GetTimestamp();
        long budgetTicks = (long)(MaxMillisPerFrame * Stopwatch.Frequency / 1000.0);
        int ops = 0;
        while(ops < MaxOpsPerFrame && Stopwatch.GetTimestamp() - startedAt < budgetTicks
            && mainQueue.TryDequeue(out Action? action)) {
            try { action(); } catch(Exception e) { MainCore.Log.Msg("[TUF] preview step failed: " + e.Message); }
            ops++;
        }
    }
    private static async Task DownloadAndBlur(string key, TufPreviewSource source, int gen) {
        string path = CachePath(key);
        byte[]? jpeg = TryReadDiskCache(path);
        if(jpeg == null) {
            await network.WaitAsync().ConfigureAwait(false);
            try {
                if(gen != generation) return;
#if DEBUG
                SelfTestDoor.Guard();
#endif
                jpeg = await DownloadAndCacheAsync(path, source).ConfigureAwait(false);
            } catch(Exception e) {
                MainCore.Log.Msg("[TUF] preview download failed: " + e.Message);
                jpeg = null;
            } finally {
                network.Release();
            }
        }
        if(jpeg == null) {
            Fail(key, gen);
            return;
        }
        byte[] bytes = jpeg;
        mainQueue.Enqueue(() => DecodeOnMain(key, bytes, gen));
    }
    private static byte[]? TryReadDiskCache(string path) {
        try {
            if(File.Exists(path)) {
                byte[] cached = File.ReadAllBytes(path);
                if(cached.Length > 0) return cached;
            }
        } catch(Exception e) { Diag.Ignore(e); }
        return null;
    }
    private static async Task<byte[]?> DownloadAndCacheAsync(string path, TufPreviewSource source) {
        Uri? image = await ResolveImageUriAsync(source).ConfigureAwait(false);
        if(image == null) return null;
        byte[]? data = await DownloadAsync(image, MaxJpegBytes, TrustedImageHost).ConfigureAwait(false);
        if(data == null || data.Length == 0) return null;
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, data);
        } catch(Exception e) { Diag.Ignore(e); }
        return data;
    }
    private static async Task<Uri?> ResolveImageUriAsync(TufPreviewSource source) {
        if(source.IconUrl != null) return NormalizeIconUrl(source.IconUrl);
        string? videoLink = source.LevelId > 0
            ? await ResolveLevelVideoLinkAsync(source.LevelId).ConfigureAwait(false)
            : source.VideoLink;
        return await ResolveVideoUriAsync(videoLink).ConfigureAwait(false);
    }
    private static Task<Uri?> ResolveVideoUriAsync(string? videoLink) {
        TufVideoRef reference = Resolve(videoLink);
        switch(reference.Kind) {
            case TufVideoKind.YouTube:
                string url = ThumbnailUrlForId(reference.Id, MediumRes);
                Uri? yt = Uri.TryCreate(url, UriKind.Absolute, out Uri? parsed)
                    && parsed.Scheme == Uri.UriSchemeHttps && parsed.Host == Host ? parsed : null;
                return Task.FromResult(yt);
            case TufVideoKind.Bilibili:
                return ResolveBilibiliCoverAsync(reference.Id);
            default:
                return Task.FromResult<Uri?>(null);
        }
    }
    private static async Task<string?> ResolveLevelVideoLinkAsync(int levelId) {
        string api = "https://api.tuforums.com/v2/database/levels/byId/" + levelId;
        if(!Uri.TryCreate(api, UriKind.Absolute, out Uri? apiUri)
            || apiUri.Scheme != Uri.UriSchemeHttps || !IsTufHost(apiUri.Host)) return null;
        byte[]? json = await DownloadAsync(apiUri, MaxApiJsonBytes, null).ConfigureAwait(false);
        if(json == null || json.Length == 0) return null;
        try {
            return JObject.Parse(System.Text.Encoding.UTF8.GetString(json)).Value<string>("videoLink");
        } catch(Exception e) { Diag.Ignore(e); return null; }
    }
    internal static Uri? NormalizeIconUrl(string? iconUrl) {
        if(string.IsNullOrWhiteSpace(iconUrl)
            || !Uri.TryCreate(iconUrl, UriKind.Absolute, out Uri? uri)) return null;
        if(uri.Scheme != Uri.UriSchemeHttps || !IsTufHost(uri.Host)) return null;
        string path = uri.AbsolutePath;
        if(path.EndsWith("/original", StringComparison.Ordinal))
            path = path.Substring(0, path.Length - "original".Length) + "medium";
        string url = "https://" + uri.Host + path;
        return Uri.TryCreate(url, UriKind.Absolute, out Uri? normalized) ? normalized : null;
    }
    private static async Task<Uri?> ResolveBilibiliCoverAsync(string bv) {
        string api = "https://" + BilibiliApiHost + "/x/web-interface/view?bvid=" + Uri.EscapeDataString(bv);
        if(!Uri.TryCreate(api, UriKind.Absolute, out Uri? apiUri)
            || apiUri.Scheme != Uri.UriSchemeHttps || apiUri.Host != BilibiliApiHost) return null;
        byte[]? json = await DownloadAsync(apiUri, MaxApiJsonBytes, null).ConfigureAwait(false);
        if(json == null || json.Length == 0) return null;
        string? pic;
        try {
            JObject root = JObject.Parse(System.Text.Encoding.UTF8.GetString(json));
            if(root.Value<int?>("code") != 0) return null;
            pic = root["data"]?.Value<string>("pic");
        } catch(Exception e) { Diag.Ignore(e); return null; }
        if(string.IsNullOrWhiteSpace(pic)
            || !Uri.TryCreate(pic, UriKind.Absolute, out Uri? picUri)) return null;
        string host = picUri.Host.ToLowerInvariant();
        if(!host.EndsWith(BilibiliImageHostSuffix, StringComparison.Ordinal)) return null;
        string cover = "https://" + host + picUri.AbsolutePath + BilibiliResize;
        return Uri.TryCreate(cover, UriKind.Absolute, out Uri? final) ? final : null;
    }
    private static bool IsTufHost(string host) =>
        host.Equals("api.tuforums.com", StringComparison.OrdinalIgnoreCase)
        || host.Equals("cdn.tuforums.com", StringComparison.OrdinalIgnoreCase);
    private static bool TrustedImageHost(Uri uri) =>
        uri.Host == Host
        || uri.Host.EndsWith(BilibiliImageHostSuffix, StringComparison.Ordinal)
        || IsTufHost(uri.Host);
    private static async Task<byte[]?> DownloadAsync(Uri uri, int maxBytes, Func<Uri, bool>? allowRedirectHost) {
        for(int hop = 0; ; hop++) {
            using HttpResponseMessage response = await Client()
                .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
            int code = (int)response.StatusCode;
            if(code is >= 300 and < 400 && allowRedirectHost != null && hop < MaxRedirects) {
                Uri? location = response.Headers.Location;
                if(location == null) return null;
                if(!location.IsAbsoluteUri) location = new Uri(uri, location);
                if(location.Scheme != Uri.UriSchemeHttps || !allowRedirectHost(location)) return null;
                uri = location;
                continue;
            }
            if(!response.IsSuccessStatusCode) return null;
            if(response.Content.Headers.ContentLength > maxBytes) return null;
            using Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            return await ReadBoundedAsync(stream, maxBytes).ConfigureAwait(false);
        }
    }
    private static async Task<byte[]> ReadBoundedAsync(Stream stream, int max) {
        using MemoryStream output = new();
        byte[] buffer = ArrayPool<byte>.Shared.Rent(32768);
        try {
            int read;
            while((read = await stream.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0) {
                if(output.Length + read > max) throw new InvalidDataException("preview too large");
                output.Write(buffer, 0, read);
            }
            return output.ToArray();
        } finally {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
    private static void DecodeOnMain(string key, byte[] jpeg, int gen) {
        if(gen != generation) return;
        Texture2D source = new(2, 2, TextureFormat.RGBA32, false);
        if(!source.LoadImage(jpeg) || source.width < 8 || source.height < 8) {
            UnityEngine.Object.Destroy(source);
            Fail(key, gen);
            return;
        }
        Color32[] pixels = source.GetPixels32();
        int w = source.width, h = source.height;
        UnityEngine.Object.Destroy(source);
        _ = Task.Run(() => {
            try {
                Color32[] blurred = Blur(pixels, ref w, ref h);
                int bw = w, bh = h;
                mainQueue.Enqueue(() => UploadOnMain(key, blurred, bw, bh, gen));
            } catch(Exception e) {
                MainCore.Log.Msg("[TUF] preview blur failed: " + e.Message);
                Fail(key, gen);
            }
        });
    }
    private static void UploadOnMain(string key, Color32[] pixels, int w, int h, int gen) {
        if(gen != generation) return;
        Texture2D texture = new(w, h, TextureFormat.RGB24, false) {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        texture.SetPixels32(pixels);
        texture.Apply(false);
        lock(gate) {
            if(gen != generation) {
                UnityEngine.Object.Destroy(texture);
                return;
            }
            if(!entries.TryGetValue(key, out Entry? entry)) entry = entries[key] = new Entry();
            if(entry.Texture != null) UnityEngine.Object.Destroy(entry.Texture);
            bool alreadyTracked = entry.Status == Status.Ready;
            entry.Texture = texture;
            entry.Status = Status.Ready;
            if(!alreadyTracked) insertionOrder.Enqueue(key);
            EvictIfNeeded();
        }
        Changed?.Invoke();
    }
    private static void EvictIfNeeded() {
        while(insertionOrder.Count > MaxTextures) {
            string old = insertionOrder.Dequeue();
            if(!entries.TryGetValue(old, out Entry? entry)) continue;
            if(entry.Texture != null) UnityEngine.Object.Destroy(entry.Texture);
            entries.Remove(old);
        }
    }
    private static void Fail(string key, int gen) {
        lock(gate) {
            if(gen != generation) return;
            if(entries.TryGetValue(key, out Entry? entry)) entry.Status = Status.Failed;
        }
    }
    private static void EnsurePump() {
        if(pump != null) return;
        if(MainCore.Root == null) return;
        pump = MainCore.Root.AddComponent<TufPreviewPump>();
    }
    private static string CachePath(string key) {
        char[] safe = key.ToCharArray();
        for(int i = 0; i < safe.Length; i++) {
            char c = safe[i];
            if(!((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')
                || (c >= '0' && c <= '9') || c == '_' || c == '-')) safe[i] = '_';
        }
        return Path.Combine(MainCore.Paths.TufPath, "Thumbnails", new string(safe) + ".jpg");
    }
    private static HttpClient Client() {
        if(http != null) return http;
        lock(httpGate) {
            if(http != null) return http;
            return http = BuildClient();
        }
    }
    private static HttpClient BuildClient() {
        try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch(Exception e) { Diag.Ignore(e); }
        HttpClient client = Quartz.Net.QuartzHttp.CreateClient(autoRedirect: false);
        client.Timeout = TimeSpan.FromSeconds(20);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Quartz-TUF/1.0");
        return client;
    }
    private static Color32[] Blur(Color32[] src, ref int w, ref int h) {
        if(w > MaxBlurDim || h > MaxBlurDim) {
            float scale = Mathf.Min((float)MaxBlurDim / w, (float)MaxBlurDim / h);
            int dw = Mathf.Max(1, Mathf.RoundToInt(w * scale));
            int dh = Mathf.Max(1, Mathf.RoundToInt(h * scale));
            src = Downscale(src, w, h, dw, dh);
            w = dw; h = dh;
        }
        int n = w * h;
        ArrayPool<float> pool = ArrayPool<float>.Shared;
        float[] r = pool.Rent(n), g = pool.Rent(n), b = pool.Rent(n), tmp = pool.Rent(n), colSum = pool.Rent(w);
        try {
            for(int i = 0; i < n; i++) {
                r[i] = src[i].r; g[i] = src[i].g; b[i] = src[i].b;
            }
            float sigma = Mathf.Max(0.5f, BlurPx * w / NominalCardWidth);
            int[] radii = BoxRadiiForGauss(sigma, 3);
            BoxBlur(r, tmp, colSum, w, h, radii);
            BoxBlur(g, tmp, colSum, w, h, radii);
            BoxBlur(b, tmp, colSum, w, h, radii);
            Color32[] output = new Color32[n];
            for(int i = 0; i < n; i++)
                output[i] = new Color32(ToByte(r[i]), ToByte(g[i]), ToByte(b[i]), 255);
            return output;
        } finally {
            pool.Return(r);
            pool.Return(g);
            pool.Return(b);
            pool.Return(tmp);
            pool.Return(colSum);
        }
    }
    private static Color32[] Downscale(Color32[] src, int sw, int sh, int dw, int dh) {
        Color32[] dst = new Color32[dw * dh];
        for(int ty = 0; ty < dh; ty++) {
            int sy0 = ty * sh / dh, sy1 = Mathf.Max(sy0 + 1, (ty + 1) * sh / dh);
            for(int tx = 0; tx < dw; tx++) {
                int sx0 = tx * sw / dw, sx1 = Mathf.Max(sx0 + 1, (tx + 1) * sw / dw);
                int ar = 0, ag = 0, ab = 0, count = 0;
                for(int sy = sy0; sy < sy1; sy++) {
                    int row = sy * sw;
                    for(int sx = sx0; sx < sx1; sx++) {
                        Color32 c = src[row + sx];
                        ar += c.r; ag += c.g; ab += c.b; count++;
                    }
                }
                dst[ty * dw + tx] = new Color32((byte)(ar / count), (byte)(ag / count), (byte)(ab / count), 255);
            }
        }
        return dst;
    }
    private static void BoxBlur(float[] channel, float[] scratch, float[] colSum, int w, int h, int[] radii) {
        int n = w * h;
        foreach(int radius in radii) {
            BoxBlurH(channel, scratch, w, h, n, radius);
            BoxBlurV(scratch, channel, colSum, w, h, n, radius);
        }
    }
    private static void BoxBlurH(float[] src, float[] dst, int w, int h, int n, int radius) {
        if(radius < 1) { Array.Copy(src, dst, n); return; }
        float norm = 1f / (2 * radius + 1);
        for(int y = 0; y < h; y++) {
            int row = y * w;
            float sum = 0f;
            for(int k = -radius; k <= radius; k++) sum += src[row + Mathf.Clamp(k, 0, w - 1)];
            for(int x = 0; x < w; x++) {
                dst[row + x] = sum * norm;
                sum += src[row + Mathf.Clamp(x + radius + 1, 0, w - 1)]
                    - src[row + Mathf.Clamp(x - radius, 0, w - 1)];
            }
        }
    }
    private static void BoxBlurV(float[] src, float[] dst, float[] colSum, int w, int h, int n, int radius) {
        if(radius < 1) { Array.Copy(src, dst, n); return; }
        float norm = 1f / (2 * radius + 1);
        float topWeight = radius + 1;
        for(int x = 0; x < w; x++) colSum[x] = src[x] * topWeight;
        for(int k = 1; k <= radius; k++) {
            int row = (k < h ? k : h - 1) * w;
            for(int x = 0; x < w; x++) colSum[x] += src[row + x];
        }
        for(int y = 0; y < h; y++) {
            int dstRow = y * w;
            int addY = y + radius + 1;
            if(addY >= h) addY = h - 1;
            int addRow = addY * w;
            int subY = y - radius;
            if(subY < 0) subY = 0;
            int subRow = subY * w;
            for(int x = 0; x < w; x++) {
                float s = colSum[x];
                dst[dstRow + x] = s * norm;
                colSum[x] = s + src[addRow + x] - src[subRow + x];
            }
        }
    }
    private static int[] BoxRadiiForGauss(float sigma, int n) {
        float wIdeal = Mathf.Sqrt(12f * sigma * sigma / n + 1f);
        int wl = Mathf.FloorToInt(wIdeal);
        if(wl % 2 == 0) wl--;
        int wu = wl + 2;
        float mIdeal = (12f * sigma * sigma - n * wl * wl - 4f * n * wl - 3f * n) / (-4f * wl - 4f);
        int m = Mathf.RoundToInt(mIdeal);
        int[] radii = new int[n];
        for(int i = 0; i < n; i++) radii[i] = Mathf.Max(0, ((i < m ? wl : wu) - 1) / 2);
        return radii;
    }
    private static byte ToByte(float value) => (byte)Mathf.Clamp(Mathf.RoundToInt(value), 0, 255);
}
internal sealed class TufPreviewPump : MonoBehaviour {
    private void Update() => TufPreviewCache.Pump();
}
