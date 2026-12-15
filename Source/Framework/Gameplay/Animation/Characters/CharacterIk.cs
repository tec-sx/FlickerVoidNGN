using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>The character's IK: its limbs, the animation-driven targets, the look and the feet.</summary>
public sealed class CharacterIk : IAnimationData
{
    /// <summary>The IK handles by name, such as <c>Arm.Left</c>; everything else names a limb.</summary>
    public Dictionary<string, CharacterLimb> Limbs = new Dictionary<string, CharacterLimb>();

    /// <summary>The animation-driven targets, by the limb they drive.</summary>
    public Dictionary<string, CharacterDrivenTarget> AnimationDriven = new Dictionary<string, CharacterDrivenTarget>();

    public CharacterLook Look = new CharacterLook();

    public CharacterFeet Feet = new CharacterFeet();

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Limbs = reader.ReadObjectMap(data, "limbs", Limbs);
        AnimationDriven = reader.ReadObjectMap(data, "animationDriven", AnimationDriven);
        Look = reader.ReadObject(data, "look", Look);
        Feet = reader.ReadObject(data, "feet", Feet);
    }
}
