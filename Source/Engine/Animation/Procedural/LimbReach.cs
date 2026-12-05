using System.Numerics;

using FlickerVoid.Engine.Animation.Characters;
using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Engine.Animation.Procedural;

/// <summary>Brings a rig's limb toward a target in the skeleton's space by its solver, bending as the limb bends now or at rest.</summary>
public static class LimbReach
{
    /// <summary>
    /// Moves the limb's end <paramref name="weight"/> of the way from where it is to <paramref name="position"/>, and turns it as far
    /// toward <paramref name="rotation"/> when <paramref name="turns"/>.
    /// </summary>
    public static void Reach(ModelPose pose, RigLimb limb, Vector3 position, Quaternion rotation, bool turns, float weight, ReadOnlySpan<JointTransform> modelRest)
    {
        Vector3 end = pose.GetPosition(limb.End);
        Vector3 goal = Vector3.Lerp(end, position, weight);
        if (limb.Solver == IkSolver.Chain)
        {
            LimbSolver.SolveChain(pose, limb.Joints, goal);
        }
        else
        {
            Vector3 bend = FindBend(pose, limb, modelRest);
            LimbSolver.SolveTwoBone(pose, limb.Upper, limb.Lower, limb.End, goal, bend);
        }

        if (!turns)
        {
            return;
        }

        Quaternion now = pose.GetRotation(limb.End);
        Quaternion turned = Quaternion.Slerp(now, rotation, weight);
        pose.SetRotation(limb.End, turned);
    }

    /// <summary>The limb's bend at rest, turned as its upper joint has turned from rest.</summary>
    public static Vector3 FindBend(ModelPose pose, RigLimb limb, ReadOnlySpan<JointTransform> modelRest)
    {
        Quaternion back = Quaternion.Conjugate(modelRest[limb.Upper].Rotation);
        Quaternion turned = pose.GetRotation(limb.Upper) * back;
        return Vector3.Transform(limb.Bend, turned);
    }
}
