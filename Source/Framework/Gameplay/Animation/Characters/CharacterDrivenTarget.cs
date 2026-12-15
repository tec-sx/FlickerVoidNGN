using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>An animation-driven IK target: a joint keyed in the clips that a limb's end must reach, and where its weight comes from.</summary>
public sealed class CharacterDrivenTarget : IAnimationData
{
    /// <summary>The joint the limb's end reaches, rotation included.</summary>
    public string Target = "";

    public DrivenWeight WeightFrom = DrivenWeight.Joint;

    /// <summary>The joint or the curve the weight is read from.</summary>
    public string Weight = "";

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Target = reader.ReadString(data, "target", Target);
        WeightFrom = reader.ReadEnum(data, "weightFrom", WeightFrom);
        Weight = reader.ReadString(data, "weight", Weight);
    }
}
