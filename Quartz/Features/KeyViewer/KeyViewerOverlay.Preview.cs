using Quartz.Features.KeyViewer.Layout;
using UnityEngine;
namespace Quartz.Features.KeyViewer;
public static partial class KeyViewerOverlay {
    internal static List<DmNoteSpec> PreviewKeySpecs(List<KvElement> keys) {
        List<DmNoteSpec> specs = [];
        if(Conf == null) return specs;
        ApplyDmRuntimeSettings();
        float top = float.PositiveInfinity;
        foreach(KvElement el in keys) {
            DmNoteSpec spec = ParseDmNoteSpec(el.GlobalKey, el.Raw, false);
            AdoptLayoutElement(spec, el);
            specs.Add(spec);
            top = Mathf.Min(top, spec.Y);
        }
        ApplyCssToSpecs(specs);
        foreach(DmNoteSpec spec in specs) ResolveDmTrackGeometry(spec, top);
        return specs;
    }
    internal static RawRain SpawnPreviewRain(RainManager manager, DmNoteSpec spec, float start) {
        RawRain raw = manager.Rent();
        FillDmRain(raw, spec, start, false, spec.TrackX + spec.NoteW * 0.5f, spec.NoteW);
        manager.Enqueue(raw);
        return raw;
    }
    internal static float PreviewTrackHeight => Conf != null && Conf.DmNoteEffect ? Mathf.Max(1f, dmTrackHeight) : 0f;
}
