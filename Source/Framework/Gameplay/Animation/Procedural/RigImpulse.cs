namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>An impulse found on a skeleton: the joints it travels through, each one's share and delay in seconds.</summary>
public sealed class RigImpulse
{
    public readonly string Name;

    public readonly int[] Joints;

    public readonly float[] Weights;

    public readonly float[] Delays;

    public RigImpulse(string name, int[] joints, float[] weights, float[] delays)
    {
        Name = name;
        Joints = joints;
        Weights = weights;
        Delays = delays;
    }
}
