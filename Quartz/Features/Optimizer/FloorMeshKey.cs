using System;
namespace Quartz.Features.Optimizer;
public readonly struct FloorMeshKey : IEquatable<FloorMeshKey> {
    public readonly bool IsSprite;
    public readonly int Angle0Bits;
    public readonly int Angle1Bits;
    public readonly int WidthBits;
    public readonly int LengthBits;
    public readonly int CurvaturePoints;
    public FloorMeshKey(bool isSprite, float angle0, float angle1, float width, float length, int curvaturePoints) {
        IsSprite = isSprite;
        if(isSprite) {
            Angle0Bits = 0;
            Angle1Bits = 0;
            WidthBits = 0;
            LengthBits = 0;
            CurvaturePoints = 0;
            return;
        }
        Angle0Bits = FloatBits(angle0);
        Angle1Bits = FloatBits(angle1);
        WidthBits = FloatBits(width);
        LengthBits = FloatBits(length);
        CurvaturePoints = curvaturePoints;
    }
    private static int FloatBits(float value) => BitConverter.SingleToInt32Bits(value == 0f ? 0f : value);
    public bool Equals(FloorMeshKey other) =>
        IsSprite == other.IsSprite
        && Angle0Bits == other.Angle0Bits
        && Angle1Bits == other.Angle1Bits
        && WidthBits == other.WidthBits
        && LengthBits == other.LengthBits
        && CurvaturePoints == other.CurvaturePoints;
    public override bool Equals(object obj) => obj is FloorMeshKey other && Equals(other);
    public override int GetHashCode() {
        unchecked {
            int hash = IsSprite ? 1 : 0;
            hash = (hash * 397) ^ Angle0Bits;
            hash = (hash * 397) ^ Angle1Bits;
            hash = (hash * 397) ^ WidthBits;
            hash = (hash * 397) ^ LengthBits;
            hash = (hash * 397) ^ CurvaturePoints;
            return hash;
        }
    }
}
