using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Characters;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>
/// A limb found on a skeleton: its joints from the root to the end, how it is solved, and the way its middle bends at rest, in the
/// skeleton's space, for when it is straight.
/// </summary>
public sealed class RigLimb
{
    public readonly string Name;

    public readonly int[] Joints;

    public readonly IkSolver Solver;

    public readonly Vector3 Bend;

    public RigLimb(string name, int[] joints, IkSolver solver, Vector3 bend)
    {
        Name = name;
        Joints = joints;
        Solver = solver;
        Bend = bend;
    }

    public int Root
    {
        get
        {
            return Joints[0];
        }
    }

    public int End
    {
        get
        {
            return Joints[Joints.Length - 1];
        }
    }

    /// <summary>The joint a two-bone or three-bone solve turns first: the third from the end, or the fourth for three bones.</summary>
    public int Upper
    {
        get
        {
            return Solver == IkSolver.ThreeBone ? Joints[Joints.Length - 4] : Joints[Joints.Length - 3];
        }
    }

    /// <summary>The joint a two-bone or three-bone solve bends: the second from the end, or the third for three bones, whose last bend is held.</summary>
    public int Lower
    {
        get
        {
            return Solver == IkSolver.ThreeBone ? Joints[Joints.Length - 3] : Joints[Joints.Length - 2];
        }
    }
}
