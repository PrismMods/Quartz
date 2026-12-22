#nullable enable
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
namespace Quartz.Net;
// Read on every request, so a changed setting reaches clients that already exist. Shared like ProxyConfig.
internal sealed class ProxyRoute : IWebProxy {
    private volatile ProxyConfig config;
    public ProxyRoute(ProxyConfig config) => this.config = config;
    public ProxyConfig Config {
        get => config;
        set => config = value;
    }
    private static IWebProxy? SystemProxy => WebRequest.DefaultWebProxy;
    public ICredentials? Credentials {
        get {
            ProxyConfig current = config;
            return current.Enabled ? current.Credentials : SystemProxy?.Credentials;
        }
        set => throw new NotSupportedException();
    }
    public Uri? GetProxy(Uri destination) {
        ProxyConfig current = config;
        EnsureUsable(current);
        if(current.Enabled) return current.Address;
        IWebProxy? system = SystemProxy;
        return system == null ? destination : system.GetProxy(destination);
    }
    public bool IsBypassed(Uri host) {
        ProxyConfig current = config;
        EnsureUsable(current);
        return !current.Enabled && (SystemProxy?.IsBypassed(host) ?? true);
    }
    private static void EnsureUsable(ProxyConfig config) {
        if(config.Error == ProxyError.None) return;
        throw new HttpRequestException(config.Error == ProxyError.Unreadable
            ? "The proxy settings could not be read, so the connection was blocked."
            : "The proxy address is not valid, so the connection was blocked.");
    }
    public HttpClient CreateClient(bool autoRedirect = true, bool cookies = true) => new(new Guard(this,
        new HttpClientHandler {
            AllowAutoRedirect = autoRedirect,
            UseCookies = cookies,
            UseProxy = true,
            Proxy = this,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        }));
    // Runtimes differ in what they do with a throwing IWebProxy; failing first never lets a request out.
    private sealed class Guard : DelegatingHandler {
        private readonly ProxyRoute route;
        public Guard(ProxyRoute route, HttpMessageHandler inner) : base(inner) => this.route = route;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) {
            EnsureUsable(route.config);
            return base.SendAsync(request, token);
        }
    }
}
