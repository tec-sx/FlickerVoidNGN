using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Poses;
using FlickerVoid.EngineLegacy.Animation.Procedural;

namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>
/// Brings one of the character's limbs to a target: the game's target of that name when it names one this frame, else the limb's
/// animation-driven target, a joint keyed in the clips with its own weight; the end turns with the target when it has a rotation.
/// </summary>
public sealed class LimbIkNode : ProceduralNode
{
    /// <summary>The limb's name in the character file, such as <c>Arm.Left</c>.</summary>
    public string Limb { get; set; } = "";

    /// <summary>The name of the game's target the limb reaches; empty takes the limb's name.</summary>
    public string Target { get; set; } = "";

    protected override void Modify(NodeContext context, CharacterRig rig, ModelPose model, float weight)
    {
        if (!rig.Limbs.TryGetValue(Limb, out RigLimb? limb))
        {
            return;
        }

        string name = Target.Length == 0 ? Limb : Target;
        if (!FindTarget(context.Inputs, rig, model, name, out RigTarget target))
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

    private bool FindTarget(ProceduralInputs inputs, CharacterRig rig, ModelPose model, string name, out RigTarget target)
    {
        if (inputs.TryGetTarget(name, out target))
        {
            return true;
        }

        if (!rig.Driven.TryGetValue(Limb, out RigDrivenTarget? driven))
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

    protected internal override void Report(NodeContext context, NodeReport report)
    {
        base.Report(context, report);
        report.Add("Limb", Limb);
        if (Changed(context))
        {
            report.Summary = Limb;
        }
    }
}
