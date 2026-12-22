using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Objects.Impl;
public sealed partial class UIColorPicker {
    private static Color32[] sharedRingPixels;
    private bool renderedOklch;
    private static Color32[] GetRingPixels() {
        if(sharedRingPixels != null) return sharedRingPixels;
        Color32[] ring = new Color32[TextureSize * TextureSize];
        const float invSize = 1f / TextureSize;
        const float invTwoPi = 1f / (Mathf.PI * 2f);
        const float ringInnerSq = RingInner * RingInner;
        const float ringOuterSq = RingOuter * RingOuter;
        for(int y = 0; y < TextureSize; y++) {
            float py = ((y + 0.5f) * invSize) - 0.5f;
            float pySq = py * py;
            int row = y * TextureSize;
            for(int x = 0; x < TextureSize; x++) {
                float px = ((x + 0.5f) * invSize) - 0.5f;
                float distSq = (px * px) + pySq;
                if(distSq >= ringInnerSq && distSq <= ringOuterSq) {
                    float angle = Mathf.Repeat(Mathf.Atan2(py, px) * invTwoPi, 1f);
                    ring[row + x] = Color.HSVToRGB(angle, 1f, 1f);
                }
            }
        }
        sharedRingPixels = ring;
        return ring;
    }
    private Texture2D EnsureTexture() {
        if(texture != null) return texture;
        texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false) {
            name = $"ColorPicker_{Id}",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        textureSprite = Sprite.Create(texture, new Rect(0f, 0f, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), 100f);
        wheelRect.GetComponent<Image>().sprite = textureSprite;
        renderedHue = -1f;
        return texture;
    }
    private void UpdateTexture() {
        if(!Expanded || !popupBuilt) return;
        Texture2D tex = EnsureTexture();
        bool oklch = mode == UIColorMode.Oklch;
        float active = oklch ? oklchH : hue;
        if(renderedHue >= 0f && renderedOklch == oklch
            && Mathf.Abs(Mathf.DeltaAngle(renderedHue * 360f, active * 360f)) < (oklch ? 0.25f : 0.5f)) return;
        renderedHue = active;
        renderedOklch = oklch;
        if(oklch) {
            RenderOklch(tex);
            return;
        }
        Array.Copy(GetRingPixels(), sharedPixels, sharedPixels.Length);
        Color hueColor = Color.HSVToRGB(hue, 1f, 1f);
        Vector2 huePoint = Direction(hue) * TriangleRadius;
        Vector2 whitePoint = Direction(hue + (1f / 3f)) * TriangleRadius;
        Vector2 blackPoint = Direction(hue - (1f / 3f)) * TriangleRadius;
        float v0x = whitePoint.x - huePoint.x;
        float v0y = whitePoint.y - huePoint.y;
        float v1x = blackPoint.x - huePoint.x;
        float v1y = blackPoint.y - huePoint.y;
        float denom = (v0x * v1y) - (v1x * v0y);
        if(Mathf.Abs(denom) >= 0.00001f) {
            float invDenom = 1f / denom;
            float minXf = Mathf.Min(huePoint.x, Mathf.Min(whitePoint.x, blackPoint.x));
            float maxXf = Mathf.Max(huePoint.x, Mathf.Max(whitePoint.x, blackPoint.x));
            float minYf = Mathf.Min(huePoint.y, Mathf.Min(whitePoint.y, blackPoint.y));
            float maxYf = Mathf.Max(huePoint.y, Mathf.Max(whitePoint.y, blackPoint.y));
            int minX = Mathf.Max(0, Mathf.FloorToInt((minXf + 0.5f) * TextureSize));
            int maxX = Mathf.Min(TextureSize - 1, Mathf.CeilToInt((maxXf + 0.5f) * TextureSize));
            int minY = Mathf.Max(0, Mathf.FloorToInt((minYf + 0.5f) * TextureSize));
            int maxY = Mathf.Min(TextureSize - 1, Mathf.CeilToInt((maxYf + 0.5f) * TextureSize));
            const float invSize = 1f / TextureSize;
            float hr = hueColor.r;
            float hg = hueColor.g;
            float hb = hueColor.b;
            for(int y = minY; y <= maxY; y++) {
                float py = ((y + 0.5f) * invSize) - 0.5f;
                float v2y = py - huePoint.y;
                int row = y * TextureSize;
                for(int x = minX; x <= maxX; x++) {
                    float px = ((x + 0.5f) * invSize) - 0.5f;
                    float v2x = px - huePoint.x;
                    float wy = ((v2x * v1y) - (v1x * v2y)) * invDenom;
                    if(wy < 0f) continue;
                    float wz = ((v0x * v2y) - (v2x * v0y)) * invDenom;
                    if(wz < 0f) continue;
                    float wx = 1f - wy - wz;
                    if(wx < 0f) continue;
                    sharedPixels[row + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01((hr * wx) + wy) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01((hg * wx) + wy) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01((hb * wx) + wy) * 255f),
                        255
                    );
                }
            }
        }
        tex.SetPixels32(sharedPixels);
        tex.Apply(false, false);
    }
    private static Vector2 Direction(float turns) {
        float radians = turns * Mathf.PI * 2f;
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
    }
    private static bool Barycentric(Vector2 point, Vector2 a, Vector2 b, Vector2 c, out Vector3 weights) {
        Vector2 v0 = b - a;
        Vector2 v1 = c - a;
        Vector2 v2 = point - a;
        float denominator = (v0.x * v1.y) - (v1.x * v0.y);
        if(Mathf.Abs(denominator) < 0.00001f) {
            weights = default;
            return false;
        }
        float y = ((v2.x * v1.y) - (v1.x * v2.y)) / denominator;
        float z = ((v0.x * v2.y) - (v2.x * v0.y)) / denominator;
        float x = 1f - y - z;
        weights = new Vector3(x, y, z);
        return x >= 0f && y >= 0f && z >= 0f;
    }
    private static Vector2 ClosestPointOnTriangle(Vector2 point, Vector2 a, Vector2 b, Vector2 c) {
        if(Barycentric(point, a, b, c, out _)) return point;
        Vector2 ab = ClosestPointOnSegment(point, a, b);
        Vector2 bc = ClosestPointOnSegment(point, b, c);
        Vector2 ca = ClosestPointOnSegment(point, c, a);
        float abDistance = (point - ab).sqrMagnitude;
        float bcDistance = (point - bc).sqrMagnitude;
        float caDistance = (point - ca).sqrMagnitude;
        if(abDistance <= bcDistance && abDistance <= caDistance) return ab;
        return bcDistance <= caDistance ? bc : ca;
    }
    private static Vector2 ClosestPointOnSegment(Vector2 point, Vector2 a, Vector2 b) {
        Vector2 segment = b - a;
        float length = segment.sqrMagnitude;
        if(length <= 0.00001f) return a;
        return a + (segment * Mathf.Clamp01(Vector2.Dot(point - a, segment) / length));
    }
}
