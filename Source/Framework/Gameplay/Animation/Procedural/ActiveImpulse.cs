using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>An impulse travelling through a character: which, the axis its joints tip about, how hard, and the seconds since it started.</summary>
internal sealed class ActiveImpulse
{
    public readonly RigImpulse Impulse;

    public readonly Vector3 Axis;

    public readonly float Strength;

    public float Time;

    public ActiveImpulse(RigImpulse impulse, Vector3 axis, float strength)
    {
        Impulse = impulse;
        Axis = axis;
        Strength = strength;
    }
}
