#nullable enable
namespace Quartz.Net;
// The only way the mod opens HTTP connections, so the proxy setting covers all of them.
internal static class QuartzHttp {
    private static readonly ProxyRoute Route = new(ProxyConfig.Off);
    public static bool ProxyEnabled => Route.Config.Enabled;
    public static ProxyError ProxyError => Route.Config.Error;
    public static void Apply(ProxyConfig config) => Route.Config = config;
    public static HttpClient CreateClient(bool autoRedirect = true, bool cookies = true) =>
        Route.CreateClient(autoRedirect, cookies);
    public static Task<ProbeResult[]> ProbeAsync((string Name, string Url)[] targets, TimeSpan limit, CancellationToken token) =>
        Task.WhenAll(targets.Select(t => NetworkProbe.RunAsync(Route, t.Name, t.Url, limit, token)));
}
