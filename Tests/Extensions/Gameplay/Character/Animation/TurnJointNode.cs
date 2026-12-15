using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Graphs;

namespace Straylight.Framework.Gameplay.Animation.Tests.Procedural;

/// <summary>
/// A node that passes its pose on with one joint turned to a rotation in its parent, to pose a test's body: the Animation tests' own,
/// copied, as a node outside Animation overrides its members as protected where Animation's tests override them as protected internal.
/// </summary>
internal sealed class TurnJointNode : PoseNode
{
    public string Joint { get; set; } = "";

    public Quaternion Rotation { get; set; } = Quaternion.Identity;

    protected override IReadOnlyList<GraphPin> Pins => [GraphPin.Pose("Pose")];

    protected override object? Compile(GraphCompileContext context) => context.Skeleton.Find(Joint);

    protected override void Evaluate(NodeContext context)
    {
        context.CopyToOutput(0);
        int joint = context.Data<int>();
        context.Output.RotationX[joint] = Rotation.X;
        context.Output.RotationY[joint] = Rotation.Y;
        context.Output.RotationZ[joint] = Rotation.Z;
        context.Output.RotationW[joint] = Rotation.W;
    }
}
