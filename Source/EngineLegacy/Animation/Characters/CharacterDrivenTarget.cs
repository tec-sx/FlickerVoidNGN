namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>An animation-driven IK target: a joint keyed in the clips that a limb's end must reach, and where its weight comes from.</summary>
public sealed class CharacterDrivenTarget
{
    /// <summary>The joint the limb's end reaches, rotation included.</summary>
    public string Target { get; set; } = "";

    public DrivenWeight WeightFrom { get; set; } = DrivenWeight.Joint;

    /// <summary>The joint or the curve the weight is read from.</summary>
    public string Weight { get; set; } = "";
}
