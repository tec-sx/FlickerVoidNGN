using System.Numerics;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Framework.Graphics.Tests.Solids;

/// <summary>Solids whose faces are not all convex.</summary>
public static class SolidTrianglesTestsBuilder
{
    /// <summary>
    /// An L of a 2 m square less a 1 m one, 1 m high, standing on the ground: its outline goes round counter-clockwise seen from above
    /// (from +X towards -Z), its sides are quads.
    /// </summary>
    public static Solid MakeEll()
    {
        Vector3[] outline = new Vector3[]
        {
            new Vector3(0, 0, 0), new Vector3(2, 0, 0), new Vector3(2, 0, -1),
            new Vector3(1, 0, -1), new Vector3(1, 0, -2), new Vector3(0, 0, -2),
        };
        int sides = outline.Length;
        Vector3[] points = new Vector3[sides * 2];
        for (int i = 0; i < sides; i++)
        {
            points[i] = outline[i];
            points[sides + i] = outline[i] + Vector3.UnitY;
        }

        int[] corners = new int[sides * 4 + sides * 2];
        int[] sizes = new int[sides + 2];
        int at = 0;
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            corners[at] = i;
            corners[at + 1] = next;
            corners[at + 2] = sides + next;
            corners[at + 3] = sides + i;
            at += 4;
            sizes[i] = 4;
        }

        for (int i = 0; i < sides; i++)
        {
            corners[at] = sides + i;
            at++;
        }

        for (int i = sides - 1; i >= 0; i--)
        {
            corners[at] = i;
            at++;
        }

        sizes[sides] = sides;
        sizes[sides + 1] = sides;
        return Solid.Create(points, corners, sizes);
    }

    /// <summary>One open face whose outline is a figure of eight.</summary>
    public static Solid MakeCrossed(int count)
    {
        Vector3[] points = new Vector3[count];
        int[] corners = new int[count];
        for (int i = 0; i < count; i++)
        {
            float angle = (i + 0.5f) * 2 * MathF.PI / count;
            points[i] = new Vector3(MathF.Cos(angle) * 2, 0, MathF.Sin(angle * 2) + (0.2f * MathF.Cos(angle)));
            corners[i] = i;
        }

        int[] sizes = new int[] { count };
        return Solid.CreateOpen(points, corners, sizes);
    }
}
