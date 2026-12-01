using System.Net;
using System.Net.Sockets;
using System.Text;
using Newtonsoft.Json.Linq;
using Quartz.Features.KeyViewer;
using Quartz.Net;
using static Asserts;
static class ProxyTests {
    public static void TestAddressParsing() {
        foreach((string text, string host, int port) in new[] {
            ("127.0.0.1:8080", "127.0.0.1", 8080), ("http://proxy.example:80", "proxy.example", 80),
            ("  proxy.example:3128/  ", "proxy.example", 3128), ("[::1]:8080", "[::1]", 8080)
        }) {
            Assert(ProxyConfig.TryParseAddress(text, out Uri uri), "accepted: " + text);
            Assert(uri!.Host == host && uri.Port == port, "parsed: " + text);
        }
        foreach(string text in new[] {
            null, "", "   ", "proxy.example", "proxy.example:", "proxy.example:0", "proxy.example:99999", "https://proxy.example:443",
            "socks5://127.0.0.1:1080", "http://user:pass@proxy.example:80", "proxy.example:80/path", "proxy.example:80?q", ":8080"
        }) Assert(!ProxyConfig.TryParseAddress(text, out _), "rejected: " + text);
    }
    public static void TestConfigFile() {
        string root = Path.Combine(Path.GetTempPath(), "quartz-proxy-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try {
            string path = Path.Combine(root, ProxyConfig.FileName);
            Assert(!ProxyConfig.Load(root).Enabled && !ProxyConfig.Load(null).Enabled, "no file means no proxy");
            NetworkSettings saved = new() { ProxyEnabled = true, ProxyAddress = "127.0.0.1:8080", ProxyUsername = "u", ProxyPassword = "p" };
            File.WriteAllText(path, saved.Serialize().ToString());
            ProxyConfig config = ProxyConfig.Load(root);
            Assert(config.Enabled && config.Error == ProxyError.None && config.Address!.Port == 8080, "saved proxy read back");
            Assert(config.Credentials!.UserName == "u" && config.Credentials.Password == "p", "credentials read back");
            NetworkSettings loaded = new();
            loaded.Deserialize(JToken.Parse(File.ReadAllText(path)));
            Assert(loaded.ProxyEnabled && loaded.ProxyAddress == saved.ProxyAddress && loaded.ProxyPassword == "p", "settings round-trip");
            File.WriteAllText(path, "{ broken");
            Assert(ProxyConfig.Load(root).Error == ProxyError.Unreadable, "an unreadable file blocks instead of going direct");
            File.WriteAllText(path, """{ "ProxyEnabled": true, "ProxyAddress": "nope" }""");
            Assert(ProxyConfig.Load(root).Error == ProxyError.BadAddress, "a bad address blocks instead of going direct");
            File.WriteAllText(path, """{ "ProxyEnabled": false, "ProxyAddress": "nope" }""");
            Assert(ProxyConfig.Load(root).Error == ProxyError.None, "a bad address is harmless while off");
        } finally { Directory.Delete(root, true); }
    }
    public static void TestRequestsGoThroughProxy() {
        using FakeProxy proxy = new();
        ProxyRoute route = new(ProxyConfig.Create(true, proxy.Address, null, null));
        using HttpClient client = route.CreateClient();
        Assert(client.GetStringAsync("http://quartz-test.invalid/a").GetAwaiter().GetResult() == "proxied",
            "an unresolvable host is reached through the proxy");
        Assert(proxy.Requests[0].StartsWith("GET http://quartz-test.invalid/a "), "plain requests use the absolute form");
        Assert(Fails(client, "https://quartz-test.invalid/b"), "the fake proxy refuses tunnels");
        Assert(proxy.Requests[^1].StartsWith("CONNECT quartz-test.invalid:443 "), "HTTPS is tunnelled through the proxy");
    }
    public static void TestProxyCredentials() {
        using FakeProxy proxy = new() { RequireAuth = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("user:secret")) };
        using HttpClient ok = new ProxyRoute(ProxyConfig.Create(true, proxy.Address, "user", "secret")).CreateClient();
        Assert(ok.GetStringAsync("http://quartz-test.invalid/").GetAwaiter().GetResult() == "proxied", "credentials answer the challenge");
        using HttpClient bad = new ProxyRoute(ProxyConfig.Create(true, proxy.Address, "user", "wrong")).CreateClient();
        Assert(Fails(bad, "http://quartz-test.invalid/"), "wrong credentials fail");
    }
    public static void TestChangesReachExistingClients() {
        using FakeProxy origin = new();
        using FakeProxy proxy = new();
        ProxyRoute route = new(ProxyConfig.Off);
        using HttpClient client = route.CreateClient();
        string url = "http://" + origin.Address + "/x";
        client.GetStringAsync(url).GetAwaiter().GetResult();
        Assert(origin.Requests.Count == 1 && proxy.Requests.Count == 0, "off connects directly");
        route.Config = ProxyConfig.Create(true, proxy.Address, null, null);
        client.GetStringAsync(url).GetAwaiter().GetResult();
        Assert(origin.Requests.Count == 1 && proxy.Requests.Count == 1, "on routes the same client through the proxy, loopback included");
        route.Config = ProxyConfig.Off;
        client.GetStringAsync(url).GetAwaiter().GetResult();
        Assert(origin.Requests.Count == 2 && proxy.Requests.Count == 1, "off again connects directly");
    }
    public static void TestUnusableProxyNeverGoesDirect() {
        using FakeProxy origin = new();
        string url = "http://" + origin.Address + "/x";
        using HttpClient invalid = new ProxyRoute(ProxyConfig.Create(true, "nope", null, null)).CreateClient();
        Assert(Fails(invalid, url), "an invalid address fails the request");
        string dead;
        using(FakeProxy closed = new()) dead = closed.Address;
        using HttpClient unreachable = new ProxyRoute(ProxyConfig.Create(true, dead, null, null)).CreateClient();
        Assert(Fails(unreachable, url), "an unreachable proxy fails the request");
        Assert(origin.Requests.Count == 0, "nothing was sent directly");
    }
    public static void TestLocalDnsIsSkipped() {
        Uri unresolvable = new("https://quartz-test.invalid/");
        NetworkPolicy policy = new("test", "quartz-test.invalid");
        Assert(Throws(() => policy.EnsurePublicHostAsync(unresolvable, default).GetAwaiter().GetResult()), "resolved locally without a proxy");
        QuartzHttp.Apply(ProxyConfig.Create(true, "127.0.0.1:9", null, null));
        try {
            policy.EnsurePublicHostAsync(unresolvable, default).GetAwaiter().GetResult();
            Assert(Throws(() => policy.EnsurePublicHostAsync(new("https://other.invalid/"), default).GetAwaiter().GetResult()),
                "the host allowlist still applies behind a proxy");
        } finally { QuartzHttp.Apply(ProxyConfig.Off); }
        foreach(string host in new[] { "localhost", "localhost.", "router", "a.localhost", "nas.local", "x.internal" })
            Assert(Throws(() => CssAssetDownloader.EnsureProxiedHost(host)), "private name rejected: " + host);
        CssAssetDownloader.EnsureProxiedHost("cdn.example.com");
    }
    public static void TestConnectionProbe() {
        using FakeProxy open = new();
        using FakeProxy locked = new() { RequireAuth = "Basic never" };
        string dead;
        using(FakeProxy closed = new()) dead = closed.Address;
        ProbeResult direct = Probe(ProxyConfig.Off, "http://" + open.Address + "/");
        Assert(direct.Outcome == ProbeOutcome.Ok && !direct.Proxied && direct.Detail >= 0, "direct success");
        ProbeResult proxied = Probe(ProxyConfig.Create(true, open.Address, null, null), "http://quartz-test.invalid/");
        Assert(proxied.Outcome == ProbeOutcome.Ok && proxied.Proxied, "success through the proxy");
        Assert(Probe(ProxyConfig.Create(true, "nope", null, null), "http://" + open.Address + "/").Outcome == ProbeOutcome.Blocked, "bad address");
        ProxyConfig wrong = ProxyConfig.Create(true, locked.Address, "user", "wrong");
        Assert(Probe(wrong, "http://quartz-test.invalid/").Outcome == ProbeOutcome.ProxyAuth, "rejected credentials over HTTP");
        Assert(Probe(wrong, "https://quartz-test.invalid/").Outcome == ProbeOutcome.ProxyAuth, "rejected credentials over HTTPS");
        Assert(Probe(ProxyConfig.Create(true, dead, null, null), "https://quartz-test.invalid/").Outcome == ProbeOutcome.Unreachable, "dead proxy");
        TcpListener silent = new(IPAddress.Loopback, 0);
        silent.Start();
        try {
            string mute = "127.0.0.1:" + ((IPEndPoint)silent.LocalEndpoint).Port;
            Assert(Probe(ProxyConfig.Create(true, mute, null, null), "https://quartz-test.invalid/", 500).Outcome == ProbeOutcome.Timeout, "silent proxy");
            using CancellationTokenSource stop = new(200);
            bool canceled = false;
            try {
                NetworkProbe.RunAsync(new ProxyRoute(ProxyConfig.Create(true, mute, null, null)), "t", "https://quartz-test.invalid/",
                    TimeSpan.FromSeconds(20), stop.Token).GetAwaiter().GetResult();
            } catch(Exception e) when(e is OperationCanceledException or HttpRequestException) { canceled = true; }
            Assert(canceled, "a canceled test reports no result");
        } finally { silent.Stop(); }
        Assert(NetworkProbe.Classify(new HttpRequestException("x", new System.Security.Authentication.AuthenticationException("y")))
            == ProbeOutcome.Certificate, "an untrusted certificate is told apart");
    }
    private static ProbeResult Probe(ProxyConfig config, string url, int limitMs = 8000) =>
        NetworkProbe.RunAsync(new ProxyRoute(config), "t", url, TimeSpan.FromMilliseconds(limitMs), CancellationToken.None).GetAwaiter().GetResult();
    private static bool Fails(HttpClient client, string url) => Throws(() => client.GetStringAsync(url).GetAwaiter().GetResult());
    private static bool Throws(Action action) {
        try { action(); } catch(Exception e) when(e is HttpRequestException or InvalidDataException or SocketException) { return true; }
        return false;
    }
    private sealed class FakeProxy : IDisposable {
        private readonly TcpListener listener = new(IPAddress.Loopback, 0);
        public List<string> Requests { get; } = [];
        public string RequireAuth { get; init; }
        public string Address => "127.0.0.1:" + port;
        private readonly int port;
        public FakeProxy() {
            listener.Start();
            port = ((IPEndPoint)listener.LocalEndpoint).Port;
            _ = Task.Run(Serve);
        }
        private async Task Serve() {
            try {
                while(true) {
                    using TcpClient client = await listener.AcceptTcpClientAsync();
                    using StreamReader reader = new(client.GetStream(), Encoding.ASCII);
                    string first = await reader.ReadLineAsync() ?? "";
                    string auth = null;
                    for(string line; !string.IsNullOrEmpty(line = await reader.ReadLineAsync());)
                        if(line.StartsWith("Proxy-Authorization: ", StringComparison.OrdinalIgnoreCase)) auth = line[21..];
                    Requests.Add(first);
                    string response = RequireAuth != null && auth != RequireAuth
                        ? "HTTP/1.1 407 Auth\r\nProxy-Authenticate: Basic realm=\"t\"\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"
                        : first.StartsWith("CONNECT")
                            ? "HTTP/1.1 502 No\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"
                            : "HTTP/1.1 200 OK\r\nContent-Length: 7\r\nConnection: close\r\n\r\nproxied";
                    await client.GetStream().WriteAsync(Encoding.ASCII.GetBytes(response));
                }
            } catch(Exception e) when(e is SocketException or ObjectDisposedException or IOException) { }
        }
        public void Dispose() => listener.Stop();
    }
}
