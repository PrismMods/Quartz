#nullable enable
using Quartz.Async;
using Quartz.Core;
namespace Quartz.Net;
// The settings page's connection test. Main thread only, apart from the requests themselves.
internal static class NetworkCheck {
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);
    private static CancellationTokenSource? active;
    public static bool Busy => active != null;
    public static IReadOnlyList<ProbeResult> Results { get; private set; } = [];
    public static event Action Changed = delegate { };
    public static async void Run() {
        if(Busy) return;
        CancellationTokenSource request = new();
        active = request;
        Results = [];
        Changed();
        ProbeResult[] results = [];
        try {
            results = await Task.Run(() => QuartzHttp.ProbeAsync(Targets(), Limit, request.Token)).ConfigureAwait(false);
        } catch(Exception e) when(request.IsCancellationRequested) { Diag.Ignore(e); }
        catch(Exception e) { MainCore.Log.Wrn("[Network] the connection test failed: " + e); }
        MainThread.Enqueue(() => {
            request.Dispose();
            // Reset() got here first: these results belong to settings that are gone.
            if(!ReferenceEquals(active, request)) return;
            active = null;
            Results = results;
            foreach(ProbeResult result in results)
                MainCore.Log.Msg($"[Network] test {result.Name}: {result.Outcome} {result.Detail} ({(result.Proxied ? "proxy" : "direct")})");
            Changed();
        });
    }
    public static void Reset() {
        CancellationTokenSource? request = active;
        active = null;
        Results = [];
        request?.Cancel();
        Changed();
    }
    private static (string, string)[] Targets() {
        // rate_limit is the one GitHub endpoint that does not use up the hourly allowance.
        (string, string) github = ("GitHub", "https://api.github.com/rate_limit");
        return Info.KeyViewerOnly ? [github] : [("TUF", "https://api.tuforums.com/v2/database/levels/packs?limit=1"), github];
    }
}
