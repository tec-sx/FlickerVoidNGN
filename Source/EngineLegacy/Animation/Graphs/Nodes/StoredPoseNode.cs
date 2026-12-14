using FlickerVoid.EngineLegacy.Animation.Poses;

namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>
/// The pose game code kept under its name with <see cref="PoseGraphInstance.StorePose"/>, such as the last pose before a
/// ragdoll took over; the rest pose until one is kept.
/// </summary>
public sealed class StoredPoseNode : PoseNode
{
    public string Name { get; set; } = "";

    protected override IReadOnlyList<GraphPin> Pins => [];

    protected internal override object? Compile(GraphCompileContext context) => context.AddStoredPose(Name);

    protected internal override void Evaluate(NodeContext context)
    {
        int slot = context.Data<int>();
        PoseBuffer stored = context.Instance.GetStoredPose(slot);
        context.Output.CopyFrom(stored);
    }
}
