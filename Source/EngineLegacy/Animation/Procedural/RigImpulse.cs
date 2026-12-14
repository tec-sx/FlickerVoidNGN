namespace FlickerVoid.EngineLegacy.Animation.Procedural;

/// <summary>An impulse found on a skeleton: the joints it travels through, each one's share and delay in seconds.</summary>
public sealed record RigImpulse(string Name, int[] Joints, float[] Weights, float[] Delays);
