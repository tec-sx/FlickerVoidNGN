using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>One joint an impulse travels through: how much of it the joint takes and how late.</summary>
public sealed class CharacterImpulseJoint : IAnimationData
{
    public string Joint = "";

    public float Weight = 1;

    /// <summary>The seconds after the impulse starts that the joint takes it.</summary>
    public float Delay;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Joint = reader.ReadString(data, "joint", Joint);
        Weight = reader.ReadFloat(data, "weight", Weight);
        Delay = reader.ReadFloat(data, "delay", Delay);
    }
}
