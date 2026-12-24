using Quartz.Core;
using Quartz.Features.Overlay;
using UnityEngine;
namespace Quartz.Features.Replay;

// OrbitRender also scans persistent canvases, including inactive ones. Keep menu
// and dialog objects intact but exclude their graphics until it restores the game.
internal sealed class ReplayCanvases {
    private readonly List<Canvas> overlays = [];
    private readonly List<Canvas> hidden = [];
    private bool collected;

    internal IEnumerable<Canvas> Collect() {
        if(collected || !ReplaySession.Rendering || MainCore.Runtime == null) return overlays;
        GameObject owner = MainCore.Root;
        if(owner == null) return overlays;
        collected = true;
        Transform root = owner.transform;
        for(int i = 0; i < root.childCount; i++) {
            Transform child = root.GetChild(i);
            if(!child.TryGetComponent(out Canvas canvas)) continue;
            if(OverlayCanvases.IncludeInRender(child.name)) overlays.Add(canvas);
            else if(canvas.enabled) {
                canvas.enabled = false;
                hidden.Add(canvas);
            }
        }
        return overlays;
    }

    internal void Restore() {
        foreach(Canvas canvas in hidden) {
            if(canvas != null) canvas.enabled = true;
        }
        overlays.Clear();
        hidden.Clear();
        collected = false;
    }
}
