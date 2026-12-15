using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>An impulse the game started this frame: the character file's impulse by name, the way it pushes in skeleton space, and how hard.</summary>
public readonly struct StartedImpulse
{
    public readonly string Name;

    public readonly Vector3 Direction;

    public readonly float Strength;

    public StartedImpulse(string name, Vector3 direction, float strength)
    {
        Name = name;
        Direction = direction;
        Strength = strength;
    }
}
