using System.Numerics;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Framework.Graphics.Tests.Solids;

public sealed class SolidTopologyTests
{
    private readonly SolidTopologyTestsBuilder _builder = new SolidTopologyTestsBuilder();
    private readonly List<SolidEdge> _edges = new List<SolidEdge>();
    private readonly List<int> _faces = new List<int>();

    [Fact]
    public void ABoxHasTwelveEdgesWithTheSmallerPointFirst()
    {
        SolidTopology topology = _builder.WithBox().Build();

        SolidEdge[] edges = topology.Edges.ToArray();
        edges.Should().HaveCount(12);
        edges.Should().OnlyContain(edge => edge.A < edge.B);
        edges.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void AnEdgeIsTheSameWhicheverWayItIsNamed()
    {
        SolidEdge.Of(5, 2).Should().Be(SolidEdge.Of(2, 5));
        SolidEdge.Of(5, 2).Should().Be(new SolidEdge(2, 5));
    }

    [Fact]
    public void EachEdgeHasTheFaceThatRunsAlongItAndTheFaceThatRunsBack()
    {
        SolidTopology topology = _builder.WithBar(2).Build();
        int from = SolidTopologyTestsBuilder.GetPoint(0, 0);
        int to = SolidTopologyTestsBuilder.GetPoint(0, 1);
        SolidEdge edge = SolidEdge.Of(from, to);

        int along = topology.GetAlong(edge);
        int back = topology.GetBack(edge);

        RunsFrom(along, edge.A, edge.B).Should().BeTrue();
        RunsFrom(back, edge.B, edge.A).Should().BeTrue();
        along.Should().NotBe(back);
    }

    [Fact]
    public void AFaceListsItsEdgesInOrder()
    {
        SolidTopology topology = _builder.WithBox().Build();

        topology.GetFaceEdges(1, _edges);

        int[] face = _builder.Solid.GetFace(1).ToArray();
        _edges.Should().Equal(SolidEdge.Of(face[0], face[1]), SolidEdge.Of(face[1], face[2]), SolidEdge.Of(face[2], face[3]), SolidEdge.Of(face[3], face[0]));
    }

    [Fact]
    public void APointListsItsEdgesAroundIt()
    {
        SolidTopology topology = _builder.WithBar(3).Build();
        int middle = SolidTopologyTestsBuilder.GetPoint(1, 0);
        int corner = SolidTopologyTestsBuilder.GetPoint(0, 0);

        topology.GetPointEdges(middle, _edges);
        _edges.Should().HaveCount(4);
        _edges.Should().OnlyContain(edge => edge.A == middle || edge.B == middle);
        topology.GetPointEdges(corner, _edges);
        _edges.Should().HaveCount(3);
    }

    [Fact]
    public void TheEdgesRoundAHoleHaveAFaceOnOneSideOnly()
    {
        SolidTopology topology = _builder.WithOpenBox().Build();

        int boundaries = 0;
        ReadOnlySpan<SolidEdge> edges = topology.Edges;
        for (int i = 0; i < edges.Length; i++)
        {
            if (topology.IsBoundary(edges[i]))
            {
                boundaries++;
                int along = topology.GetAlong(edges[i]);
                int back = topology.GetBack(edges[i]);
                Math.Min(along, back).Should().Be(-1);
                Math.Max(along, back).Should().BeGreaterThanOrEqualTo(0);
            }
        }

        edges.Length.Should().Be(12);
        boundaries.Should().Be(4);
    }

    [Fact]
    public void APointOnAHoleListsItsEdgesFromRimToRim()
    {
        SolidTopology topology = _builder.WithOpenBox().Build();
        ReadOnlySpan<int> top = Solid.Box(Vector3.One).GetFace(SolidTopologyTestsBuilder.TopFace);
        int corner = top[0];

        topology.GetPointEdges(corner, _edges);

        _edges.Should().HaveCount(3);
        topology.IsBoundary(_edges[0]).Should().BeTrue();
        topology.IsBoundary(_edges[1]).Should().BeFalse();
        topology.IsBoundary(_edges[2]).Should().BeTrue();
    }

    [Fact]
    public void AnEdgeRingEndsAtAHole()
    {
        SolidTopology topology = _builder.WithOpenBox().Build();
        ReadOnlySpan<int> top = Solid.Box(Vector3.One).GetFace(SolidTopologyTestsBuilder.TopFace);
        SolidEdge rim = SolidEdge.Of(top[0], top[1]);

        topology.GetEdgeLoop(rim, _edges);
        int loop = _edges.Count;
        topology.GetEdgeRing(rim, _edges);

        loop.Should().Be(1);
        _edges.Should().HaveCount(4);
        _edges.Should().Contain(rim);
    }

    [Fact]
    public void AnEdgeLoopStopsAtAPointThatIsNotFourWay()
    {
        SolidTopology topology = _builder.WithBox().Build();
        SolidEdge edge = topology.Edges[0];

        topology.GetEdgeLoop(edge, _edges);

        _edges.Should().Equal(edge);
    }

    [Fact]
    public void AnEdgeLoopRunsRoundARingOfFourWayPointsAndCloses()
    {
        SolidTopology topology = _builder.WithBar(3).Build();
        int from = SolidTopologyTestsBuilder.GetPoint(1, 0);
        int to = SolidTopologyTestsBuilder.GetPoint(1, 1);
        SolidEdge edge = SolidEdge.Of(from, to);

        topology.GetEdgeLoop(edge, _edges);

        _edges.Should().HaveCount(4);
        _edges.Should().Contain(edge);
        _edges.Should().OnlyContain(member => member.A >= 4 && member.B < 8);
        _edges.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void AnEdgeLoopRunsAlongTheBarAndStopsAtTheCaps()
    {
        SolidTopology topology = _builder.WithBar(4).Build();
        SolidEdge edge = Along(1);

        topology.GetEdgeLoop(edge, _edges);

        _edges.Should().Equal(Along(0), Along(1), Along(2));
    }

    [Fact]
    public void AnEdgeLoopStartingAtTheOtherEndRunsTheSameWayRound()
    {
        SolidTopology topology = _builder.WithBar(4).Build();
        List<SolidEdge> fromFirst = new List<SolidEdge>();

        topology.GetEdgeLoop(Along(0), fromFirst);
        topology.GetEdgeLoop(Along(2), _edges);

        _edges.Should().Equal(fromFirst);
    }

    [Fact]
    public void AnEdgeRingCrossesQuadsAndRunsRoundTheBarThroughItsCaps()
    {
        SolidTopology topology = _builder.WithBar(4).Build();
        int from = SolidTopologyTestsBuilder.GetPoint(1, 0);
        int to = SolidTopologyTestsBuilder.GetPoint(1, 1);
        SolidEdge edge = SolidEdge.Of(from, to);

        topology.GetEdgeRing(edge, _edges);
        topology.GetFaceLoop(edge, _faces);

        _edges.Should().HaveCount(8);
        _edges.Should().Contain(edge);
        _faces.Should().HaveCount(8);
        _faces.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void AnEdgeRingStopsAtAFaceThatIsNotAQuad()
    {
        SolidTopology topology = _builder.WithPrism(3).Build();
        SolidEdge edge = SolidEdge.Of(0, 1);

        topology.GetEdgeRing(edge, _edges);
        topology.GetFaceLoop(edge, _faces);

        _edges.Should().Equal(edge, SolidEdge.Of(3, 4));
        _faces.Should().Equal(0);
    }

    [Fact]
    public void AFaceLoopFollowsTheStripAcrossTheEdge()
    {
        SolidTopology topology = _builder.WithBar(4).Build();

        topology.GetFaceLoop(Along(1), _faces);

        _faces.Should().BeEquivalentTo(new int[] { 4, 5, 6, 7 });
        _faces.Should().OnlyHaveUniqueItems();
    }

    // The edge up the bar's first side, from ring to the ring above.
    private static SolidEdge Along(int ring)
    {
        int from = SolidTopologyTestsBuilder.GetPoint(ring, 0);
        int to = SolidTopologyTestsBuilder.GetPoint(ring + 1, 0);
        return SolidEdge.Of(from, to);
    }

    private bool RunsFrom(int face, int from, int to)
    {
        int[] points = _builder.Solid.GetFace(face).ToArray();
        for (int i = 0; i < points.Length; i++)
        {
            if (points[i] == from && points[(i + 1) % points.Length] == to)
            {
                return true;
            }
        }

        return false;
    }
}
