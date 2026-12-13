using FlickerVoid.EngineLegacy.Animation.Poses;

namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>
/// From its level of detail on, keeps only the joints of its mask and holds the rest at rest, so the nodes before it decode no
/// more than those joints; nearer, it passes its pose through.
/// </summary>
public sealed class LodMaskNode : PoseNode
{
    private static readonly GraphPin[] InputPins = [GraphPin.Pose("Pose")];

    /// <summary>The name of the skeleton's mask.</summary>
    public string Mask { get; set; } = "";

    public int FromLod { get; set; } = 2;

    protected override IReadOnlyList<GraphPin> Pins => InputPins;

    protected internal override object? Compile(GraphCompileContext context) => context.FindMaskJoints(Mask);

    protected internal override void Evaluate(NodeContext context)
    {
        if (context.Lod < FromLod)
        {
            context.CopyToOutput(0);
            return;
        }

        PoseBuffer pose = context.Pose(0);
        float[] joints = context.Data<float[]>();
        PoseMath.BlendMasked(context.Body.RestPose, pose, 1, joints, context.Output);
    }

    protected internal override void Need(NeedContext context)
    {
        if (context.Lod < FromLod)
        {
            context.Pass(0);
            return;
        }

        float[] joints = context.Data<float[]>();
        context.PassInside(0, joints);
    }
}
