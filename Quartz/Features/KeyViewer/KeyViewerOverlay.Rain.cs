using UnityEngine;
namespace Quartz.Features.KeyViewer;
public static partial class KeyViewerOverlay {
    private static RawRain SpawnDmRain(Box box, float now, bool ghost) {
        DmNoteSpec spec = box.Dm;
        if(spec == null || tabubActive) return null;
        RainManager manager = box.Rain;
        if(manager == null) return null;
        RawRain raw = manager.Rent();
        FillDmRain(raw, spec, now, ghost, box.CenterX, box.BoxW);
        manager.Enqueue(raw);
        return raw;
    }
    private static void FillDmRain(RawRain raw, DmNoteSpec spec, float now, bool ghost, float centerX, float width) {
        raw.Group = 1;
        raw.Order = spec.ZIndex;
        raw.StartTime = now;
        raw.AnchorX = centerX;
        raw.Width = width;
        raw.BaseY = -spec.TrackBottomY;
        raw.TrackHeight = Mathf.Max(1f, dmTrackHeight);
        raw.Speed = Mathf.Max(1f, dmNoteSpeed);
        raw.FadePx = Mathf.Max(0f, dmFadePx);
        raw.Reverse = dmNoteReverse;
        raw.Color = ghost ? spec.GhostRain : spec.Rain;
        raw.ColorTop = ghost ? spec.GhostRainTop : spec.RainTop;
        raw.ColorBottom = ghost ? spec.GhostRainBottom : spec.RainBottom;
        raw.BodyGradient = ghost ? spec.GhostRainGradient : spec.RainGradient;
        raw.GlowSize = spec.RainGlowOn ? spec.RainGlowSize : 0f;
        raw.GlowTop = ghost ? spec.GhostRainGlowTop : spec.RainGlowTop;
        raw.GlowBottom = ghost ? spec.GhostRainGlowBottom : spec.RainGlowBottom;
        raw.GlowGradient = ghost ? spec.GhostRainGlowGradient : spec.RainGlowGradient;
        if(spec.RainShadowOn) {
            raw.ShadowColor = spec.RainShadowColor;
            raw.ShadowX = spec.RainShadowX;
            raw.ShadowY = spec.RainShadowY;
        }
        raw.BorderColor = spec.NoteBorderColor;
        raw.BorderWidth = spec.NoteBorderWidth;
        raw.BorderSide = spec.NoteBorderSide;
        raw.CornerRadius = spec.NoteRadius;
        if(ghost && Conf.GhostRainDotted) {
            raw.Dotted = true;
            raw.DotLength = Conf.GhostRainDotLength;
            raw.GapLength = Conf.GhostRainGapLength;
        }
    }
}
