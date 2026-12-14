using Quartz.Core;
namespace Quartz.Features.Tuf;
internal static class TufErrors {
    internal static string DescribeInstall(Exception error) => error is InvalidDataException
        ? string.Format(MainCore.Tr.Get("TUF_BAD_LEVEL_FILE",
            "This level's download is broken or has no playable chart. Retry, or report the level on TUF. ({0})"), error.Message)
        : Describe(error);
    internal static string Describe(Exception error) => TufNetworkPolicy.Classify(error) switch {
        TufFailure.Timeout => MainCore.Tr.Get("TUF_TIMEOUT", "TUF timed out. Try again."),
        TufFailure.RateLimited => MainCore.Tr.Get("TUF_RATE_LIMITED", "TUF is getting too many requests. Wait a minute, then try again."),
        TufFailure.ServerDown => MainCore.Tr.Get("TUF_SERVER_DOWN", "TUF's server is having trouble. Try again in a few minutes."),
        TufFailure.NotFound => MainCore.Tr.Get("TUF_NOT_FOUND", "TUF couldn't find this. It may have been removed."),
        _ => error.Message,
    };
}
