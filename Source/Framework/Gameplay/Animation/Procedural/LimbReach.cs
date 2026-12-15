using System;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Characters;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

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

    /// <summary>How far the limb's upper joint must come down for its end to reach <paramref name="goal"/>; 0 when it reaches it already.</summary>
    public static float FindDrop(ModelPose pose, RigLimb limb, Vector3 goal)
    {
        float length = 0;
        int first = Array.IndexOf(limb.Joints, limb.Upper);
        for (int index = first + 1; index < limb.Joints.Length; index++)
        {
            Vector3 from = pose.GetPosition(limb.Joints[index - 1]);
            Vector3 to = pose.GetPosition(limb.Joints[index]);
            length += Vector3.Distance(from, to);
        }

        float reach = length * 0.999f;
        Vector3 upper = pose.GetPosition(limb.Upper);
        if (Vector3.Distance(upper, goal) <= reach)
        {
            return 0;
        }

        float aside = MathF.Sqrt(((goal.X - upper.X) * (goal.X - upper.X)) + ((goal.Z - upper.Z) * (goal.Z - upper.Z)));
        if (aside >= reach)
        {
            return 0;
        }

        float below = MathF.Sqrt((reach * reach) - (aside * aside));
        return MathF.Max(0, upper.Y - goal.Y - below);
    }

    /// <summary>Lowers the pelvis by <paramref name="drop"/> (a negative height), and further, by the weight, where a leg would not reach its goal.</summary>
    public static void LowerPelvis(ModelPose model, RigFeet feet, ReadOnlySpan<Vector3> goals, float drop, float weight)
    {
        Lower(model, feet.Pelvis, feet.Left, feet.Right, goals[0], goals[1], drop, weight);
    }

    /// <summary>
    /// Lowers the joint two legs hang from (a pelvis, or a four-legged character's chest) by <paramref name="drop"/> (a negative
    /// height), and further, by the weight, where a leg would not reach its goal.
    /// </summary>
    public static void Lower(ModelPose model, int joint, RigLimb left, RigLimb right, Vector3 leftGoal, Vector3 rightGoal, float drop, float weight)
    {
        Vector3 place = model.GetPosition(joint);
        if (drop != 0)
        {
            Vector3 lowered = place + (Vector3.UnitY * drop);
            model.SetPosition(joint, lowered);
        }

        float leftDrop = FindDrop(model, left, leftGoal);
        float rightDrop = FindDrop(model, right, rightGoal);
        float further = MathF.Max(leftDrop, rightDrop) * weight;
        if (further > 0)
        {
            Vector3 lowered = place + (Vector3.UnitY * (drop - further));
            model.SetPosition(joint, lowered);
        }
    }
}
