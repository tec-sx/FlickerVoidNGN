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

    /// <summary>The joint the solve turns first: the third from the end for two bones, the fourth for three, a chain's root.</summary>
    public int Upper
    {
        get
        {
            switch (Solver)
            {
                case IkSolver.TwoBone:
                    return Joints[Joints.Length - 3];
                case IkSolver.ThreeBone:
                    return Joints[Joints.Length - 4];
                default:
                    return Joints[0];
            }
        }
    }

    /// <summary>The joint a solve bends last: the second from the end, or the third for three bones, whose last bend is held.</summary>
    public int Lower
    {
        get
        {
            if (Solver == IkSolver.ThreeBone)
            {
                return Joints[Joints.Length - 3];
            }

            return Joints[Joints.Length - 2];
        }
    }
}
