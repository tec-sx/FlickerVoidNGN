using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Meshes;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Tests.Meshes;

public sealed class MeshFillTests
{
    [Fact]
    public void FindsTheHoleRoundADeletedFace()
    {
        SolidMesh open = MeshFillTestsBuilder.OpenTop();

        List<int[]> holes = MeshFill.FindHoles(open);
        List<int[]> none = MeshFill.FindHoles(MeshFillTestsBuilder.Box());

        holes.Should().HaveCount(1);
        holes[0].Should().BeEquivalentTo(MeshFillTestsBuilder.TopPoints);
        none.Should().BeEmpty();
    }

    [Fact]
    public void FillHolesClosesTheShapeWithTheFaceTurnedOut()
    {
        SolidMesh open = MeshFillTestsBuilder.OpenTop();

        MeshResult? result = MeshFill.FillHoles(open);

        result!.Solid.IsClosed.Should().BeTrue();
        result.Solid.Faces.Should().HaveCount(6);
        result.Faces.Should().HaveCount(1);
        Vector3 normal = result.Solid.Solid.GetNormal(result.Faces[0]);
        normal.Y.Should().BeApproximately(1, 1e-4f);
    }

    [Fact]
    public void FWithTheRimSelectedFillsTheHole()
    {
        SolidMesh open = MeshFillTestsBuilder.OpenTop();
        MeshSelection selection = MeshFillTestsBuilder.SelectPoints(open, MeshFillTestsBuilder.TopPoints);

        MeshResult? result = MeshFill.Make(open, selection, out string problem);

        problem.Should().BeEmpty();
        result!.Solid.IsClosed.Should().BeTrue();
    }

    [Fact]
    public void FOnOneRimPointFillsTheCornerAndSelectsTheEdgeAcross()
    {
        SolidMesh open = MeshFillTestsBuilder.OpenTop();
        MeshSelection selection = MeshFillTestsBuilder.SelectPoints(open, 7);

        MeshResult? corner = MeshFill.Make(open, selection, out string problem);
        MeshSelection next = new MeshSelection(corner!.Solid);
        SolidEdge across = corner.Edges[0];
        next.SelectPoints(new int[] { across.A, across.B });
        MeshResult? rest = MeshFill.Make(corner.Solid, next, out problem);

        corner.Solid.Faces[corner.Faces[0]].Should().HaveCount(3);
        corner.Solid.IsClosed.Should().BeFalse();
        across.A.Should().NotBe(7);
        across.B.Should().NotBe(7);
        rest!.Solid.IsClosed.Should().BeTrue("the second step closes what the first left");
    }

    [Fact]
    public void FOnPointsBesideAHoleMakesTheFaceWoundAsTheFacesBesideIt()
    {
        SolidMesh open = MeshFillTestsBuilder.OpenCorner();
        MeshSelection top = MeshFillTestsBuilder.SelectPoints(open, MeshFillTestsBuilder.TopPoints);

        MeshResult? result = MeshFill.Make(open, top, out string problem);

        problem.Should().BeEmpty();
        result!.Solid.IsClosed.Should().BeFalse("the side is still open");
        Vector3 normal = result.Solid.Solid.GetNormal(result.Faces[0]);
        normal.Y.Should().BeApproximately(1, 1e-4f);
        List<int[]> holes = MeshFill.FindHoles(result.Solid);
        holes.Should().HaveCount(1);
        holes[0].Should().HaveCount(4);
    }

    [Fact]
    public void FOnTwoPointsMakesNothingAsASolidHoldsNoEdgeAlone()
    {
        SolidMesh open = MeshFillTestsBuilder.OpenCorner();
        MeshSelection pair = MeshFillTestsBuilder.SelectPoints(open, 3, 6);

        MeshResult? result = MeshFill.Make(open, pair, out string problem);

        result.Should().BeNull();
        problem.Should().Contain("three points");
    }

    [Fact]
    public void FOnFacesThatMeetJoinsThem()
    {
        SolidMesh box = MeshFillTestsBuilder.Box();
        MeshSelection faces = MeshFillTestsBuilder.SelectFaces(box, MeshDeleteTestsBuilder.Top, MeshDeleteTestsBuilder.PlusX);

        MeshResult? result = MeshFill.Make(box, faces, out string problem);

        problem.Should().BeEmpty();
        result!.Solid.Faces.Should().HaveCount(5);
        result.Solid.Faces[result.Faces[0]].Should().HaveCount(6);
        result.Solid.IsClosed.Should().BeTrue();
    }
}
