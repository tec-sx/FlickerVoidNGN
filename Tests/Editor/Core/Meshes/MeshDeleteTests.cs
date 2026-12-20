using System.Collections.Generic;

using Straylight.Editor.Core.Meshes;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Tests.Meshes;

public sealed class MeshDeleteTests
{
    [Fact]
    public void FacesTakesTheFaceAndLeavesAHole()
    {
        SolidMesh box = MeshDeleteTestsBuilder.Box();
        MeshSelection selection = MeshDeleteTestsBuilder.SelectFaces(box, MeshDeleteTestsBuilder.Top);

        MeshResult? result = MeshDelete.Delete(box, MeshDeleteKind.Faces, selection.Points, selection.Edges, selection.Faces);

        result.Should().NotBeNull();
        result!.Solid.Faces.Should().HaveCount(5);
        result.Solid.Points.Should().HaveCount(8, "every corner of the top is on a side still");
        result.Solid.IsClosed.Should().BeFalse();
    }

    [Fact]
    public void FacesTakesThePointsLeftOnNoFaceButOnlyFacesKeepsThem()
    {
        SolidMesh box = MeshDeleteTestsBuilder.Box();
        MeshSelection selection = MeshDeleteTestsBuilder.SelectFaces(box, 0, 1, 2, 4, 5);

        MeshResult? faces = MeshDelete.Delete(box, MeshDeleteKind.Faces, selection.Points, selection.Edges, selection.Faces);
        MeshResult? only = MeshDelete.Delete(box, MeshDeleteKind.OnlyFaces, selection.Points, selection.Edges, selection.Faces);

        faces!.Solid.Faces.Should().HaveCount(1);
        faces.Solid.Points.Should().HaveCount(4);
        only!.Solid.Faces.Should().HaveCount(1);
        only.Solid.Points.Should().HaveCount(8);
    }

    [Fact]
    public void PointsTakesEveryFaceOnThePoint()
    {
        SolidMesh box = MeshDeleteTestsBuilder.Box();
        HashSet<int> corner = MeshDeleteTestsBuilder.Set(7);
        HashSet<SolidEdge> none = MeshDeleteTestsBuilder.Edges();
        HashSet<int> noFaces = MeshDeleteTestsBuilder.Set();

        MeshResult? result = MeshDelete.Delete(box, MeshDeleteKind.Points, corner, none, noFaces);

        result!.Solid.Faces.Should().HaveCount(3);
        result.Solid.Points.Should().HaveCount(7);
    }

    [Fact]
    public void EdgesTakesTheFacesOnTheEdgeAndKeepsEndsOtherFacesUse()
    {
        SolidMesh box = MeshDeleteTestsBuilder.Box();
        HashSet<int> ends = MeshDeleteTestsBuilder.Set(3, 7);
        SolidEdge edge = SolidEdge.Of(3, 7);
        HashSet<SolidEdge> edges = MeshDeleteTestsBuilder.Edges(edge);
        HashSet<int> noFaces = MeshDeleteTestsBuilder.Set();

        MeshResult? result = MeshDelete.Delete(box, MeshDeleteKind.Edges, ends, edges, noFaces);
        MeshResult? only = MeshDelete.Delete(box, MeshDeleteKind.OnlyEdgesAndFaces, ends, edges, noFaces);

        result!.Solid.Faces.Should().HaveCount(4);
        result.Solid.Points.Should().HaveCount(8);
        only!.Solid.Faces.Should().HaveCount(4);
    }

    [Fact]
    public void NothingIsLeftWhenEveryFaceWouldGo()
    {
        SolidMesh box = MeshDeleteTestsBuilder.Box();
        MeshSelection selection = MeshDeleteTestsBuilder.SelectFaces(box, 0, 1, 2, 3, 4, 5);

        HashSet<int> noPoints = MeshDeleteTestsBuilder.Set();
        HashSet<SolidEdge> noEdges = MeshDeleteTestsBuilder.Edges();
        HashSet<int> noFaces = MeshDeleteTestsBuilder.Set();

        MeshResult? result = MeshDelete.Delete(box, MeshDeleteKind.Faces, selection.Points, selection.Edges, selection.Faces);
        MeshResult? nothing = MeshDelete.Delete(box, MeshDeleteKind.Faces, noPoints, noEdges, noFaces);

        result.Should().BeNull();
        nothing.Should().BeNull();
    }
}
