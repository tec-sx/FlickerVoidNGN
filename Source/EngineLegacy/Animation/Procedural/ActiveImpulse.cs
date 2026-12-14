using System.Numerics;

namespace FlickerVoid.EngineLegacy.Animation.Procedural;

/// <summary>An impulse travelling through a character: which, the axis its joints tip about, how hard, and the seconds since it started.</summary>
internal sealed class ActiveImpulse(RigImpulse impulse, Vector3 axis, float strength)
{
    public RigImpulse Impulse { get; } = impulse;

    public Vector3 Axis { get; } = axis;

    public float Strength { get; } = strength;

    public float Time { get; set; }
}
