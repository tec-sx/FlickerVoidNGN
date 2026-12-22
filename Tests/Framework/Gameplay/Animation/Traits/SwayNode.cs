using System.Numerics;
using Straylight.Framework.Animation.Graphs;
using Straylight.Framework.Animation.Graphs.Nodes;
using Straylight.Framework.Animation.Procedural;
using Straylight.Framework.Animation.Traits;

namespace Straylight.Framework.Animation.Tests.Traits;

/// <summary>The sway trait's node: turns the rig's joint about X by its amount, and tells the animator's state what it saw.</summary>
internal sealed class SwayNode : ProceduralNode
{
    private readonly SwayTrait _trait;

    public SwayNode(SwayTrait trait)
    {
        _trait = trait;
    }

    protected internal override ActorTrait? NeededTrait => _trait;

    protected override void Modify(NodeContext context, ActorRig rig, ModelPose model, float weight)
    {
        if (rig.GetTrait(_trait.Slot) is not SwayRig sway || context.Inputs.GetTrait(_trait.Slot) is not SwayState state)
        {
            return;
        }

        state.Posed++;
        state.Seen = state.Prepares;
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, sway.Amount * weight);
        model.Rotate(sway.Joint, turn);
    }
}
