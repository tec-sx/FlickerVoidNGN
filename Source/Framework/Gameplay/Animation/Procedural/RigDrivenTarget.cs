using Straylight.Framework.Gameplay.Animation.Characters;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>An animation-driven target found on a skeleton: the joint the limb reaches and the joint or channel its weight is read from (-1 for none).</summary>
public sealed class RigDrivenTarget
{
    public readonly int Target;

    public readonly DrivenWeight WeightFrom;

    public readonly int WeightJoint;

    public readonly int WeightChannel;

    public RigDrivenTarget(int target, DrivenWeight weightFrom, int weightJoint, int weightChannel)
    {
        Target = target;
        WeightFrom = weightFrom;
        WeightJoint = weightJoint;
        WeightChannel = weightChannel;
    }
}
