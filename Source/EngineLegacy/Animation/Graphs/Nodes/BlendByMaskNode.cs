using FlickerVoid.EngineLegacy.Animation.Poses;

namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>
/// Lays pose Layer over pose Base by its weight times the skeleton's mask, joint by joint, so a soft mask shares a body's middle
/// between the two; Layer decodes only the joints the mask weighs, and Base, at a whole weight, only those it leaves.
/// </summary>
public sealed class BlendByMaskNode : PoseNode
{
    private const int Base = 0;
    private const int Layer = 1;
    private const int WeightPin = 2;

    /// <summary>The name of the skeleton's mask.</summary>
    public string Mask { get; set; } = "";

    public float Weight { get; set; } = 1;

    protected override IReadOnlyList<GraphPin> Pins => [GraphPin.Pose("Base"), GraphPin.Pose("Layer"), GraphPin.Value("Weight", Weight)];

    protected internal override object? Compile(GraphCompileContext context) => context.FindMask(Mask);

    protected internal override void Update(NodeContext context)
    {
        context.Read(Base);
        float weight = ReadWeight(context);
        if (weight > 0)
        {
            context.Read(Layer);
        }
    }

    protected internal override void Evaluate(NodeContext context)
    {
        float weight = ReadWeight(context);
        if (weight <= 0)
        {
            context.CopyToOutput(Base);
            return;
        }

        PoseBuffer under = context.Pose(Base);
        PoseBuffer over = context.Pose(Layer);
        float[] mask = context.Data<float[]>();
        PoseMath.BlendMasked(under, over, weight, mask, context.Output);
    }

    protected internal override void Need(NeedContext context)
    {
        float[] mask = context.Data<float[]>();
        context.PassInside(Layer, mask);
        if (!context.IsLinked(WeightPin) && context.Default(WeightPin) >= 1)
        {
            context.PassOutside(Base, mask);
        }
        else
        {
            context.Pass(Base);
        }
    }

    private static float ReadWeight(NodeContext context)
    {
        float weight = context.Value(WeightPin);
        return Math.Clamp(weight, 0, 1);
    }

    protected internal override void Report(NodeContext context, NodeReport report)
    {
        string weight = ReportText.Amount(ReadWeight(context));
        report.Summary = $"{Mask} \u00B7 {weight}";
        report.Add("Weight", weight);
    }
}
