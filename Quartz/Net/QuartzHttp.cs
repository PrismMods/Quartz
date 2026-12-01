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
}
