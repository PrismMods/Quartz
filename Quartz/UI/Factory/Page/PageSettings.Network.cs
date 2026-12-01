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
    private static UIButton networkTestButton;
    private static GameObject networkResultRow;
    private static TextMeshProUGUI networkResultText;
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
        networkTestButton = GenerateUI.Button(
            GenerateUI.Row(content.transform), NetworkCheck.Run, "Test Connection", "network_test");
        networkTestButton.Rect.AddToolTip(
            "DESC_NETWORK_TEST",
            "Connects to the servers Quartz uses with the settings above and shows whether each one answered."
        );
        RectTransform resultRow = GenerateUI.Row(content.transform, 60f);
        networkResultRow = resultRow.gameObject;
        networkResultText = GenerateUI.AddMutedText(resultRow, 17f, 0.9f);
        networkResultText.richText = true;
        NetworkCheck.Changed -= RefreshNetworkCheck;
        NetworkCheck.Changed += RefreshNetworkCheck;
        RefreshNetworkCheck();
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
        NetworkCheck.Reset();
        RefreshProxyStatus();
    }
    private static void RefreshNetworkCheck() {
        if(networkResultRow == null || networkResultText == null || networkTestButton == null) return;
        bool busy = NetworkCheck.Busy;
        networkTestButton.SetBlocked(busy);
        networkResultText.text = busy
            ? GenerateUI.Tr("NETWORK_TESTING", "Testing…")
            : string.Join("\n", NetworkCheck.Results.Select(DescribeProbe));
        networkResultRow.SetActive(busy || NetworkCheck.Results.Count > 0);
        if(pageContent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(pageContent);
    }
    private static string DescribeProbe(ProbeResult result) {
        string format = result.Outcome switch {
            ProbeOutcome.Ok when result.Proxied => GenerateUI.Tr("NETWORK_TEST_OK_PROXY", "{0}: connected through the proxy ({1} ms)"),
            ProbeOutcome.Ok => GenerateUI.Tr("NETWORK_TEST_OK", "{0}: connected without a proxy ({1} ms)"),
            ProbeOutcome.Blocked => GenerateUI.Tr("NETWORK_TEST_BLOCKED", "{0}: blocked, the proxy address isn't valid"),
            ProbeOutcome.ProxyAuth => GenerateUI.Tr("NETWORK_TEST_AUTH", "{0}: the proxy rejected the username or password"),
            ProbeOutcome.Certificate => GenerateUI.Tr("NETWORK_TEST_CERT", "{0}: untrusted certificate, the network may be intercepting it"),
            ProbeOutcome.Timeout => GenerateUI.Tr("NETWORK_TEST_TIMEOUT", "{0}: timed out"),
            ProbeOutcome.HttpError => GenerateUI.Tr("NETWORK_TEST_HTTP", "{0}: unexpected response ({1})"),
            _ => GenerateUI.Tr("NETWORK_TEST_UNREACHABLE", "{0}: couldn't connect"),
        };
        string color = result.Outcome == ProbeOutcome.Ok ? "#9EEBB8" : "#FFB859";
        return $"<color={color}>{string.Format(format, result.Name, result.Detail)}</color>";
    }
    private static void RefreshProxyStatus() {
        if(proxyStatusRow == null) return;
        proxyStatusRow.SetActive(QuartzHttp.ProxyError != ProxyError.None);
        if(pageContent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(pageContent);
    }
}
