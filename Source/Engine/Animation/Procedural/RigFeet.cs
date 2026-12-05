namespace FlickerVoid.Engine.Animation.Procedural;

/// <summary>The feet found on a skeleton: each leg's limb, the pelvis that lowers, and what the feet do.</summary>
public sealed record RigFeet(RigLimb Left, RigLimb Right, int Pelvis, bool Lock, bool Align, bool LowersPelvis);
