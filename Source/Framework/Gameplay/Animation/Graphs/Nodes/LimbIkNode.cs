using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Procedural;

namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>
/// Brings one of the actor's limbs to a target: the game's target of that name when it names one this frame, else the limb's
/// animation-driven target, a joint keyed in the clips with its own weight; the end turns with the target when it has a rotation.
/// </summary>
public sealed class LimbIkNode : ProceduralNode
{
    /// <summary>The limb's name in the actor file, such as <c>Arm.Left</c>.</summary>
    public string Limb = "";

    /// <summary>The name of the game's target the limb reaches; empty takes the limb's name.</summary>
    public string Target = "";

    protected override void Modify(NodeContext context, ActorRig rig, ModelPose model, float weight)
    {
        RigLimb? limb;
        if (!rig.Limbs.TryGetValue(Limb, out limb))
        {
            return;
        }

        string name = Target.Length == 0 ? Limb : Target;
        RigTarget target;
        if (!FindTarget(context.Inputs, rig, model, name, out target))
        {
            return;
        }

        float reach = weight * Math.Clamp(target.Weight, 0, 1);
        if (reach <= 0)
        {
            return;
        }

        LimbReach.Reach(model, limb, target.Position, target.Rotation, target.HasRotation, reach, context.Body.Skeleton.ModelRestPose);
    }

    private bool FindTarget(ProceduralInputs inputs, ActorRig rig, ModelPose model, string name, out RigTarget target)
    {
        if (inputs.TryGetTarget(name, out target))
        {
            return true;
        }

        RigDrivenTarget? driven;
        if (!rig.Driven.TryGetValue(Limb, out driven))
        {
            return false;
        }

        float weight = 0;
        PoseBuffer local = model.Local;
        if (driven.WeightFrom == DrivenWeight.Joint && driven.WeightJoint >= 0)
        {
            weight = local.TranslationX[driven.WeightJoint];
        }
        else if (driven.WeightFrom == DrivenWeight.Curve && driven.WeightChannel >= 0)
        {
            weight = local.Channels[driven.WeightChannel];
        }

        Vector3 position = model.GetPosition(driven.Target);
        Quaternion rotation = model.GetRotation(driven.Target);
        target = new RigTarget(position, rotation, true, Math.Clamp(weight, 0, 1));
        return true;
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        base.ReadFields(data, reader);
        Limb = reader.ReadString(data, "limb", Limb);
        Target = reader.ReadString(data, "target", Target);
    }
}
