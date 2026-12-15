using System;
using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>
/// Brings a limb's end to a target in the skeleton's space by turning its joints: two joints exactly by the triangle they make with
/// the target (Daniel Holden's simple two joint IK), three by holding the last bend as it is, and longer chains by FABRIK.
/// </summary>
public static class LimbSolver
{
    private const float Epsilon = 1e-5f;

    /// <summary>
    /// Turns <paramref name="root"/> and <paramref name="middle"/> so <paramref name="end"/> lands on <paramref name="target"/>,
    /// or as near as the limb reaches, bending in the plane it bends in now, else with the middle toward <paramref name="bend"/>.
    /// </summary>
    public static void SolveTwoBone(ModelPose pose, int root, int middle, int end, Vector3 target, Vector3 bend)
    {
        Vector3 a = pose.GetPosition(root);
        Vector3 b = pose.GetPosition(middle);
        Vector3 c = pose.GetPosition(end);
        float lab = Vector3.Distance(a, b);
        float lcb = Vector3.Distance(c, b);
        if (lab < Epsilon || lcb < Epsilon)
        {
            return;
        }

        float reach = lab + lcb;
        float lat = Math.Clamp(Vector3.Distance(target, a), Math.Abs(lab - lcb) + Epsilon, reach - (reach * 1e-4f));
        float acAb0 = Angle(c - a, b - a);
        float baBc0 = Angle(a - b, c - b);
        float acAb1 = Acos(((lcb * lcb) - (lab * lab) - (lat * lat)) / (-2 * lab * lat));
        float baBc1 = Acos(((lat * lat) - (lab * lab) - (lcb * lcb)) / (-2 * lab * lcb));
        Vector3 axis = FindBendAxis(c - a, b - a, bend);
        Quaternion opening = Quaternion.CreateFromAxisAngle(axis, acAb1 - acAb0);
        Quaternion bending = Quaternion.CreateFromAxisAngle(axis, baBc1 - baBc0);
        pose.Rotate(root, opening);
        pose.Rotate(middle, bending);
        Vector3 reached = pose.GetPosition(end) - a;
        Vector3 wanted = target - a;
        Quaternion aiming = FromTo(reached, wanted);
        pose.Rotate(root, aiming);
    }

    /// <summary>
    /// Brings the end of a chain of joints, each the child of the one before, to <paramref name="target"/> with FABRIK, then turns
    /// each joint to point at the next; the first joint stays where it is.
    /// </summary>
    public static void SolveChain(ModelPose pose, ReadOnlySpan<int> chain, Vector3 target, int iterations = 10, float tolerance = 1e-3f)
    {
        int count = chain.Length;
        if (count < 2)
        {
            return;
        }

        Span<Vector3> points = count <= 32 ? stackalloc Vector3[count] : new Vector3[count];
        Span<float> lengths = count <= 32 ? stackalloc float[count] : new float[count];
        float total = 0;
        for (int index = 0; index < count; index++)
        {
            points[index] = pose.GetPosition(chain[index]);
            if (index > 0)
            {
                lengths[index] = Vector3.Distance(points[index], points[index - 1]);
                total += lengths[index];
            }
        }

        Vector3 start = points[0];
        if (Vector3.Distance(start, target) >= total)
        {
            Vector3 toward = SafeNormalize(target - start, Vector3.UnitY);
            for (int index = 1; index < count; index++)
            {
                points[index] = points[index - 1] + (toward * lengths[index]);
            }
        }
        else
        {
            for (int iteration = 0; iteration < iterations; iteration++)
            {
                points[count - 1] = target;
                for (int index = count - 2; index >= 0; index--)
                {
                    Vector3 direction = SafeNormalize(points[index] - points[index + 1], Vector3.UnitY);
                    points[index] = points[index + 1] + (direction * lengths[index + 1]);
                }

                points[0] = start;
                for (int index = 1; index < count; index++)
                {
                    Vector3 direction = SafeNormalize(points[index] - points[index - 1], Vector3.UnitY);
                    points[index] = points[index - 1] + (direction * lengths[index]);
                }

                if (Vector3.Distance(points[count - 1], target) <= tolerance)
                {
                    break;
                }
            }
        }

        for (int index = 0; index < count - 1; index++)
        {
            Vector3 from = pose.GetPosition(chain[index + 1]) - pose.GetPosition(chain[index]);
            Vector3 to = points[index + 1] - pose.GetPosition(chain[index]);
            Quaternion turn = FromTo(from, to);
            pose.Rotate(chain[index], turn);
        }
    }

    /// <summary>The shortest turn from one direction to another; none when either has no length.</summary>
    public static Quaternion FromTo(Vector3 from, Vector3 to)
    {
        float lengths = MathF.Sqrt(from.LengthSquared() * to.LengthSquared());
        if (lengths < Epsilon)
        {
            return Quaternion.Identity;
        }

        float dot = Vector3.Dot(from, to);
        if (dot < -lengths * (1 - Epsilon))
        {
            Vector3 side = Vector3.Cross(Vector3.UnitX, from);
            if (side.LengthSquared() < Epsilon)
            {
                side = Vector3.Cross(Vector3.UnitY, from);
            }

            Vector3 axis = Vector3.Normalize(side);
            return Quaternion.CreateFromAxisAngle(axis, MathF.PI);
        }

        Vector3 cross = Vector3.Cross(from, to);
        Quaternion turn = new Quaternion(cross.X, cross.Y, cross.Z, lengths + dot);
        return Quaternion.Normalize(turn);
    }

    private static Vector3 FindBendAxis(Vector3 along, Vector3 upper, Vector3 bend)
    {
        Vector3 axis = Vector3.Cross(along, upper);
        if (axis.LengthSquared() > 1e-8f * along.LengthSquared() * upper.LengthSquared())
        {
            return Vector3.Normalize(axis);
        }

        Vector3 fallback = Vector3.Cross(along, bend);
        if (fallback.LengthSquared() < Epsilon)
        {
            fallback = Vector3.Cross(along, Vector3.UnitZ);
        }

        if (fallback.LengthSquared() < Epsilon)
        {
            fallback = Vector3.UnitX;
        }

        return Vector3.Normalize(fallback);
    }

    private static float Angle(Vector3 first, Vector3 second)
    {
        Vector3 one = SafeNormalize(first, Vector3.UnitY);
        Vector3 two = SafeNormalize(second, Vector3.UnitY);
        float dot = Vector3.Dot(one, two);
        return Acos(dot);
    }

    private static float Acos(float value)
    {
        return MathF.Acos(Math.Clamp(value, -1, 1));
    }

    private static Vector3 SafeNormalize(Vector3 value, Vector3 fallback)
    {
        float length = value.Length();
        if (length < Epsilon)
        {
            return fallback;
        }

        return value / length;
    }
}
