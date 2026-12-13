namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>A kick that travels through joints in turn, such as a hit or a flinch.</summary>
public sealed class CharacterImpulse
{
    public List<CharacterImpulseJoint> Joints { get; set; } = [];
}
