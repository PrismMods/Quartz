using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Quartz.Net;
namespace Quartz.Bootstrap;
// Last-resort repair when Runtime/ is missing: re-download this bootstrap's own release zip and restore its runtime. Never a different version.
public static class RecoveryInstaller {
    private const long MaximumPackageBytes = 256L * 1024 * 1024;
    private const long MaximumExtractedBytes = 512L * 1024 * 1024;
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromSeconds(120);
    public static bool TryRestore(string runtimeRoot, string dataRoot, Action<string> msg, Action<string> warn) {
        string url = $"https://github.com/{BootstrapInfo.RepoOwner}/{BootstrapInfo.RepoName}"
            + $"/releases/download/v{BootstrapInfo.Version}/{BootstrapInfo.AssetName}";
        string packagePath = Path.Combine(runtimeRoot, "recovery-" + Guid.NewGuid().ToString("N") + ".zip");
        try {
            msg($"restoring the {BootstrapInfo.Version} runtime from {url}");
            Directory.CreateDirectory(runtimeRoot);
            Download(url, packagePath, dataRoot);
            InstallArchive(packagePath, runtimeRoot);
            msg("the runtime was restored");
            return true;
        } catch(Exception e) {
            warn("the runtime could not be restored: " + e.Message);
            return false;
        } finally {
            try {
                if(File.Exists(packagePath)) File.Delete(packagePath);
            } catch(Exception cleanup) {
                warn("could not remove the recovery download: " + cleanup.Message);
            }
        }
    }
    public static string InstallArchive(string packagePath, string runtimeRoot) {
        string versionsRoot = Path.Combine(runtimeRoot, "versions");
        string staging = Path.Combine(runtimeRoot, "recovery-extract-" + Guid.NewGuid().ToString("N"));
        string target = Path.Combine(versionsRoot, BootstrapInfo.Version);
        string prefix = BootstrapInfo.ZipRuntimeRel + "/versions/" + BootstrapInfo.Version + "/";
        try {
            string stagingFull = Path.GetFullPath(staging);
            Directory.CreateDirectory(stagingFull);
            string rootPrefix = stagingFull + Path.DirectorySeparatorChar;
            StringComparer dirComparer = Path.DirectorySeparatorChar == '\\'
                ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            HashSet<string> createdDirs = new(dirComparer) { stagingFull };
            byte[] buffer = new byte[65536];
            using(FileStream package = File.OpenRead(packagePath))
            using(ZipArchive archive = new(package, ZipArchiveMode.Read)) {
                long extracted = 0;
                foreach(ZipArchiveEntry entry in archive.Entries) {
                    string name = entry.FullName.Replace('\\', '/');
                    if(!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    string relative = name.Substring(prefix.Length);
                    if(relative.Length == 0 || string.IsNullOrEmpty(entry.Name)) continue;
                    extracted = checked(extracted + entry.Length);
                    if(extracted > MaximumExtractedBytes)
                        throw new InvalidDataException("the recovery package is too large");
                    string destination = Path.GetFullPath(Path.Combine(
                        stagingFull, relative.Replace('/', Path.DirectorySeparatorChar)));
                    if(!destination.StartsWith(rootPrefix, StringComparison.Ordinal))
                        throw new InvalidDataException("the recovery package contains an unsafe path");
                    string parentDir = Path.GetDirectoryName(destination) ?? stagingFull;
                    if(createdDirs.Add(parentDir)) Directory.CreateDirectory(parentDir);
                    using Stream source = entry.Open();
                    using FileStream output = new(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    int read;
                    while((read = source.Read(buffer, 0, buffer.Length)) > 0)
                        output.Write(buffer, 0, read);
                }
            }
            if(!File.Exists(Path.Combine(staging, BootstrapInfo.PayloadFileName))
                || !File.Exists(Path.Combine(staging, BootstrapInfo.EngineFileName))
                || !File.Exists(Path.Combine(staging, "runtime.json")))
                throw new InvalidDataException($"the recovery package has no complete runtime under {prefix}");
            Directory.CreateDirectory(versionsRoot);
            if(Directory.Exists(target)) Directory.Delete(target, true);
            Directory.Move(staging, target);
            return target;
        } finally {
            try {
                if(Directory.Exists(staging)) Directory.Delete(staging, true);
            } catch(Exception e) {
                _ = e.Message;
            }
        }
    }
    private static void Download(string url, string destinationPath, string dataRoot) {
        using CancellationTokenSource timeout = new(DownloadTimeout);
        Task operation = Task.Run(() => DownloadAsync(url, destinationPath, dataRoot, timeout.Token));
        try {
            if(Task.WhenAny(operation, Task.Delay(DownloadTimeout, timeout.Token)).GetAwaiter().GetResult() != operation) {
                timeout.Cancel();
                _ = operation.ContinueWith(
                    completed => _ = completed.Exception,
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted,
                    TaskScheduler.Default);
                throw new TimeoutException($"the recovery download timed out after {DownloadTimeout.TotalSeconds:0}s");
            }
            operation.GetAwaiter().GetResult();
        } finally {
            timeout.Cancel();
        }
    }
    private static async Task DownloadAsync(string url, string destinationPath, string dataRoot, CancellationToken cancellation) {
        using HttpClient client = new ProxyRoute(ProxyConfig.Load(dataRoot)).CreateClient();
        client.Timeout = Timeout.InfiniteTimeSpan;
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Quartz-Bootstrap/" + BootstrapInfo.Version);
        using HttpResponseMessage response = await client
            .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using Stream source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using FileStream destination = new(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        byte[] buffer = new byte[81920];
        long total = 0;
        while(true) {
            int read = await source.ReadAsync(buffer, 0, buffer.Length, cancellation).ConfigureAwait(false);
            if(read == 0) return;
            total += read;
            if(total > MaximumPackageBytes) throw new InvalidDataException("the recovery download is too large");
            await destination.WriteAsync(buffer, 0, read, cancellation).ConfigureAwait(false);
        }
    }
}
