using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EngineLegacy.Animation.Procedural;

/// <summary>
/// A limb found on a skeleton: its joints from the root to the end, how it is solved, and the way its middle bends at rest, in the
/// skeleton's space, for when it is straight.
/// </summary>
public sealed record RigLimb(string Name, int[] Joints, IkSolver Solver, Vector3 Bend)
{
    public int Root => Joints[0];

    public int End => Joints[^1];

    /// <summary>The joint a two-bone or three-bone solve turns first: the third from the end, or the fourth for three bones.</summary>
    public int Upper => Solver == IkSolver.ThreeBone ? Joints[^4] : Joints[^3];

    /// <summary>The joint a two-bone or three-bone solve bends: the second from the end, or the third for three bones, whose last bend is held.</summary>
    public int Lower => Solver == IkSolver.ThreeBone ? Joints[^3] : Joints[^2];
}
