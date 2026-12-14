namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>One joint an impulse travels through: how much of it the joint takes and how late.</summary>
public sealed class CharacterImpulseJoint
{
    public string Joint { get; set; } = "";

    public float Weight { get; set; } = 1;

    /// <summary>The seconds after the impulse starts that the joint takes it.</summary>
    public float Delay { get; set; }
}
