#nullable enable
using Newtonsoft.Json.Linq;
using Quartz.IO.Interface;
namespace Quartz.Net;
internal sealed class NetworkSettings : ISettingsFile {
    public bool ProxyEnabled;
    public string ProxyAddress = "";
    public string ProxyUsername = "";
    public string ProxyPassword = "";
    public ProxyConfig ToConfig() => ProxyConfig.Create(ProxyEnabled, ProxyAddress, ProxyUsername, ProxyPassword);
    public JToken Serialize() => new JObject {
        [ProxyConfig.EnabledKey] = ProxyEnabled,
        [ProxyConfig.AddressKey] = ProxyAddress,
        [ProxyConfig.UsernameKey] = ProxyUsername,
        [ProxyConfig.PasswordKey] = ProxyPassword
    };
    public void Deserialize(JToken token) {
        ProxyEnabled = token.Value<bool?>(ProxyConfig.EnabledKey) ?? false;
        ProxyAddress = token.Value<string>(ProxyConfig.AddressKey) ?? "";
        ProxyUsername = token.Value<string>(ProxyConfig.UsernameKey) ?? "";
        ProxyPassword = token.Value<string>(ProxyConfig.PasswordKey) ?? "";
    }
}
