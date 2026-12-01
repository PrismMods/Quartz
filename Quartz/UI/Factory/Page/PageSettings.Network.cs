using Quartz.Localization;
using Quartz.Net;
using Quartz.Resource;
using Quartz.UI.Generator;
using Quartz.UI.Objects.Impl;
using Quartz.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Factory.Page;
internal static partial class PageSettings {
    private static GameObject proxyStatusRow;
    private static void CreateNetworkSection(RectTransform content) {
        NetworkSettings conf = NetworkConfig.Conf;
        NetworkSettings def = new();
        GenerateUI.AddTextH1(GenerateUI.Row(content.transform)).gameObject
            .AddComponent<TextLocalization>().Init("NETWORK", "Network");
        GenerateUI.ToggleTip(
            content.transform,
            def.ProxyEnabled,
            conf.ProxyEnabled,
            v => { conf.ProxyEnabled = v; CommitProxy(); },
            "Use Proxy",
            "network_proxy",
            "Sends every connection Quartz makes through an HTTP proxy: updates, TUF, addon checks and CSS images. While this is on, nothing connects directly, even if the proxy fails."
        );
        ProxyInput(content, def.ProxyAddress, conf.ProxyAddress, v => conf.ProxyAddress = v.Trim(),
            "Proxy Address", "network_proxy_address");
        ProxyInput(content, def.ProxyUsername, conf.ProxyUsername, v => conf.ProxyUsername = v,
            "Username (optional)", "network_proxy_username");
        UIInput password = ProxyInput(content, def.ProxyPassword, conf.ProxyPassword, v => conf.ProxyPassword = v,
            "Password (optional)", "network_proxy_password");
        password.InputField.contentType = TMP_InputField.ContentType.Password;
        // The label already shows the plain text; only a text change redraws it masked.
        password.InputField.SetTextWithoutNotify("");
        password.InputField.SetTextWithoutNotify(conf.ProxyPassword);
        GenerateUI.AddLocalizedMutedText(
            GenerateUI.Row(content.transform, 32f),
            "NETWORK_PROXY_HINT",
            "HTTP proxies only, as host:port (for example 127.0.0.1:8080). The password is stored as plain text."
        );
        RectTransform statusRow = GenerateUI.Row(content.transform, 32f);
        proxyStatusRow = statusRow.gameObject;
        TextMeshProUGUI status = GenerateUI.AddLocalizedMutedText(
            statusRow,
            "NETWORK_PROXY_INVALID",
            "The proxy address isn't valid, so Quartz's connections are blocked."
        );
        status.color = new Color(1f, 0.72f, 0.35f, 0.9f);
        RefreshProxyStatus();
    }
    private static UIInput ProxyInput(
        RectTransform content, string def, string value, Action<string> set, string placeholder, string id
    ) {
        UIInput input = GenerateUI.Input(
            GenerateUI.Row(content.transform), def, value, static _ => { }, placeholder,
            MainCore.Spr.Get(UISprite.Text128), id);
        // On finish, not per key: a half-typed host must never receive a connection or the credentials.
        input.OnComplete = v => {
            set(v ?? "");
            CommitProxy();
        };
        return input;
    }
    private static void CommitProxy() {
        NetworkConfig.Commit();
        RefreshProxyStatus();
    }
    private static void RefreshProxyStatus() {
        if(proxyStatusRow == null) return;
        proxyStatusRow.SetActive(QuartzHttp.ProxyError != ProxyError.None);
        if(pageContent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(pageContent);
    }
}
