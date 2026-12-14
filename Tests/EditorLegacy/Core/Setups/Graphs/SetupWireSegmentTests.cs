using FlickerVoid.EditorLegacy.Core.Flows;
using FlickerVoid.EditorLegacy.Core.Setups.Graphs;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups.Graphs;

public sealed class SetupWireSegmentTests
{
    [Fact]
    public void BendsAWireGoingRightAlikeAtBothEnds()
    {
        IReadOnlyList<SetupWireSegment> segments = SetupWireSegment.Between(new FlowPoint(0, 0), new FlowPoint(300, 100));

        segments.Should().ContainSingle();
        segments[0].First.Should().Be(new FlowPoint(150, 0));
        segments[0].Second.Should().Be(new FlowPoint(150, 100));
        segments[0].At(0.5).Should().Be(new FlowPoint(150, 50));
    }

    [Fact]
    public void TakesAWireGoingBackLeftOutBesideItsStartAcrossTheMiddleAndInBesideItsEnd()
    {
        FlowPoint start = new(1000, 0);
        FlowPoint end = new(200, 400);

        IReadOnlyList<SetupWireSegment> segments = SetupWireSegment.Between(start, end);

        segments.Should().HaveCount(2);
        segments[0].End.Should().Be(new FlowPoint(600, 200));
        segments[0].At(0.25).X.Should().BeGreaterThan(start.X);
        segments[1].At(0.75).X.Should().BeLessThan(end.X);
        SetupWireSegment.IsNear(start, end, 600, 200, 2).Should().BeTrue();
        SetupWireSegment.IsNear(start, end, 600, 0, 6).Should().BeFalse();
    }
}
