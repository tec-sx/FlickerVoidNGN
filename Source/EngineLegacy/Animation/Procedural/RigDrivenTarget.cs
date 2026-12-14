using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EngineLegacy.Animation.Procedural;

/// <summary>An animation-driven target found on a skeleton: the joint the limb reaches and the joint or channel its weight is read from (-1 for none).</summary>
public sealed record RigDrivenTarget(int Target, DrivenWeight WeightFrom, int WeightJoint, int WeightChannel);
