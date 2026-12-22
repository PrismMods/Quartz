#if !IL2CPP
using Facet;
using Quartz.Net;
using UnityEngine;
using UnityEngine.UIElements;
namespace Quartz.UI.FacetUi;
/// <summary>
/// Settings' Network card, row for row as the classic page's section: the proxy, and a test of the servers Quartz uses. A text
/// is written when its field is done with, never per key: a half-typed host must not receive a connection or the credentials.
/// </summary>
internal static partial class ShellSettings {
    private static readonly NetworkSettings NetDef = new();
    private static NetworkSettings Net => NetworkConfig.Conf;

    private static void NetworkCard(VisualElement p) {
        VisualElement card = Card(p, "NETWORK");
        ShellRows.Toggle(card, "NETWORK_PROXY", "network_proxy", Bind.To(() => Net.ProxyEnabled, v => Net.ProxyEnabled = v), null, Commit, o => {
            o.Default = NetDef.ProxyEnabled;
            o.Tooltip = "DESC_NETWORK_PROXY";
        });
        ProxyText(card, "NETWORK_PROXY_ADDRESS", Bind.To(() => Net.ProxyAddress, v => Net.ProxyAddress = (v ?? "").Trim()));
        ProxyText(card, "NETWORK_PROXY_USERNAME", Bind.To(() => Net.ProxyUsername, v => Net.ProxyUsername = v ?? ""));
        Control<string> password = ProxyText(card, "NETWORK_PROXY_PASSWORD", Bind.To(() => Net.ProxyPassword, v => Net.ProxyPassword = v ?? ""));
        if(password?.Input is TextField field) field.isPasswordField = true;
        ShellRows.PadText(ShellRows.Paragraph(card, "NETWORK_PROXY_HINT"));
        ShellRows.Info(card, "NETWORK_PROXY_INVALID", () => QuartzHttp.ProxyError, _ => QuartzHost.Translate("NETWORK_PROXY_INVALID"),
            () => QuartzHttp.ProxyError != ProxyError.None, () => Role.Danger);
        ShellRows.Primary(Controls.Action(card, "", "NETWORK_TEST", () => QuartzShell.Do("network.test", NetworkCheck.Run), o => {
            o.Id = "NETWORK_TEST";
            o.Tooltip = "DESC_NETWORK_TEST";
            o.EnabledWhen = () => !NetworkCheck.Busy;
        }));
        Controls.Live(card, () => (NetworkCheck.Busy, NetworkCheck.Results), box => {
            if(!NetworkCheck.Busy && NetworkCheck.Results.Count == 0) return;
            Label text = ShellRows.Wrapped(Ui.Muted(box, NetworkCheck.Busy ? QuartzHost.Translate("NETWORK_TESTING")
                : string.Join("\n", NetworkCheck.Results.Select(Describe)), true));
            text.name = "menu-network-results";
            text.enableRichText = true;
            ShellRows.PadText(text);
        });
        // Only while shown, as the Updates card: the search index builds this page detached.
        Action changed = () => QuartzShell.Surface?.Refresh();
        if(card != null) Ui.WhileAttached(card, () => NetworkCheck.Changed += changed, () => NetworkCheck.Changed -= changed);
    }

    private static Control<string> ProxyText(VisualElement card, string key, Bind<string> bind) =>
        ShellRows.Text(card, key, bind, 0, null, Commit, o => {
            o.Default = "";
            o.Undoable = false;   // an undo would send the credentials to a host the player has moved on from
        });

    private static void Commit() {
        NetworkConfig.Commit();
        NetworkCheck.Reset();
    }

    private static string Describe(ProbeResult r) {
        string line = string.Format(QuartzHost.Translate(r.Outcome switch {
            ProbeOutcome.Ok when r.Proxied => "NETWORK_TEST_OK_PROXY",
            ProbeOutcome.Ok => "NETWORK_TEST_OK",
            ProbeOutcome.Blocked => "NETWORK_TEST_BLOCKED",
            ProbeOutcome.ProxyAuth => "NETWORK_TEST_AUTH",
            ProbeOutcome.Certificate => "NETWORK_TEST_CERT",
            ProbeOutcome.Timeout => "NETWORK_TEST_TIMEOUT",
            ProbeOutcome.HttpError => "NETWORK_TEST_HTTP",
            _ => "NETWORK_TEST_UNREACHABLE",
        }), r.Name, r.Detail);
        return $"<color={(r.Outcome == ProbeOutcome.Ok ? "#9EEBB8" : "#FFB859")}>{line}</color>";
    }
}
#endif
