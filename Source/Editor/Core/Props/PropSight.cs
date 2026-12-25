using System;
using System.Numerics;

using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props.Files;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Editor.Core.Props;

/// <summary>Finds the part of a prop under the mouse, and the edge of another part that what is drawn or moved comes near to.</summary>
public static class PropSight
{
    // A small thing is made in millimetres, a larger one in half centimetres.
    private const float SmallSize = 0.3f;
    private const float SmallStep = 0.001f;
    private const float Step = 0.005f;

    /// <summary>The nearest part the ray meets, how far off and which way it faces there; -1 for none.</summary>
    public static int FindPart(PropFile file, in Ray ray, out float distance, out Vector3 normal)
    {
        int found = -1;
        distance = float.MaxValue;
        normal = Vector3.UnitY;
        for (int i = 0; i < file.Parts.Length; i++)
        {
            Matrix4x4 back;
            Matrix4x4.Invert(file.Parts[i].Place, out back);
            Ray local = ray.Transform(in back);
            Vector3 faces;
            float far = Meet(file.Parts[i].Shape, in local, out faces);
            if (far < distance)
            {
                distance = far;
                found = i;
                normal = Vector3.TransformNormal(faces, file.Parts[i].Place);
            }
        }

        return found;
    }

    /// <summary>
    /// The value on an axis brought to the nearest side or middle of the parts that is within reach, or else to a round number; parts on
    /// the one left out don't count.
    /// </summary>
    public static float Snap(PropFile file, int without, Vector3 axis, float value, float reach)
    {
        Bounds whole = PropCarpenter.GetBox(file);
        float step = Step;
        Vector3 size = whole.Extents * 2;
        if (size.X < SmallSize && size.Y < SmallSize && size.Z < SmallSize)
        {
            step = SmallStep;
        }

        float nearest = MathF.Round(value / step) * step;
        nearest = MathF.Round(nearest, 4);
        float least = reach;
        if (file.Parts.Length > 0)
        {
            Take(whole.Center, axis, value, ref least, ref nearest);
        }

        for (int i = 0; i < file.Parts.Length; i++)
        {
            if (without >= 0 && PropCarpenter.IsOn(file, i, without))
            {
                continue;
            }

            Bounds box = PropCarpenter.GetBox(file, i);
            Take(box.Min, axis, value, ref least, ref nearest);
            Take(box.Max, axis, value, ref least, ref nearest);
        }

        return nearest;
    }

    private static void Take(Vector3 place, Vector3 axis, float value, ref float least, ref float nearest)
    {
        float side = Vector3.Dot(place, axis);
        float far = MathF.Abs(side - value);
        if (far < least)
        {
            least = far;
            nearest = side;
        }
    }

    private static float Meet(Solid shape, in Ray ray, out Vector3 normal)
    {
        float nearest = float.MaxValue;
        normal = Vector3.UnitY;
        ReadOnlySpan<Vector3> points = shape.Points;
        for (int face = 0; face < shape.FaceCount; face++)
        {
            ReadOnlySpan<int> around = shape.GetFace(face);
            for (int i = 1; i < around.Length - 1; i++)
            {
                float distance;
                bool isMet = ray.IntersectTriangle(points[around[0]], points[around[i]], points[around[i + 1]], out distance);
                if (isMet && distance < nearest)
                {
                    nearest = distance;
                    normal = shape.GetNormal(face);
                }
            }
        }

        return nearest;
    }
}
