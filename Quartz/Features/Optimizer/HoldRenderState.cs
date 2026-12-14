namespace Quartz.Features.Optimizer;
public struct HoldRenderInputs {
    public object Head;
    public object Tail;
    public object Next;
    public float StartExtend;
    public float NextExtend;
    public float TileSize;
    public float StartX;
    public float StartY;
    public float StartZ;
    public float HeadX;
    public float HeadY;
    public float HeadZ;
    public float TailX;
    public float TailY;
    public float TailZ;
    public float StartRadius;
    public float TailRadius;
    public float HeadScale;
    public float TailScale;
    public double ExitAngle;
    public float TouchR;
    public float TouchG;
    public float TouchB;
    public float TouchA;
    public float CompletionEased;
    public float Completion;
    public float HeadOpacity;
    public float TailOpacity;
    public float HoldOpacity;
    public bool ShowTiming;
    public bool RendererEnabled;
    public readonly bool SameAs(in HoldRenderInputs o) =>
        ReferenceEquals(Head, o.Head)
        && ReferenceEquals(Tail, o.Tail)
        && ReferenceEquals(Next, o.Next)
        && StartExtend == o.StartExtend
        && NextExtend == o.NextExtend
        && TileSize == o.TileSize
        && StartX == o.StartX && StartY == o.StartY && StartZ == o.StartZ
        && HeadX == o.HeadX && HeadY == o.HeadY && HeadZ == o.HeadZ
        && TailX == o.TailX && TailY == o.TailY && TailZ == o.TailZ
        && StartRadius == o.StartRadius
        && TailRadius == o.TailRadius
        && HeadScale == o.HeadScale
        && TailScale == o.TailScale
        && ExitAngle == o.ExitAngle
        && TouchR == o.TouchR && TouchG == o.TouchG && TouchB == o.TouchB && TouchA == o.TouchA
        && CompletionEased == o.CompletionEased
        && Completion == o.Completion
        && HeadOpacity == o.HeadOpacity
        && TailOpacity == o.TailOpacity
        && HoldOpacity == o.HoldOpacity
        && ShowTiming == o.ShowTiming
        && RendererEnabled == o.RendererEnabled;
}
public sealed class HoldRenderState {
    private HoldRenderInputs last;
    private int epoch;
    public bool Primed { get; private set; }
    public bool Matches(in HoldRenderInputs inputs, int currentEpoch) => Primed && epoch == currentEpoch && last.SameAs(inputs);
    public void Record(in HoldRenderInputs inputs, int currentEpoch) {
        last = inputs;
        epoch = currentEpoch;
        Primed = true;
    }
    public void Invalidate() {
        Primed = false;
        last = default;
    }
}
