#nullable enable
using System.IO;
using System.Net;
using Newtonsoft.Json.Linq;
namespace Quartz.Net;
internal enum ProxyError { None, BadAddress, Unreadable }
// Also compiled into the bootstrap and the update engine, which run before the mod: no game or mod types here.
internal sealed class ProxyConfig {
    public const string FileName = "Network.json";
    public const string EnabledKey = "ProxyEnabled";
    public const string AddressKey = "ProxyAddress";
    public const string UsernameKey = "ProxyUsername";
    public const string PasswordKey = "ProxyPassword";
    public static readonly ProxyConfig Off = new(false, null, null, ProxyError.None);
    public bool Enabled { get; }
    public Uri? Address { get; }
    public NetworkCredential? Credentials { get; }
    // Set while enabled without a usable address: requests fail instead of going out directly.
    public ProxyError Error { get; }
    private ProxyConfig(bool enabled, Uri? address, NetworkCredential? credentials, ProxyError error) {
        Enabled = enabled;
        Address = address;
        Credentials = credentials;
        Error = error;
    }
    public static ProxyConfig Create(bool enabled, string? address, string? username, string? password) {
        if(!enabled) return Off;
        if(!TryParseAddress(address, out Uri? uri)) return new(true, null, null, ProxyError.BadAddress);
        NetworkCredential? credentials = string.IsNullOrEmpty(username) ? null : new(username, password ?? "");
        return new(true, uri, credentials, ProxyError.None);
    }
    public static ProxyConfig Load(string? dataRoot) {
        try {
            if(string.IsNullOrEmpty(dataRoot)) return Off;
            string path = Path.Combine(dataRoot!, FileName);
            if(!File.Exists(path)) return Off;
            JObject root = JObject.Parse(File.ReadAllText(path));
            return Create(root.Value<bool?>(EnabledKey) ?? false, root.Value<string>(AddressKey),
                root.Value<string>(UsernameKey), root.Value<string>(PasswordKey));
        } catch(Exception e) {
            _ = e.Message;
            return new(true, null, null, ProxyError.Unreadable);
        }
    }
    // "host:port" or "http://host:port". The game's Mono speaks HTTP proxies only.
    public static bool TryParseAddress(string? text, out Uri? address) {
        address = null;
        text = text?.Trim();
        if(string.IsNullOrEmpty(text)) return false;
        string full = text!.Contains("://") ? text : "http://" + text;
        if(!Uri.TryCreate(full, UriKind.Absolute, out Uri? uri)) return false;
        if(uri.Scheme != Uri.UriSchemeHttp || uri.Host.Length == 0 || uri.UserInfo.Length > 0) return false;
        if(uri.PathAndQuery != "/" || uri.Fragment.Length > 0) return false;
        // Uri hides an explicit :80, and a missing port would silently mean it.
        if(uri.Port <= 0 || !full.TrimEnd('/').EndsWith(":" + uri.Port, StringComparison.Ordinal)) return false;
        address = uri;
        return true;
    }
}
