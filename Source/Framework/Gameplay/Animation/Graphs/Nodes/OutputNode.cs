using System.Collections.Generic;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>The end of a pose graph: the pose wired into it is the character's.</summary>
public sealed class OutputNode : PoseNode
{
    private static readonly GraphPin[] InputPins = new GraphPin[] { GraphPin.Pose("Pose") };

    protected override IReadOnlyList<GraphPin> Pins => InputPins;

    protected internal override void Evaluate(NodeContext context)
    {
        context.CopyToOutput(0);
    }
}
