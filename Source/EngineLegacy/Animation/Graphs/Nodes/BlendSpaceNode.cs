using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>
/// A blend space played from its start at a rate, which may be wired, looping as its clips do unless told otherwise; it takes a
/// value pin per axis of the blend space, named after the axis, and its phase moves on only in frames its pose is read.
/// </summary>
public sealed class BlendSpaceNode : PoseNode
{
    private const int RatePin = 0;

    /// <summary>The content path of the blend space.</summary>
    [ContentFile(BlendSpaceFile.Extension)]
    public string BlendSpace { get; set; } = "";

    public float Rate { get; set; } = 1;

    public bool? Loop { get; set; }

    protected internal override int MemorySize => 1;

    protected override IReadOnlyList<GraphPin> Pins => [GraphPin.Value("Rate", Rate)];

    /// <summary>The rate's pin, then a pin per axis of the blend space, named after it.</summary>
    public override IReadOnlyList<GraphPin> GetInputs(IAnimationAssets assets)
    {
        BlendSpaces.BlendSpace space = assets.FindBlendSpace(BlendSpace)
            ?? throw new InvalidDataException($"The pose graph's node {Id} plays {BlendSpace}, which can't be found.");
        List<GraphPin> pins = [.. Pins];
        foreach (BlendSpaceAxis axis in space.Axes)
        {
            pins.Add(GraphPin.Value(axis.Name, 0));
        }

        return pins;
    }

    protected internal override object? Compile(GraphCompileContext context) => context.BindBlendSpace(BlendSpace);

    protected internal override void Update(NodeContext context)
    {
        BlendSpaceBinding binding = context.Data<BlendSpaceBinding>();
        Span<float> point = stackalloc float[BlendSpaces.BlendSpace.MostAxes];
        ReadPoint(context, binding, point);
        Span<float> memory = context.Memory;
        bool loop = Loop ?? binding.Space.Loop;
        float rate = context.Value(RatePin);
        memory[0] = binding.Step(point, memory[0], context.DeltaTime, rate, loop, context.Instance.EventList, out _, out _);
    }

    protected internal override void Evaluate(NodeContext context)
    {
        BlendSpaceBinding binding = context.Data<BlendSpaceBinding>();
        Span<float> point = stackalloc float[BlendSpaces.BlendSpace.MostAxes];
        ReadPoint(context, binding, point);
        binding.Sample(point, context.Memory[0], context.Output, context.Scratch, context.Need);
    }

    private static void ReadPoint(NodeContext context, BlendSpaceBinding binding, Span<float> point)
    {
        int axes = binding.Space.Axes.Count;
        for (int axis = 0; axis < axes; axis++)
        {
            point[axis] = context.Value(RatePin + 1 + axis);
        }
    }

    protected internal override void Report(NodeContext context, NodeReport report)
    {
        report.Summary = ReportText.Seconds(context.Memory[0]);
        report.Add("Time", report.Summary);
    }
}
