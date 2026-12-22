#nullable enable
using Quartz.Core;
using Quartz.IO;
namespace Quartz.Net;
internal static class NetworkConfig {
    private static SettingsFile<NetworkSettings>? file;
    public static NetworkSettings Conf => file!.Data;
    // Has to run before anything in the mod opens a connection.
    public static void Initialize() {
        ProxyConfig config = ProxyConfig.Load(MainCore.Paths.RootPath);
        QuartzHttp.Apply(config);
        file = SettingsFile<NetworkSettings>.Loaded(ProxyConfig.FileName);
        // Saving defaults over an unreadable file must not turn the proxy off behind the user's back.
        if(config.Error == ProxyError.Unreadable) file.Data.ProxyEnabled = true;
        if(config.Error != ProxyError.None) MainCore.Log.Wrn("[Network] the proxy setting is unusable; connections are blocked");
        else if(config.Enabled) MainCore.Log.Msg("[Network] using the configured proxy");
    }
    // Saved right away: a profile switch drops pending saves, and the update engine reads this file at launch.
    public static void Commit() {
        QuartzHttp.Apply(Conf.ToConfig());
        file!.Save();
    }
}
