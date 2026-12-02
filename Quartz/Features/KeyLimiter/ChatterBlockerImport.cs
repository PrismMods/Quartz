using Quartz.Interop;
using UnityEngine;
namespace Quartz.Features.KeyLimiter;
public sealed class ChatterBlockerImport : IImportHandler {
    public int Apply(ImportSource source) {
        int count = 0;
        bool v1 = source.Kind == ImportSourceKind.KorenResourcePackV1;
        bool on;
        if(v1 ? source.TryBool("KCBOn", out on) : source.TryExtra(ImportKeys.ChatterEnabled, out on)) {
            ChatterBlocker.EnsureConf();
            ChatterBlocker.Conf.Enabled = on;
            count++;
        }
        if(v1 && source.TryFloat("KCBThresholdMs", out float ms)) {
            ChatterBlocker.EnsureConf();
            ChatterBlocker.Conf.ThresholdMs = Mathf.Max(0f, ms);
            count++;
        } else if(!v1 && source.TryExtra(ImportKeys.ChatterThresholdMs, out int threshold)) {
            ChatterBlocker.EnsureConf();
            ChatterBlocker.Conf.ThresholdMs = Mathf.Max(0, threshold);
            count++;
        }
        return count;
    }
    public void Refresh() {
        ChatterBlocker.EnsureConf();
        ChatterBlocker.Save();
    }
}
