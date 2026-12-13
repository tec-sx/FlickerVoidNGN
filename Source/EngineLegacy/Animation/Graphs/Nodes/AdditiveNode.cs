using FlickerVoid.EngineLegacy.Animation.Poses;

namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>Adds pose Add's difference from its reference on top of pose Base by its weight, over the joints of an optional mask.</summary>
public sealed class AdditiveNode : PoseNode
{
    private const int Base = 0;
    private const int Add = 1;
    private const int WeightPin = 2;

    public float Weight { get; set; } = 1;

    public AdditiveReference Reference { get; set; }

    /// <summary>The name of the skeleton's mask the difference is weighed by, or null for the whole body.</summary>
    public string? Mask { get; set; }

    protected override IReadOnlyList<GraphPin> Pins => [GraphPin.Pose("Base"), GraphPin.Pose("Add"), GraphPin.Value("Weight", Weight)];

    protected internal override object? Compile(GraphCompileContext context)
    {
        if (Mask is null)
        {
            return Array.Empty<float>();
        }

        return context.FindMask(Mask);
    }

    protected internal override void Update(NodeContext context)
    {
        context.Read(Base);
        float weight = context.Value(WeightPin);
        if (weight > 0)
        {
            context.Read(Add);
        }
    }

    protected internal override void Evaluate(NodeContext context)
    {
        float weight = context.Value(WeightPin);
        if (weight <= 0)
        {
            context.CopyToOutput(Base);
            return;
        }

        PoseBuffer under = context.Pose(Base);
        PoseBuffer added = context.Pose(Add);
        if (Reference == AdditiveReference.Rest)
        {
            PoseBuffer difference = context.Scratch;
            PoseMath.MakeAdditive(added, context.Body.RestPose, difference);
            added = difference;
        }

        float[] mask = context.Data<float[]>();
        PoseMath.AddAdditive(under, added, weight, mask, context.Output);
    }

    protected internal override void Need(NeedContext context)
    {
        float[] mask = context.Data<float[]>();
        context.Pass(Base);
        if (mask.Length == 0)
        {
            context.Pass(Add);
        }
        else
        {
            context.PassInside(Add, mask);
        }
    }

    protected internal override void Report(NodeContext context, NodeReport report)
    {
        report.Summary = ReportText.Amount(Math.Clamp(context.Value(WeightPin), 0, 1));
    }
}
