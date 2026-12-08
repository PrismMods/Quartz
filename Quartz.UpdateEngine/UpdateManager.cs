using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Quartz.Core;
using Quartz.Net;
namespace Quartz.UpdateEngine;
internal sealed class UpdateManager {
    // Runs before the payload loads: the API call gets a short budget, the download a longer one only once a release is confirmed.
    private static readonly TimeSpan ApiTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan TotalTimeout = TimeSpan.FromSeconds(90);
    internal const long MaximumPackageBytes = 256L * 1024 * 1024;
    private readonly string currentVersion;
    private readonly string failedVersion;
    private readonly string runtimeRoot;
    private readonly string versionsRoot;
    private readonly string dataRoot;
    public UpdateManager(UpdateRequest request) {
        currentVersion = request.CurrentVersion;
        failedVersion = request.FailedVersion;
        dataRoot = request.DataRoot;
        runtimeRoot = Path.GetFullPath(request.RuntimeRoot ?? throw new ArgumentException("RuntimeRoot is missing."));
        versionsRoot = Path.Combine(runtimeRoot, "versions");
    }
    public UpdateResult Resolve() {
        PackageInstaller.CleanupTemporaryArtifacts(runtimeRoot);
        UpdatePrefs prefs = UpdatePrefs.Load(runtimeRoot);
        if(!prefs.Enabled) return new UpdateResult { Outcome = UpdateOutcomes.None, Message = "auto-update is disabled in update.json" };
        using CancellationTokenSource timeout = new(TotalTimeout);
        Task<UpdateResult> operation = Task.Run(() => ResolveAsync(prefs, timeout.Token));
        try {
            if(Task.WhenAny(operation, Task.Delay(TotalTimeout, timeout.Token)).GetAwaiter().GetResult() != operation) {
                timeout.Cancel();
                _ = operation.ContinueWith(
                    completed => _ = completed.Exception,
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted,
                    TaskScheduler.Default);
                throw new TimeoutException($"the update check timed out after {TotalTimeout.TotalSeconds:0}s");
            }
            UpdateResult result = operation.GetAwaiter().GetResult();
            if(prefs.Message != null) result.Message = result.Message == null ? prefs.Message : prefs.Message + "; " + result.Message;
            return result;
        } finally {
            timeout.Cancel();
        }
    }
    private async Task<UpdateResult> ResolveAsync(UpdatePrefs prefs, CancellationToken cancellation) {
        if(!SemVer.TryParse(currentVersion, out SemVer current))
            throw new InvalidDataException("the current runtime version is unparseable: " + currentVersion);
        using HttpClient client = CreateClient();
        ReleaseAsset best = await PickReleaseAsync(client, current, prefs, cancellation).ConfigureAwait(false);
        if(best == null) return new UpdateResult { Outcome = UpdateOutcomes.None };
        string target = Path.Combine(versionsRoot, best.Version.ToString());
        if(PackageInstaller.IsValidRuntime(target, best.Version.ToString()))
            return Candidate(best, target);
        Directory.CreateDirectory(runtimeRoot);
        string packagePath = Path.Combine(runtimeRoot, "download-" + Guid.NewGuid().ToString("N") + ".zip");
        try {
            if(best.Sha256 == null) throw new InvalidDataException("the release asset has no checksum");
            string actual = await DownloadFileAsync(client, best.Url, packagePath, cancellation).ConfigureAwait(false);
            VerifyChecksumHash(actual, best.Sha256);
            string runtimePath = PackageInstaller.Install(packagePath, runtimeRoot, best.Version.ToString());
            return Candidate(best, runtimePath);
        } finally {
            PackageInstaller.TryDeleteFile(packagePath);
        }
    }
    private static UpdateResult Candidate(ReleaseAsset best, string runtimePath) => new() {
        Outcome = UpdateOutcomes.Candidate,
        Version = best.Version.ToString(),
        RuntimePath = runtimePath,
    };
    private sealed class ReleaseAsset {
        public SemVer Version;
        public string Url;
        public string Sha256;
    }
    private async Task<ReleaseAsset> PickReleaseAsync(
        HttpClient client, SemVer current, UpdatePrefs prefs, CancellationToken cancellation) {
        string url = $"https://api.github.com/repos/{EngineInfo.RepoOwner}/{EngineInfo.RepoName}/releases?per_page=30";
        string json = await DownloadTextAsync(client, url, 8 * 1024 * 1024, cancellation).ConfigureAwait(false);
        ReleaseAsset best = null;
        foreach(JToken release in JArray.Parse(json)) {
            if((bool?)release["draft"] == true) continue;
            string tag = (string)release["tag_name"];
            if(string.IsNullOrEmpty(tag) || tag == prefs.Skipped) continue;
            if(!SemVer.TryParse(tag, out SemVer version)) continue;
            if(version.Channel < prefs.Channel) continue;
            if(SemVer.CompareForChannel(version, current, prefs.Channel) <= 0) continue;
            if(failedVersion != null && version.ToString() == failedVersion) continue;
            if(release["assets"] is not JArray assets) continue;
            foreach(JToken asset in assets) {
                if((string)asset["name"] != EngineInfo.AssetName) continue;
                string assetUrl = (string)asset["browser_download_url"];
                string sha256 = ParseSha256Digest((string)asset["digest"]);
                // no digest, no install: the engine's update runs unattended at launch
                if(!IsTrustedReleaseUrl(assetUrl) || sha256 == null) continue;
                if(best == null || SemVer.CompareForChannel(version, best.Version, prefs.Channel) > 0) {
                    best = new ReleaseAsset {
                        Version = version,
                        Url = assetUrl,
                        Sha256 = sha256,
                    };
                }
            }
        }
        return best;
    }
    private static string ParseSha256Digest(string digest) {
        const string prefix = "sha256:";
        if(string.IsNullOrEmpty(digest) || !digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        string hex = digest.Substring(prefix.Length);
        return hex.Length == 64 ? hex.ToLowerInvariant() : null;
    }
    private static bool IsTrustedReleaseUrl(string value) {
        return Uri.TryCreate(value, UriKind.Absolute, out Uri uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase);
    }
    private HttpClient CreateClient() {
        HttpClient client = new ProxyRoute(ProxyConfig.Load(dataRoot)).CreateClient();
        client.Timeout = ApiTimeout;
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Quartz-Bootstrap/" + EngineInfo.Version);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
    private static async Task<string> DownloadTextAsync(
        HttpClient client, string url, int maximumBytes, CancellationToken cancellation) {
        using HttpResponseMessage response = await client
            .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using MemoryStream buffer = new();
        await CopyWithLimitAsync(stream, buffer, maximumBytes, null, cancellation).ConfigureAwait(false);
        return buffer.TryGetBuffer(out ArraySegment<byte> seg)
            ? Encoding.UTF8.GetString(seg.Array, seg.Offset, seg.Count)
            : Encoding.UTF8.GetString(buffer.ToArray());
    }
    private static async Task<string> DownloadFileAsync(
        HttpClient client, string url, string destinationPath, CancellationToken cancellation) {
        // Timeout only bounds time-to-headers; the body is bounded by the caller's token and the byte cap.
        using HttpResponseMessage response = await client
            .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using Stream source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using FileStream destination = new(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        using IncrementalHash hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await CopyWithLimitAsync(source, destination, MaximumPackageBytes, hasher, cancellation).ConfigureAwait(false);
        return BitConverter.ToString(hasher.GetHashAndReset()).Replace("-", "").ToLowerInvariant();
    }
    private static async Task CopyWithLimitAsync(
        Stream source, Stream destination, long maximumBytes, IncrementalHash hasher, CancellationToken cancellation) {
        byte[] buffer = new byte[81920];
        long total = 0;
        while(true) {
            int read = await source.ReadAsync(buffer, 0, buffer.Length, cancellation).ConfigureAwait(false);
            if(read == 0) return;
            total += read;
            if(total > maximumBytes) throw new InvalidDataException("the downloaded update asset is too large");
            hasher?.AppendData(buffer, 0, read);
            await destination.WriteAsync(buffer, 0, read, cancellation).ConfigureAwait(false);
        }
    }
    private static void VerifyChecksumHash(string actual, string expected) {
        if(expected == null) throw new InvalidDataException("the release asset has no checksum");
        if(!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"checksum mismatch: expected {expected}, got {actual}");
    }
}
