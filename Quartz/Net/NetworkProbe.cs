#nullable enable
using System.Diagnostics;
using System.Security.Authentication;
namespace Quartz.Net;
internal enum ProbeOutcome { Ok, Blocked, ProxyAuth, Certificate, Timeout, Unreachable, HttpError }
internal readonly struct ProbeResult(string name, ProbeOutcome outcome, int detail, bool proxied) {
    public string Name { get; } = name;
    public ProbeOutcome Outcome { get; } = outcome;
    // Milliseconds when Ok, the status code when HttpError.
    public int Detail { get; } = detail;
    public bool Proxied { get; } = proxied;
}
internal static class NetworkProbe {
    private const int ProxyAuthRequired = 407;
    public static async Task<ProbeResult> RunAsync(ProxyRoute route, string name, string url, TimeSpan limit, CancellationToken token) {
        ProxyConfig config = route.Config;
        ProbeResult Result(ProbeOutcome outcome, int detail = 0) => new(name, outcome, detail, config.Enabled);
        if(config.Error != ProxyError.None) return Result(ProbeOutcome.Blocked);
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(limit);
        try {
            // A new client every time: a pooled connection would hide a proxy that has stopped working.
            using HttpClient client = route.CreateClient(autoRedirect: false, cookies: false);
            client.Timeout = Timeout.InfiniteTimeSpan;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Quartz-NetworkTest/1.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            Stopwatch watch = Stopwatch.StartNew();
            using HttpResponseMessage response = await client
                .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            int status = (int)response.StatusCode;
            if(response.IsSuccessStatusCode) return Result(ProbeOutcome.Ok, (int)watch.ElapsedMilliseconds);
            return status == ProxyAuthRequired ? Result(ProbeOutcome.ProxyAuth) : Result(ProbeOutcome.HttpError, status);
        } catch(Exception e) when(!token.IsCancellationRequested) {
            return Result(timeout.IsCancellationRequested ? ProbeOutcome.Timeout : Classify(e));
        }
    }
    internal static ProbeOutcome Classify(Exception error) {
        for(Exception? current = error; current != null; current = current.InnerException) {
            if(current is AuthenticationException) return ProbeOutcome.Certificate;
            if(current is OperationCanceledException) return ProbeOutcome.Timeout;
            // Newer runtimes throw for a refused tunnel instead of returning the proxy's response.
            if(current is HttpRequestException && current.Message.Contains("'407'")) return ProbeOutcome.ProxyAuth;
        }
        return ProbeOutcome.Unreachable;
    }
}
