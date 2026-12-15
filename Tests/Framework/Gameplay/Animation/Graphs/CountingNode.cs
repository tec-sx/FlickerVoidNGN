using System.Collections.Generic;

using Straylight.Framework.Gameplay.Animation.Graphs;

namespace Straylight.Framework.Gameplay.Animation.Tests.Graphs;

/// <summary>A node without inputs that gives the rest pose and counts how often it is evaluated.</summary>
internal sealed class CountingNode : PoseNode
{
    public int Evaluations { get; private set; }

    protected override IReadOnlyList<GraphPin> Pins => [];

    protected internal override void Evaluate(NodeContext context)
    {
        Evaluations++;
        context.Output.CopyFrom(context.Body.RestPose);
    }
}
