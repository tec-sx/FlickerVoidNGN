using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Playables;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>
/// A clip played from its start at a rate, which may be wired, looping as the clip does unless told otherwise; its time moves on
/// only in frames its pose is read.
/// </summary>
public sealed class ClipNode : PoseNode
{
    private const int RatePin = 0;

    /// <summary>The content path of the clip.</summary>
    [ContentFile(ClipFile.Extension, ".glb", ".gltf")]
    public string Clip { get; set; } = "";

    public float Rate { get; set; } = 1;

    public bool? Loop { get; set; }

    protected internal override int MemorySize => 1;

    protected override IReadOnlyList<GraphPin> Pins => [GraphPin.Value("Rate", Rate)];

    protected internal override object? Compile(GraphCompileContext context) => context.BindClip(Clip);

    protected internal override void Update(NodeContext context)
    {
        ClipBinding binding = context.Data<ClipBinding>();
        Span<float> memory = context.Memory;
        bool loop = Loop ?? binding.Clip.Loop;
        float rate = context.Value(RatePin);
        memory[0] = ClipTime.Step(binding.Clip, loop, memory[0], context.DeltaTime, rate, context.Instance.EventList, out _);
        ClipWarps.Open(binding.Clip, memory[0], rate, context.Instance.WarpList);
    }

    protected internal override void Evaluate(NodeContext context)
    {
        ClipBinding binding = context.Data<ClipBinding>();
        bool loop = Loop ?? binding.Clip.Loop;
        ClipSampler.Sample(binding, context.Memory[0], loop, context.Output, context.Need);
    }

    protected internal override void Report(NodeContext context, NodeReport report)
    {
        report.Summary = ReportText.Seconds(context.Memory[0]);
        report.Add("Time", report.Summary);
    }
}
