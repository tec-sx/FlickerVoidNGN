using System.Collections.Generic;

using Straylight.Editor.Core.Meshes;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Tests.Meshes;

public sealed class MeshDissolveTests
{
    [Fact]
    public void DissolvingAPointJoinsTheFacesRoundItAndTakesItOut()
    {
        SolidMesh box = MeshDissolveTestsBuilder.Box();
        HashSet<int> corner = MeshDeleteTestsBuilder.Set(7);

        MeshResult? result = MeshDissolve.Points(box, corner);

        result!.Solid.Faces.Should().HaveCount(4);
        result.Solid.Points.Should().HaveCount(7);
        result.Solid.IsClosed.Should().BeTrue();
    }

    [Fact]
    public void DissolvingAPointOfALoopJoinsItsFourFaces()
    {
        MeshResult cut = MeshDissolveTestsBuilder.Cut();
        HashSet<int> point = MeshDeleteTestsBuilder.Set(8);

        MeshResult? result = MeshDissolve.Points(cut.Solid, point);

        cut.Solid.Faces.Should().HaveCount(10);
        result!.Solid.Faces.Should().HaveCount(7);
        result.Solid.Points.Should().HaveCount(11);
        result.Solid.IsClosed.Should().BeTrue();
    }

    [Fact]
    public void DissolvingTheLoopsEdgesGivesTheBoxBack()
    {
        MeshResult cut = MeshDissolveTestsBuilder.Cut();
        HashSet<SolidEdge> loop = MeshDissolveTestsBuilder.Edges(cut.Edges);

        MeshResult? edges = MeshDissolve.Edges(cut.Solid, loop);
        MeshResult? loops = MeshDissolve.EdgeLoops(cut.Solid, loop);

        loop.Should().HaveCount(4);
        edges!.Solid.Faces.Should().HaveCount(6);
        edges.Solid.Points.Should().HaveCount(8, "the loop's points are left between two edges and go");
        loops!.Solid.Faces.Should().HaveCount(6);
        loops.Faces.Should().HaveCount(4, "Edge Loops selects the faces it joined");
    }

    [Fact]
    public void DissolvingFacesThatMeetJoinsThem()
    {
        SolidMesh box = MeshDissolveTestsBuilder.Box();
        HashSet<int> faces = MeshDeleteTestsBuilder.Set(0, 2);

        MeshResult? result = MeshDissolve.Faces(box, faces);

        result!.Solid.Faces.Should().HaveCount(5);
        result.Faces.Should().HaveCount(1);
    }

    [Fact]
    public void LimitedDissolveTakesOutTheFlatLoopButKeepsTheBoxEdges()
    {
        MeshResult cut = MeshDissolveTestsBuilder.Cut();
        MeshSelection all = MeshDissolveTestsBuilder.SelectAll(cut.Solid);

        SolidMesh plain = MeshDissolveTestsBuilder.Box();
        MeshSelection plainAll = MeshDissolveTestsBuilder.SelectAll(plain);

        MeshResult? result = MeshDissolve.Limited(cut.Solid, all.Points, all.Edges, MeshDissolve.LimitedAngle);
        MeshResult? box = MeshDissolve.Limited(plain, plainAll.Points, plainAll.Edges, MeshDissolve.LimitedAngle);

        result!.Solid.Faces.Should().HaveCount(6);
        result.Solid.Points.Should().HaveCount(8);
        box.Should().BeNull("a box has no edge between faces within 5 degrees");
    }

    [Fact]
    public void NothingSelectedDissolvesNothing()
    {
        SolidMesh box = MeshDissolveTestsBuilder.Box();
        HashSet<int> none = MeshDeleteTestsBuilder.Set();

        MeshResult? result = MeshDissolve.Points(box, none);

        result.Should().BeNull();
    }
}
