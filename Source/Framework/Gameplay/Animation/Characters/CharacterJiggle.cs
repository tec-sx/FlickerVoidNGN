using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>A simulated joint chain: its joints, how it moves, how stiff and damped, its rate and the proxies it collides with.</summary>
public sealed class CharacterJiggle : IAnimationData
{
    public List<string> Joints = new List<string>();

    public JiggleKind Kind;

    /// <summary>The cone's or the hinge's half angle, in degrees.</summary>
    public float ConeAngle = 45;

    public float Damping = 2;

    public float Stiffness = 50;

    /// <summary>The pendulum's length in metres; zero takes each joint's own bone length.</summary>
    public float Length;

    /// <summary>How many times a second the chain is simulated.</summary>
    public float Rate = 60;

    /// <summary>The proxy parts the chain collides with.</summary>
    public List<string> Collides = new List<string>();

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Joints = reader.ReadStringList(data, "joints", Joints);
        Kind = reader.ReadEnum(data, "kind", Kind);
        ConeAngle = reader.ReadFloat(data, "coneAngle", ConeAngle);
        Damping = reader.ReadFloat(data, "damping", Damping);
        Stiffness = reader.ReadFloat(data, "stiffness", Stiffness);
        Length = reader.ReadFloat(data, "length", Length);
        Rate = reader.ReadFloat(data, "rate", Rate);
        Collides = reader.ReadStringList(data, "collides", Collides);
    }
}
