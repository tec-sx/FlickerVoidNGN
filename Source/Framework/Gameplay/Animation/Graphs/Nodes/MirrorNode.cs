using System.Collections.Generic;
using Straylight.Framework.Gameplay.Animation.Poses;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>The mirror image of its pose across the skeleton's mirror plane, each joint taking its counterpart's motion.</summary>
public sealed class MirrorNode : PoseNode
{
    private static readonly GraphPin[] InputPins = new GraphPin[] { GraphPin.Pose("Pose") };

    protected internal override bool CanWriteInPlace
    {
        get
        {
            return false;
        }
    }

    protected override IReadOnlyList<GraphPin> Pins => InputPins;

    protected internal override object? Compile(GraphCompileContext context)
    {
        return context.Mirror;
    }

    protected internal override void Evaluate(NodeContext context)
    {
        PoseMirror mirror = context.Data<PoseMirror>();
        PoseBuffer pose = context.Pose(0);
        mirror.Mirror(pose, context.Output);
    }

    protected internal override void Need(NeedContext context)
    {
        PoseMirror mirror = context.Data<PoseMirror>();
        context.PassMapped(0, mirror.Counterparts);
    }
}
