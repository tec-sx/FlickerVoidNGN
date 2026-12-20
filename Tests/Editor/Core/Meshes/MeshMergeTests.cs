using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Meshes;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Tests.Meshes;

public sealed class MeshMergeTests
{
    private readonly SolidMesh _box = MeshMergeTestsBuilder.Box();

    [Fact]
    public void AtCenterJoinsTheSelectedPointsAtTheirMiddleAndSelectsIt()
    {
        HashSet<int> top = MeshMergeTestsBuilder.Set(2, 3, 6, 7);

        MeshResult? result = MeshMerge.AtCenter(_box, top);

        result.Should().NotBeNull();
        result!.Solid.Points.Count.Should().Be(5);
        result.Solid.Faces.Count.Should().Be(5, "the top face is gone and each side is a triangle");
        result.Points.Count.Should().Be(1);
        MeshMergeTestsBuilder.GetSelected(result).Should().Be(new Vector3(0, 1, 0));
    }

    [Fact]
    public void AtAPointJoinsThemWhereThatPointIs()
    {
        HashSet<int> top = MeshMergeTestsBuilder.Set(2, 3, 6, 7);

        MeshResult? result = MeshMerge.AtPoint(_box, top, 3);

        result.Should().NotBeNull();
        MeshMergeTestsBuilder.GetSelected(result!).Should().Be(new Vector3(0.5f, 1, -0.5f));
    }

    [Fact]
    public void JoiningTwoCornersAcrossAFaceSplitsItAlongThem()
    {
        HashSet<int> diagonal = MeshMergeTestsBuilder.Set(2, 7);

        MeshResult? result = MeshMerge.AtCenter(_box, diagonal);

        result.Should().NotBeNull("the top face is split from corner to corner before they meet, as Blender's weld does");
        result!.Solid.Points.Count.Should().Be(7);
        result.Solid.Faces.Count.Should().Be(5, "both halves of the top face fold to nothing");
    }

    [Fact]
    public void CollapseJoinsEachRunOfSelectedEdgesAtItsOwnMiddle()
    {
        HashSet<SolidEdge> edges = new HashSet<SolidEdge>();
        edges.Add(SolidEdge.Of(6, 7));
        edges.Add(SolidEdge.Of(0, 1));

        MeshResult? result = MeshMerge.Collapse(_box, edges);

        result.Should().NotBeNull();
        result!.Solid.Points.Count.Should().Be(6);
        MeshMergeTestsBuilder.HasPointAt(result.Solid, new Vector3(0, 1, 0.5f)).Should().BeTrue();
        MeshMergeTestsBuilder.HasPointAt(result.Solid, new Vector3(0, 0, -0.5f)).Should().BeTrue();
        result.Points.Count.Should().Be(2);
    }

    [Fact]
    public void ByDistanceJoinsPointsCloserThanTheDistanceAtTheirMiddle()
    {
        SolidMesh cut = MeshMergeTestsBuilder.NearCut();
        HashSet<int> all = MeshMergeTestsBuilder.All(cut);
        HashSet<int> none = new HashSet<int>();

        MeshResult? far = MeshMerge.ByDistance(cut, all, none, MeshMergeTestsBuilder.NearGap / 2, false, true);
        MeshResult? near = MeshMerge.ByDistance(cut, all, none, MeshMergeTestsBuilder.NearGap * 2, false, true);

        far.Should().BeNull("no two points are that close");
        near.Should().NotBeNull();
        near!.Solid.Points.Count.Should().Be(8);
        near.Solid.Faces.Count.Should().Be(6, "the thin strip the cut made is gone");
        MeshMergeTestsBuilder.HasPointAt(near.Solid, new Vector3(0.5f - (MeshMergeTestsBuilder.NearGap / 2), 0, -0.5f)).Should().BeTrue("the pair meets at its middle");
    }

    [Fact]
    public void ByDistanceWithoutCentroidKeepsTheLowestPointWhereItIs()
    {
        SolidMesh cut = MeshMergeTestsBuilder.NearCut();
        HashSet<int> all = MeshMergeTestsBuilder.All(cut);
        HashSet<int> none = new HashSet<int>();

        MeshResult? result = MeshMerge.ByDistance(cut, all, none, MeshMergeTestsBuilder.NearGap * 2, false, false);

        result.Should().NotBeNull();
        MeshMergeTestsBuilder.HasPointAt(result!.Solid, new Vector3(0.5f, 0, -0.5f)).Should().BeTrue("of a pair the lower number stays put");
    }

    [Fact]
    public void ByDistanceWithUnselectedJoinsTheSelectedOntoTheOthersWhichStayPut()
    {
        SolidMesh cut = MeshMergeTestsBuilder.NearCut();
        HashSet<int> added = MeshMergeTestsBuilder.From(cut, 8);
        HashSet<int> none = new HashSet<int>();

        MeshResult? alone = MeshMerge.ByDistance(cut, added, none, MeshMergeTestsBuilder.NearGap * 2, false, true);
        MeshResult? onto = MeshMerge.ByDistance(cut, added, none, MeshMergeTestsBuilder.NearGap * 2, true, false);

        alone.Should().BeNull("the new points are a metre apart from each other");
        onto.Should().NotBeNull();
        onto!.Solid.Points.Count.Should().Be(8);
        MeshMergeTestsBuilder.HasPointAt(onto.Solid, new Vector3(0.5f, 0, -0.5f)).Should().BeTrue("an unselected point stays where it is");
    }

    [Fact]
    public void CollapsingTheRingOfAFaceMakesAPyramid()
    {
        HashSet<SolidEdge> edges = new HashSet<SolidEdge>();
        edges.Add(SolidEdge.Of(4, 5));
        edges.Add(SolidEdge.Of(5, 7));
        edges.Add(SolidEdge.Of(7, 6));
        edges.Add(SolidEdge.Of(6, 4));

        MeshResult? result = MeshMerge.Collapse(_box, edges);

        result.Should().NotBeNull();
        result!.Solid.Points.Count.Should().Be(5);
        result.Solid.Faces.Count.Should().Be(5);
        MeshMergeTestsBuilder.HasPointAt(result.Solid, new Vector3(0, 0.5f, 0.5f)).Should().BeTrue();
    }

    [Fact]
    public void AMergeThatLeavesNoShapeIsRefused()
    {
        HashSet<int> all = MeshMergeTestsBuilder.All(_box);

        MeshResult? result = MeshMerge.AtCenter(_box, all);

        result.Should().BeNull();
    }
}
