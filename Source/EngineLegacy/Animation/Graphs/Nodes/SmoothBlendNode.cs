using FlickerVoid.EngineLegacy.Animation.Poses;

namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>
/// Eases from pose A to pose B over its blend time while On is above a half, and back while it isn't, reading only the poses it
/// shows; it starts at whichever On says.
/// </summary>
public sealed class SmoothBlendNode : PoseNode
{
    private const int A = 0;
    private const int B = 1;
    private const int On = 2;

    /// <summary>The seconds a blend from one pose to the other takes.</summary>
    public float BlendTime { get; set; } = 0.2f;

    protected internal override int MemorySize => 2;

    protected override IReadOnlyList<GraphPin> Pins => [GraphPin.Pose("A"), GraphPin.Pose("B"), GraphPin.Value("On")];

    protected internal override void Update(NodeContext context)
    {
        Span<float> memory = context.Memory;
        float on = context.Value(On);
        float target = on > 0.5f ? 1 : 0;
        if (memory[1] < 0.5f || BlendTime <= 0)
        {
            memory[0] = target;
            memory[1] = 1;
        }
        else
        {
            float step = context.DeltaTime / BlendTime;
            float current = memory[0];
            float low = MathF.Min(current, target);
            float high = MathF.Max(current, target);
            float moved = current + (target > current ? step : -step);
            memory[0] = Math.Clamp(moved, low, high);
        }

        float weight = Ease.InOut(memory[0]);
        if (weight < 1)
        {
            context.Read(A);
        }

        if (weight > 0)
        {
            context.Read(B);
        }
    }

    protected internal override void Evaluate(NodeContext context)
    {
        float weight = Ease.InOut(context.Memory[0]);
        if (weight <= 0)
        {
            context.CopyToOutput(A);
            return;
        }

        if (weight >= 1)
        {
            context.CopyToOutput(B);
            return;
        }

        PoseBuffer from = context.Pose(A);
        PoseBuffer to = context.Pose(B);
        PoseMath.Blend(from, to, weight, context.Output);
    }

    protected internal override void Report(NodeContext context, NodeReport report)
    {
        report.Summary = ReportText.Amount(Ease.InOut(context.Memory[0]));
    }
}
