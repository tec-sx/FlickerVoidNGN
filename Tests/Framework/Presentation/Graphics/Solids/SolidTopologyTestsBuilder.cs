using System.Numerics;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Framework.Graphics.Tests.Solids;

/// <summary>Builds the topology under test over a solid: a box, a bar of square rings or a prism.</summary>
public sealed class SolidTopologyTestsBuilder
{
    private Solid _solid = Solid.Box(Vector3.One);

    public Solid Solid
    {
        get
        {
            return _solid;
        }
    }

    public SolidTopologyTestsBuilder WithBox()
    {
        _solid = Solid.Box(Vector3.One);
        return this;
    }

    /// <summary>A bar along the up axis of rings of four points joined by quads, closed by a cap at each end.</summary>
    public SolidTopologyTestsBuilder WithBar(int rings)
    {
        int sides = 4;
        Vector3[] points = new Vector3[rings * sides];
        for (int ring = 0; ring < rings; ring++)
        {
            for (int side = 0; side < sides; side++)
            {
                float angle = MathF.Tau * side / sides;
                float x = MathF.Cos(angle);
                float z = -MathF.Sin(angle);
                points[GetPoint(ring, side)] = new Vector3(x, ring, z);
            }
        }

        List<int> corners = new List<int>();
        List<int> sizes = new List<int>();
        for (int ring = 0; ring + 1 < rings; ring++)
        {
            for (int side = 0; side < sides; side++)
            {
                int next = (side + 1) % sides;
                corners.Add(GetPoint(ring, side));
                corners.Add(GetPoint(ring, next));
                corners.Add(GetPoint(ring + 1, next));
                corners.Add(GetPoint(ring + 1, side));
                sizes.Add(4);
            }
        }

        for (int side = 0; side < sides; side++)
        {
            corners.Add(GetPoint(rings - 1, side));
        }

        sizes.Add(sides);
        for (int side = sides - 1; side >= 0; side--)
        {
            corners.Add(GetPoint(0, side));
        }

        sizes.Add(sides);
        int[] cornerArray = corners.ToArray();
        int[] sizeArray = sizes.ToArray();
        _solid = Solid.Create(points, cornerArray, sizeArray);
        return this;
    }

    /// <summary>A unit box with its top face (the fourth of <see cref="Solid.Box"/>'s, up the Y axis) left out.</summary>
    public SolidTopologyTestsBuilder WithOpenBox()
    {
        Solid box = Solid.Box(Vector3.One);
        List<int> corners = new List<int>();
        List<int> sizes = new List<int>();
        for (int face = 0; face < box.FaceCount; face++)
        {
            if (face == TopFace)
            {
                continue;
            }

            ReadOnlySpan<int> points = box.GetFace(face);
            for (int corner = 0; corner < points.Length; corner++)
            {
                corners.Add(points[corner]);
            }

            sizes.Add(points.Length);
        }

        int[] cornerArray = corners.ToArray();
        int[] sizeArray = sizes.ToArray();
        _solid = Solid.CreateOpen(box.Points, cornerArray, sizeArray);
        return this;
    }

    /// <summary>The top face of <see cref="Solid.Box"/>.</summary>
    public const int TopFace = 2;

    public SolidTopologyTestsBuilder WithPrism(int sides)
    {
        _solid = Solid.Cylinder(1, 1, sides);
        return this;
    }

    public SolidTopology Build()
    {
        return new SolidTopology(_solid);
    }

    public static int GetPoint(int ring, int side)
    {
        return (ring * 4) + side;
    }
}
