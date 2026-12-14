using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Quartz.Core;
using Quartz.Resource;
using Quartz.UI.Utility;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace Quartz.Features.KeyViewer;
public static partial class KeyViewerOverlay {
    private static void MarkCssPending(Box box) {
        if(box == null || box.InCssContinuous || box.InCssPending) return;
        box.InCssPending = true;
        cssPendingFx.Add(box);
    }
    private static void ApplyCssState(Box box, bool pressed) {
        try {
            ApplyCssStateInner(box, pressed);
        } catch(Exception ex) {
            MainCore.Log.Msg("[KeyViewer] CSS state failed: " + ex.Message);
        }
    }
    private static void ApplyCssStateInner(Box box, bool pressed) {
        DmNoteSpec spec = box.Dm;
        if(box.Label != null && (spec.LabelGlow.On || spec.ActiveLabelGlow.On)) {
            CssGlow g = pressed ? spec.ActiveLabelGlow : spec.LabelGlow;
            if(!box.HasAppliedLabelGlow || !box.AppliedLabelGlow.SameAs(g) || spec.PressedDisplayText.Length > 0) {
                TMPTextShadow.Apply(box.Label, g.On, g.X, g.Y, g.Blur, g.Color);
                box.AppliedLabelGlow = g;
                box.HasAppliedLabelGlow = true;
            }
        }
        if(box.Value != null && (spec.CounterGlow.On || spec.ActiveCounterGlow.On)) {
            CssGlow g = pressed ? spec.ActiveCounterGlow : spec.CounterGlow;
            TMPTextShadow.Apply(box.Value, g.On, g.X, g.Y, g.Blur, g.Color);
        }
        if(box.Value != null && spec.CounterStrokeWidth > 0.01f) {
            Color stroke = pressed ? spec.ActiveCounterStroke : spec.CounterStroke;
            float w = stroke.a > 0.001f ? Mathf.Clamp(spec.CounterStrokeWidth * 0.1f, 0f, 0.5f) : 0f;
            if(box.CounterStrokeMat == null) {
                box.CounterStrokeMat = box.Value.fontMaterial;
                box.HasAppliedCounterStroke = false;
            }
            if(!box.HasAppliedCounterStroke || box.AppliedCounterStrokeWidth != w
                || (w > 0f && box.AppliedCounterStroke != stroke)) {
                Material mat = box.CounterStrokeMat;
                if(w > 0f) {
                    mat.SetColor(ShaderUtilities.ID_OutlineColor, stroke);
                    mat.SetFloat(ShaderUtilities.ID_OutlineWidth, w);
                } else {
                    mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0f);
                }
                box.AppliedCounterStroke = stroke;
                box.AppliedCounterStrokeWidth = w;
                box.HasAppliedCounterStroke = true;
            }
        }
        if(box.Glow != null) {
            CssGlow g = pressed ? spec.ActiveBoxGlow : spec.BoxGlow;
            if(box.Glow.enabled != g.On) box.Glow.enabled = g.On;
            if(g.On && box.Glow.color != g.Color) box.Glow.color = g.Color;
        }
        if(spec.HasStateTransform) {
            Vector2 off = pressed ? spec.ActiveOffset : spec.IdleOffset;
            Vector2 scl = pressed ? spec.ActiveScale : spec.IdleScale;
            float rot = pressed ? spec.ActiveRot : spec.IdleRot;
            if(!box.HasAppliedTransform || box.AppliedTransOff != off || box.AppliedTransScale != scl || box.AppliedTransRot != rot) {
                RectTransform fillRt = box.FillRect != null ? box.FillRect : (box.FillRect = box.Fill.rectTransform);
                fillRt.anchoredPosition = new Vector2(spec.X + off.x, -(spec.Y + off.y));
                fillRt.localScale = new Vector3(scl.x, scl.y, 1f);
                fillRt.localRotation = rot == 0f ? Quaternion.identity : Quaternion.Euler(0f, 0f, -rot);
                box.AppliedTransOff = off;
                box.AppliedTransScale = scl;
                box.AppliedTransRot = rot;
                box.HasAppliedTransform = true;
            }
        }
        ApplyImageState(box, spec, pressed);
        ApplyPseudoState(box.BeforeLayer, pressed ? spec.ActiveBefore : spec.IdleBefore);
        ApplyPseudoState(box.AfterLayer, pressed ? spec.ActiveAfter : spec.IdleAfter);
        bool fillGradOn = false;
        if(box.FillGrad != null) {
            CssAnimGradient fg = pressed ? spec.ActiveFillGradient : spec.FillGradient;
            fillGradOn = fg != null;
            if(box.FillGrad.enabled != fillGradOn) box.FillGrad.enabled = fillGradOn;
            if(fg != null && !ReferenceEquals(fg, box.LastFillGrad)) {
                ApplySurfaceGradient(box.FillGrad, fg, spec.W, spec.H);
                box.LastFillGrad = fg;
            }
        }
        if(box.FillGradMask != null && box.Fill != null) {
            Color baseBg = pressed ? spec.ActiveBg : spec.Bg;
            float backdrop = pressed ? spec.ActiveBackdrop : spec.IdleBackdrop;
            float alpha = backdrop > 0f && spec.FillGradient == null && spec.ActiveFillGradient == null
                ? Mathf.Max(baseBg.a, Mathf.Clamp01(0.25f + backdrop * 0.03f))
                : baseBg.a;
            bool hideFillGraphic = fillGradOn || alpha <= 0.002f;
            if(box.FillGradMask.showMaskGraphic == hideFillGraphic)
                box.FillGradMask.showMaskGraphic = !hideFillGraphic;
            if(hideFillGraphic && box.Fill.color != Color.white) box.Fill.color = Color.white;
        }
        if(box.BorderGradMask != null) {
            CssAnimGradient border = pressed ? spec.ActiveBorderGradient : spec.BorderGradient;
            bool on = border != null;
            if(box.BorderGradMask.activeSelf != on) box.BorderGradMask.SetActive(on);
            if(box.Border != null && box.Border.enabled == on) box.Border.enabled = !on;
            if(border != null && !ReferenceEquals(border, box.LastBorderGrad)) {
                ApplySurfaceGradient(box.BorderGrad, border, spec.W, spec.H);
                box.LastBorderGrad = border;
            }
        }
        if(spec.TransitionSec > 0.01f) {
            box.TransStart = KvClock.Now;
            MarkCssPending(box);
        }
    }
    private static Color Mul(Color a, Color b) => new(a.r * b.r, a.g * b.g, a.b * b.b, a.a);
    private static void ApplyPseudoState(RawImage layer, CssLayerRt rt) {
        if(layer == null) return;
        if(rt == null) {
            if(layer.enabled) layer.enabled = false;
            return;
        }
        if(!layer.enabled) layer.enabled = true;
        if(!rt.HasGradient && layer.color != rt.Bg) layer.color = rt.Bg;
    }
    private static void CssTick(float time) {
        for(int i = 0; i < cssFx.Count; i++) {
            Box box = cssFx[i];
            if(box?.Dm == null) continue;
            try {
                TickBox(box, time);
            } catch(Exception e) { Diag.Ignore(e); }
        }
        for(int i = cssPendingFx.Count - 1; i >= 0; i--) {
            Box box = cssPendingFx[i];
            if(box?.Dm == null) {
                RemoveCssPendingAt(i);
                continue;
            }
            try {
                TickBox(box, time);
            } catch(Exception e) { Diag.Ignore(e); }
            if(box.TransStart < 0f) RemoveCssPendingAt(i);
        }
    }
    private static void RemoveCssPendingAt(int index) {
        cssPendingFx[index].InCssPending = false;
        int last = cssPendingFx.Count - 1;
        if(index != last) cssPendingFx[index] = cssPendingFx[last];
        cssPendingFx.RemoveAt(last);
    }
    private static void TickBox(Box box, float time) {
        DmNoteSpec spec = box.Dm;
        bool pressed = box.Pressed;
        CssAnimGradient lg = pressed ? spec.ActiveLabelGradient : spec.LabelGradient;
        if(lg != null && (lg.Period > 0.01f || lg != box.GradLabelApplied || box.GradLabelText == null) && box.Label != null) {
            ApplyGlyphGradient(box.Label, lg, time, ref box.GradLabelText);
            box.GradLabelApplied = lg;
        }
        CssAnimGradient cg = pressed ? spec.ActiveCounterGradient : spec.CounterGradient;
        if(cg != null && (cg.Period > 0.01f || cg != box.GradValueApplied || box.GradValueText == null) && box.Value != null) {
            ApplyGlyphGradient(box.Value, cg, time, ref box.GradValueText);
            box.GradValueApplied = cg;
        }
        CssAnimGradient fg = pressed ? spec.ActiveFillGradient : spec.FillGradient;
        if(fg != null && fg.Period > 0.01f && box.FillGrad != null && box.FillGrad.enabled) {
            box.FillGrad.uvRect = new Rect((time / fg.Period) % 1f, 0f, 1f, 1f);
        }
        ScrollLayer(box.BeforeLayer, pressed ? spec.ActiveBefore : spec.IdleBefore, time);
        ScrollLayer(box.AfterLayer, pressed ? spec.ActiveAfter : spec.IdleAfter, time);
        if(box.TransStart >= 0f && spec.TransitionSec > 0.01f) {
            TickTransition(box, spec, pressed, time);
        }
    }
    private static void ScrollLayer(RawImage layer, CssLayerRt rt, float time) {
        if(rt is { HasGradient: true, GradPeriod: > 0.01f } && layer != null && layer.enabled) {
            layer.uvRect = new Rect((time / rt.GradPeriod) % 1f, 0f, 1f, 1f);
        }
    }
    private static void TickTransition(Box box, DmNoteSpec spec, bool pressed, float time) {
        float t = Mathf.Clamp01((time - box.TransStart) / spec.TransitionSec);
        if(spec.FillGradient == null && spec.ActiveFillGradient == null && spec.Bg != spec.ActiveBg && box.Fill != null) {
            Color fillTo = pressed ? spec.ActiveBg : spec.Bg;
            Color fillFrom = pressed ? spec.Bg : spec.ActiveBg;
            box.Fill.color = Color.Lerp(fillFrom, fillTo, t);
        }
        if(spec.Outline != spec.ActiveOutline && box.Border != null) {
            box.Border.color = Color.Lerp(pressed ? spec.Outline : spec.ActiveOutline,
                pressed ? spec.ActiveOutline : spec.Outline, t);
        }
        if(spec.LabelGradient == null && spec.ActiveLabelGradient == null && spec.Text != spec.ActiveText && box.Label != null) {
            box.Label.color = Color.Lerp(pressed ? spec.Text : spec.ActiveText,
                pressed ? spec.ActiveText : spec.Text, t);
        }
        if(t >= 1f) box.TransStart = -1f;
    }
    internal static void ApplyGlyphGradient(TMP_Text tmp, CssAnimGradient g, float time, ref string lastText) {
        if(g.Stops.Length == 0) return;
        string text = tmp.text;
        if(!string.Equals(text, lastText, StringComparison.Ordinal)) {
            tmp.ForceMeshUpdate();
            lastText = text;
        }
        TMP_TextInfo info = tmp.textInfo;
        if(info == null || info.characterCount == 0) return;
        float scroll = g.Period > 0.01f ? (time / g.Period) % 1f : 0f;
        int count = info.characterCount;
        int lastMat = -1;
        Color32[] cols = null;
        bool wrote = false;
        for(int i = 0; i < count; i++) {
            ref TMP_CharacterInfo ch = ref info.characterInfo[i];
            if(!ch.isVisible) continue;
            float u = count > 1 ? (float)i / (count - 1) : 0f;
            Color32 col = SampleGradient(g, u + scroll);
            int mat = ch.materialReferenceIndex;
            if(cols == null || mat != lastMat) {
                cols = info.meshInfo[mat].colors32;
                lastMat = mat;
            }
            int vi = ch.vertexIndex;
            cols[vi] = col;
            cols[vi + 1] = col;
            cols[vi + 2] = col;
            cols[vi + 3] = col;
            wrote = true;
        }
        if(wrote) tmp.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
    }
}
