using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Meshes;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Tests.Meshes;

public sealed class MeshWeldTests
{
    private readonly SolidMesh _box = MeshTestsBuilder.Box();

    [Fact]
    public void WeldingTheTopCornersTogetherMakesAPyramid()
    {
        HashSet<int> top = GetTopPoints(_box);

        MeshResult? result = MeshWeld.Points(_box, top, 2);

        result.Should().NotBeNull();
        result!.Solid.Points.Count.Should().Be(5);
        result.Solid.Faces.Count.Should().Be(5, "the top face is gone and each side is a triangle");
        result.Points.Count.Should().Be(1, "the welded point is selected");
    }

    [Fact]
    public void PointsFartherApartThanTheDistanceStay()
    {
        HashSet<int> top = GetTopPoints(_box);

        MeshResult? result = MeshWeld.Points(_box, top, 0.5f);

        result.Should().BeNull("no two top corners are within half a metre");
    }

    [Fact]
    public void ALoopCutCloseToTheEdgeWeldsOntoThePointsThereAndTheBoxIsBack()
    {
        MeshResult? cut = MeshLoopCut.Cut(_box, SolidEdge.Of(0, 1), 1, 0.96f);

        MeshResult? result = MeshWeld.NewPointsToNearest(cut!, _box.Points.Count, 0.05f);

        result.Should().NotBeNull();
        result!.Solid.Points.Count.Should().Be(8);
        result.Solid.Faces.Count.Should().Be(6, "the thin strip the cut made is gone");
    }

    [Fact]
    public void ALoopCutFarFromThePointsKeepsAllItsPoints()
    {
        MeshResult? cut = MeshLoopCut.Cut(_box, SolidEdge.Of(0, 1), 1, 0);

        MeshResult? result = MeshWeld.NewPointsToNearest(cut!, _box.Points.Count, 0.05f);

        result.Should().BeSameAs(cut, "nothing is near enough to weld");
    }

    private static HashSet<int> GetTopPoints(SolidMesh solid)
    {
        float top = float.MinValue;
        for (int index = 0; index < solid.Points.Count; index++)
        {
            top = MathF.Max(top, solid.Points[index].Y);
        }

        HashSet<int> points = new HashSet<int>();
        for (int index = 0; index < solid.Points.Count; index++)
        {
            Vector3 point = solid.Points[index];
            if (point.Y > top - 0.001f)
            {
                points.Add(index);
            }
        }

        return points;
    }
}
