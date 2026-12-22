using System.Numerics;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Framework.Graphics.Tests.Solids;

public sealed class SolidTests
{
    private const float Precision = 1e-4f;

    private static readonly Vector3[] CubePoints = new Vector3[]
    {
        new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(0, 1, 0),
        new Vector3(0, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1),
    };

    /// <summary>A unit cube's faces, each counter-clockwise seen from outside.</summary>
    private static readonly int[] CubeCorners = new int[]
    {
        0, 3, 2, 1,
        4, 5, 6, 7,
        0, 4, 7, 3,
        1, 2, 6, 5,
        0, 1, 5, 4,
        3, 7, 6, 2,
    };

    private static readonly int[] CubeSizes = new int[] { 4, 4, 4, 4, 4, 4 };

    [Fact]
    public void AClosedSolidKeepsItsPointsAndFaces()
    {
        Solid cube = Solid.Create(CubePoints, CubeCorners, CubeSizes);

        cube.Points.ToArray().Should().Equal(CubePoints);
        cube.FaceCount.Should().Be(6);
        cube.GetFace(1).ToArray().Should().Equal(4, 5, 6, 7);
        cube.GetFaceStart(2).Should().Be(8);
    }

    [Fact]
    public void RefusesAnOpenSolidNamingTheOpenEdge()
    {
        int[] withoutTop = CubeCorners.AsSpan(0, 20).ToArray();
        int[] sizes = new int[] { 4, 4, 4, 4, 4 };

        Action create = delegate { Solid.Create(CubePoints, withoutTop, sizes); };

        create.Should().Throw<ArgumentException>().WithMessage("*open*edge from point*");
    }

    [Fact]
    public void AnOpenSolidIsMadeWhenAskedForAndSaysItIsOpen()
    {
        int[] withoutTop = CubeCorners.AsSpan(0, 20).ToArray();
        int[] sizes = new int[] { 4, 4, 4, 4, 4 };

        Solid open = Solid.CreateOpen(CubePoints, withoutTop, sizes);
        Solid closed = Solid.CreateOpen(CubePoints, CubeCorners, CubeSizes);
        Solid moved = open.Transform(Matrix4x4.CreateTranslation(1, 0, 0));

        open.IsClosed.Should().BeFalse();
        open.FaceCount.Should().Be(5);
        closed.IsClosed.Should().BeTrue();
        moved.IsClosed.Should().BeFalse();
    }

    [Fact]
    public void AnOpenSolidStillRefusesAFaceTurnedTheWrongWayAndNoFaces()
    {
        int[] corners = CubeCorners.AsSpan(0, 20).ToArray();
        corners[4] = 7;
        corners[5] = 6;
        corners[6] = 5;
        corners[7] = 4;
        int[] sizes = new int[] { 4, 4, 4, 4, 4 };
        int[] none = new int[0];
        Solid? solid;
        string problem;

        bool turned = Solid.TryCreateOpen(CubePoints, corners, sizes, out solid, out problem);
        bool empty = Solid.TryCreateOpen(CubePoints, none, none, out solid, out problem);

        turned.Should().BeFalse();
        empty.Should().BeFalse();
        problem.Should().Be("The solid has no faces.");
    }

    [Fact]
    public void RefusesAFaceTurnedTheWrongWay()
    {
        int[] corners = (int[])CubeCorners.Clone();
        corners[4] = 7;
        corners[5] = 6;
        corners[6] = 5;
        corners[7] = 4;

        Action create = delegate { Solid.Create(CubePoints, corners, CubeSizes); };

        create.Should().Throw<ArgumentException>().WithMessage("*wrong way*");
    }

    [Fact]
    public void RefusesFacesOfFewerThanThreePointsOrOfPointsItDoesNotHave()
    {
        int[] tooSmallCorners = new int[CubeCorners.Length + 2];
        CubeCorners.CopyTo(tooSmallCorners, 0);
        int[] tooSmallSizes = new int[] { 4, 4, 4, 4, 4, 4, 2 };
        int[] missingPoint = (int[])CubeCorners.Clone();
        missingPoint[23] = 8;

        Action small = delegate { Solid.Create(CubePoints, tooSmallCorners, tooSmallSizes); };
        Action missing = delegate { Solid.Create(CubePoints, missingPoint, CubeSizes); };

        small.Should().Throw<ArgumentException>().WithMessage("*face 6*three points*");
        missing.Should().Throw<ArgumentException>().WithMessage("*face 5*point 8*");
    }

    [Fact]
    public void ABoxStandsOnItsOriginCentredAcrossAndIsClosed()
    {
        Solid box = Solid.Box(new Vector3(2, 1, 3));

        box.PointCount.Should().Be(8);
        box.FaceCount.Should().Be(6);
        box.GetBounds().Min.Should().Be(new Vector3(-1, 0, -1.5f));
        box.GetBounds().Max.Should().Be(new Vector3(1, 1, 1.5f));
    }

    [Fact]
    public void AWedgeStandsOnItsOriginAndSlopesDownToTheFront()
    {
        Solid wedge = Solid.Wedge(new Vector3(2, 1, 3));

        wedge.PointCount.Should().Be(6);
        wedge.FaceCount.Should().Be(5);
        wedge.GetBounds().Min.Should().Be(new Vector3(-1, 0, -1.5f));
        wedge.GetBounds().Max.Should().Be(new Vector3(1, 1, 1.5f));
        Vector3 slope = wedge.GetNormal(2);
        slope.Y.Should().BeGreaterThan(0);
        slope.Z.Should().BeGreaterThan(0);
        slope.X.Should().BeApproximately(0, Precision);
    }

    [Fact]
    public void ACylinderStandsOnItsOriginWithFlatSides()
    {
        Solid cylinder = Solid.Cylinder(0.4f, 0.3f, 12);

        cylinder.PointCount.Should().Be(24);
        cylinder.FaceCount.Should().Be(14);
        for (int i = 0; i < cylinder.PointCount; i++)
        {
            Vector3 point = cylinder.GetPoint(i);
            Vector2 across = new Vector2(point.X, point.Z);
            across.Length().Should().BeApproximately(0.4f, Precision);
        }
    }

    [Fact]
    public void RefusesACylinderOfFewerThanThreeSides()
    {
        Action create = delegate { Solid.Cylinder(0.4f, 0.3f, 2); };

        create.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AFaceNormalPointsOut()
    {
        Solid box = Solid.Box(Vector3.One);

        box.GetNormal(0).Should().Be(Vector3.UnitX);
        box.GetNormal(2).Should().Be(Vector3.UnitY);
        box.GetNormal(5).Should().Be(-Vector3.UnitZ);
    }

    [Fact]
    public void AMirroredSolidStaysClosedAndFacesOutward()
    {
        Solid box = Solid.Box(new Vector3(2, 1, 3));
        Matrix4x4 mirror = Matrix4x4.CreateScale(-1, 1, 1);
        Matrix4x4 move = Matrix4x4.CreateTranslation(5, 0, 0);
        Matrix4x4 mirrorAndMove = mirror * move;

        Solid mirrored = box.Transform(in mirrorAndMove);

        mirrored.GetBounds().Min.Should().Be(new Vector3(4, 0, -1.5f));
        for (int face = 0; face < mirrored.FaceCount; face++)
        {
            Vector3 normal = mirrored.GetNormal(face);
            Vector3 point = mirrored.GetPoint(mirrored.GetFace(face)[0]);
            Vector3 fromMiddle = point - new Vector3(5, 0.5f, 0);
            Vector3.Dot(normal, fromMiddle).Should().BePositive();
        }
    }
}
