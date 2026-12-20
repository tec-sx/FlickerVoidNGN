using System.Collections.Generic;

using Straylight.Editor.Core.Meshes;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Tests.Meshes;

public sealed class MeshPathTests
{
    [Fact]
    public void ThePointPathRunsStraightUpTheBar()
    {
        SolidMesh bar = MeshPathTestsBuilder.Bar();
        MeshTopology topology = MeshPathTestsBuilder.Topology(bar);

        List<int>? path = MeshPath.FindPoints(bar, topology, 0, 12, MeshPathTestsBuilder.NoPoints);

        path.Should().Equal(0, 4, 8, 12);
    }

    [Fact]
    public void ThePointPathGoesRoundAHiddenPoint()
    {
        SolidMesh bar = MeshPathTestsBuilder.Bar();
        MeshTopology topology = MeshPathTestsBuilder.Topology(bar);
        HashSet<int> hidden = new HashSet<int>();
        hidden.Add(4);

        List<int>? path = MeshPath.FindPoints(bar, topology, 0, 8, hidden);

        path.Should().NotBeNull();
        path.Should().NotContain(4);
        path![0].Should().Be(0);
        path[path.Count - 1].Should().Be(8);
    }

    [Fact]
    public void TheEdgePathRunsThroughSharedPoints()
    {
        SolidMesh bar = MeshPathTestsBuilder.Bar();
        MeshTopology topology = MeshPathTestsBuilder.Topology(bar);
        HashSet<SolidEdge> hidden = new HashSet<SolidEdge>();

        List<SolidEdge>? path = MeshPath.FindEdges(bar, topology, SolidEdge.Of(0, 4), SolidEdge.Of(8, 12), hidden);

        path.Should().Equal(SolidEdge.Of(0, 4), SolidEdge.Of(4, 8), SolidEdge.Of(8, 12));
    }

    [Fact]
    public void TheFacePathCrossesEdges()
    {
        SolidMesh bar = MeshPathTestsBuilder.Bar();
        MeshTopology topology = MeshPathTestsBuilder.Topology(bar);

        List<int>? path = MeshPath.FindFaces(bar, topology, 0, 8, MeshPathTestsBuilder.NoPoints);

        path.Should().Equal(0, 4, 8);
    }

    [Fact]
    public void NoPathJoinsTwoBoxesApart()
    {
        SolidMesh boxes = MeshPathTestsBuilder.TwoBoxes();
        MeshTopology topology = MeshPathTestsBuilder.Topology(boxes);

        List<int>? path = MeshPath.FindPoints(boxes, topology, 0, 9, MeshPathTestsBuilder.NoPoints);

        path.Should().BeNull();
    }

    [Fact]
    public void LinkedPointsAreTheBoxThePointIsOn()
    {
        SolidMesh boxes = MeshPathTestsBuilder.TwoBoxes();
        MeshTopology topology = MeshPathTestsBuilder.Topology(boxes);
        HashSet<SolidEdge> hidden = new HashSet<SolidEdge>();

        HashSet<int> linked = MeshPath.GetLinked(topology, 10, hidden);

        HashSet<int> second = MeshPathTestsBuilder.Range(8, 8);
        linked.Should().BeEquivalentTo(second);
    }
}
