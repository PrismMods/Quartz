#nullable enable
using System.Net;
using Quartz.Net;
namespace Quartz.Features.Tuf;
public static class TufNetworkPolicy {
    public static bool IsAllowedDownloadUri(Uri? uri) => NetworkPolicy.Tuf.IsAllowed(uri);
    public static Task EnsurePublicHostAsync(Uri uri, CancellationToken token) =>
        NetworkPolicy.Tuf.EnsurePublicHostAsync(uri, token);
    public static bool IsOfflineError(Exception error) => NetworkPolicy.IsOfflineError(error);
    public static bool IsNonPublic(IPAddress address) => NetworkPolicy.IsNonPublic(address);
    public static void EnsureSuccess(HttpResponseMessage response) {
        int status = (int)response.StatusCode;
        if(status is < 200 or >= 300) throw new TufHttpStatusException(status);
    }
    public static TufFailure Classify(Exception error) {
        if(error is OperationCanceledException or TimeoutException) return TufFailure.Timeout;
        for(Exception? current = error; current != null; current = current.InnerException) {
            if(current is not TufHttpStatusException http) continue;
            if(http.Status == 429) return TufFailure.RateLimited;
            if(http.Status >= 500) return TufFailure.ServerDown;
            if(http.Status == 404) return TufFailure.NotFound;
        }
        return TufFailure.Other;
    }
}
public enum TufFailure { Other, Timeout, RateLimited, ServerDown, NotFound }
public sealed class TufHttpStatusException(int status) : HttpRequestException("TUF answered HTTP " + status + ".") {
    public int Status { get; } = status;
}
