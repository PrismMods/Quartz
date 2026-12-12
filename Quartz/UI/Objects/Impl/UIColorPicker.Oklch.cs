using Quartz.UI.Utility;
using UnityEngine;
namespace Quartz.UI.Objects.Impl;
public enum UIColorMode { Rgb, Hsv, Oklch }
// OKLCH chart and hue bar, ported from O5Kit's O5ColorPicker (LGPLv3, see THIRD-PARTY-NOTICES.md).
public sealed partial class UIColorPicker {
    private const int SrgbLutSize = 2048;
    private const float OklchMaxChroma = 0.37f;
    private const float OklchPadX = 0.03f;
    private const float OklchHueYMin = 0.03f;
    private const float OklchHueYMax = 0.14f;
    private const float OklchChartYMin = 0.20f;
    private const float OklchChartYMax = 0.97f;
    private const float OklchChartCorner = 0.03f;
    private const float OklchHueCorner = 0.025f;
    private static readonly byte[] linearToSrgb = BuildSrgbLut();
    private static readonly Color32[] hueStrip = BuildHueStrip();
    private static readonly float[] maxChromaByX = new float[TextureSize];
    private float oklchL, oklchC, oklchH;
    // Kept apart from Value: a gamut-clipped or grey colour would lose its chroma and hue.
    private void SyncOklch() {
        Oklch.FromRgb(Value, out oklchL, out oklchC, out float h);
        if(oklchC >= 1e-4f) oklchH = h;
    }
    private void ApplyOklch() {
        Value = Oklch.ToRgb(oklchL, oklchC, oklchH, Value.a);
        Color.RGBToHSV(Value, out hue, out saturation, out brightness);
        UpdateVisuals();
        onChanged?.Invoke(Value);
    }
    private void SetOklchChannel(int channel, float value) {
        switch(channel) {
            case 0: oklchL = Mathf.Clamp01(value); break;
            case 1: oklchC = Mathf.Clamp(value, 0f, OklchMaxChroma); break;
            default: oklchH = Mathf.Clamp01(value / 360f); break;
        }
        ApplyOklch();
    }
    private bool BeginOklch(Vector2 normalized) {
        float u = normalized.x + 0.5f;
        float v = normalized.y + 0.5f;
        if(u < -0.02f || u > 1.02f || v < -0.02f || v > 1.02f) return false;
        dragTarget = v <= (OklchHueYMax + OklchChartYMin) * 0.5f ? DragTarget.Hue : DragTarget.Triangle;
        return true;
    }
    private void ApplyOklchPointer(Vector2 normalized) {
        float t = Mathf.Clamp01((normalized.x + 0.5f - OklchPadX) / (1f - (OklchPadX * 2f)));
        if(dragTarget == DragTarget.Hue) {
            oklchH = t;
        } else {
            oklchL = t;
            float raw = Mathf.Clamp01((normalized.y + 0.5f - OklchChartYMin) / (OklchChartYMax - OklchChartYMin)) * OklchMaxChroma;
            Oklch.Direction(oklchH, out float cos, out float sin);
            oklchC = Mathf.Min(raw, Oklch.MaxChroma(oklchL, cos, sin));
        }
        ApplyOklch();
    }
    private void PlaceOklchHandles(float size) {
        const float span = 1f - (OklchPadX * 2f);
        hueHandle.anchoredPosition = new Vector2(
            (OklchPadX + (oklchH * span) - 0.5f) * size,
            (((OklchHueYMin + OklchHueYMax) * 0.5f) - 0.5f) * size);
        float chartV = Mathf.Lerp(OklchChartYMin, OklchChartYMax, Mathf.Clamp01(oklchC / OklchMaxChroma));
        colorHandle.anchoredPosition = new Vector2(
            (OklchPadX + (Mathf.Clamp01(oklchL) * span) - 0.5f) * size, (chartV - 0.5f) * size);
    }
    private void RenderOklch(Texture2D tex) {
        Array.Clear(sharedPixels, 0, sharedPixels.Length);
        const float uMin = OklchPadX;
        const float uMax = 1f - OklchPadX;
        const float spanX = uMax - uMin;
        const float chartSpan = OklchChartYMax - OklchChartYMin;
        const float step = 1f / TextureSize;
        const float aaMask = step * 1.25f;
        const float bgR = 20f, bgG = 20f, bgB = 26f, bgA = 165f;
        Oklch.Direction(oklchH, out float cos, out float sin);
        for(int x = 0; x < TextureSize; x++)
            maxChromaByX[x] = Oklch.MaxChroma(Mathf.Clamp01((((x + 0.5f) * step) - uMin) / spanX), cos, sin);
        float aaC = OklchMaxChroma / (chartSpan * TextureSize) * 1.5f;
        for(int y = 0; y < TextureSize; y++) {
            float v = (y + 0.5f) * step;
            bool chart = v >= OklchChartYMin - step && v <= OklchChartYMax + step;
            bool bar = !chart && v >= OklchHueYMin - step && v <= OklchHueYMax + step;
            if(!chart && !bar) continue;
            int row = y * TextureSize;
            float rawC = Mathf.Clamp01((v - OklchChartYMin) / chartSpan) * OklchMaxChroma;
            for(int x = 0; x < TextureSize; x++) {
                float u = (x + 0.5f) * step;
                float mask = bar
                    ? RoundedRect(u, v, uMin, uMax, OklchHueYMin, OklchHueYMax, OklchHueCorner, aaMask)
                    : RoundedRect(u, v, uMin, uMax, OklchChartYMin, OklchChartYMax, OklchChartCorner, aaMask);
                if(mask <= 0f) continue;
                if(bar) {
                    Color32 strip = hueStrip[x];
                    strip.a = (byte)Mathf.RoundToInt(255f * mask);
                    sharedPixels[row + x] = strip;
                    continue;
                }
                float maxC = maxChromaByX[x];
                if(rawC > maxC + aaC) {
                    sharedPixels[row + x] = new Color32((byte)bgR, (byte)bgG, (byte)bgB, (byte)Mathf.RoundToInt(bgA * mask));
                    continue;
                }
                float l = Mathf.Clamp01((u - uMin) / spanX);
                Oklch.TryLinear(l, Mathf.Min(rawC, maxC), cos, sin, out float lr, out float lg, out float lb);
                float r = SrgbByte(lr), g = SrgbByte(lg), b = SrgbByte(lb);
                float edgeDistance = Mathf.Abs(rawC - maxC);
                if(edgeDistance < aaC) {
                    float edge = (1f - (edgeDistance / aaC)) * 0.30f;
                    r = Mathf.RoundToInt(r + ((255f - r) * edge));
                    g = Mathf.RoundToInt(g + ((255f - g) * edge));
                    b = Mathf.RoundToInt(b + ((255f - b) * edge));
                }
                float cover = rawC <= maxC ? 1f : Mathf.Clamp01(1f - ((rawC - maxC) / aaC));
                sharedPixels[row + x] = new Color32(
                    (byte)Mathf.RoundToInt(bgR + ((r - bgR) * cover)),
                    (byte)Mathf.RoundToInt(bgG + ((g - bgG) * cover)),
                    (byte)Mathf.RoundToInt(bgB + ((b - bgB) * cover)),
                    (byte)Mathf.RoundToInt((bgA + ((255f - bgA) * cover)) * mask));
            }
        }
        tex.SetPixels32(sharedPixels);
        tex.Apply(false, false);
    }
    private static float RoundedRect(float u, float v, float xMin, float xMax, float yMin, float yMax, float radius, float aa) {
        float dx = Mathf.Max(Mathf.Abs(u - ((xMin + xMax) * 0.5f)) - (((xMax - xMin) * 0.5f) - radius), 0f);
        float dy = Mathf.Max(Mathf.Abs(v - ((yMin + yMax) * 0.5f)) - (((yMax - yMin) * 0.5f) - radius), 0f);
        float distance = Mathf.Sqrt((dx * dx) + (dy * dy)) - radius;
        return Mathf.Clamp01(0.5f - (distance / aa));
    }
    private static byte SrgbByte(float c) => linearToSrgb[(int)((Mathf.Clamp01(c) * SrgbLutSize) + 0.5f)];
    private static byte[] BuildSrgbLut() {
        byte[] lut = new byte[SrgbLutSize + 1];
        for(int i = 0; i <= SrgbLutSize; i++)
            lut[i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(Oklch.ToSrgb((float)i / SrgbLutSize)) * 255f);
        return lut;
    }
    private static Color32[] BuildHueStrip() {
        Color32[] strip = new Color32[TextureSize];
        for(int x = 0; x < TextureSize; x++) {
            float u = (x + 0.5f) / TextureSize;
            strip[x] = Oklch.ToRgb(0.70f, 0.17f, Mathf.Clamp01((u - OklchPadX) / (1f - (OklchPadX * 2f))));
        }
        return strip;
    }
}
