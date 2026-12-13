namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>The character's IK: its limbs, the animation-driven targets, the look and the feet.</summary>
public sealed class CharacterIk
{
    /// <summary>The IK handles by name, such as <c>Arm.Left</c>; everything else names a limb.</summary>
    public Dictionary<string, CharacterLimb> Limbs { get; set; } = [];

    /// <summary>The animation-driven targets, by the limb they drive.</summary>
    public Dictionary<string, CharacterDrivenTarget> AnimationDriven { get; set; } = [];

    public CharacterLook Look { get; set; } = new();

    public CharacterFeet Feet { get; set; } = new();
}
