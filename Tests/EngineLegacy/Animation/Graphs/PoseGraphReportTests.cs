using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Poses;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Graphs;

public sealed class PoseGraphReportTests
{
    /// <summary>Frames measured, so a clock that ticks every 100 ns (CI's virtual machines) sees a cheap node at least once.</summary>
    private const int MeasuredFrames = 20;

    private readonly PoseGraphTestsBuilder _builder = new();

    [Fact]
    public void NumbersThePoseNodesInTheOrderTheyRun()
    {
        PoseGraph graph = _builder.WithParameter("weight", "Weight").WithBlendBy("weight").Build();

        graph.RunCount.Should().Be(3);
        graph.GetOrder("blend").Should().Be(3);
        new[] { graph.GetOrder("wave"), graph.GetOrder("nod") }.Should().BeEquivalentTo([1, 2]);
        graph.GetOrder("weight").Should().Be(0, "a value node is no pose node");
        graph.GetOrder("output").Should().Be(0);
    }

    [Fact]
    public void ReportsWhetherANodeRanThePinsItReadAndTheValueItGave()
    {
        PoseGraphInstance instance = _builder.WithParameter("weight", "Weight").WithBlendBy("weight").BuildInstance();
        NodeReport report = new();
        instance.SetParameter("Weight", 0);
        Run(instance);

        instance.Report("nod", report);
        report.Ran.Should().BeFalse("a blend at weight 0 reads only A");
        instance.Report("blend", report);
        report.Reads.Should().Equal("A");
        report.Summary.Should().Be("0.00");

        instance.SetParameter("Weight", 0.25f);
        Run(instance);

        instance.Report("nod", report);
        report.Ran.Should().BeTrue();
        instance.Report("weight", report);
        report.Value.Should().Be(0.25f);
        report.Summary.Should().Be("0.25");
        instance.Report("output", report);
        report.Ran.Should().BeTrue();
        report.Writes.Should().Be(_builder.Skeleton.JointCount);
    }

    [Fact]
    public void MeasuresWhatEachNodeCostsOnlyWhenAsked()
    {
        PoseGraphInstance instance = _builder.WithParameter("weight", "Weight").WithBlendBy("weight").BuildInstance();
        NodeReport report = new();
        Run(instance);
        instance.Report("blend", report);
        report.Seconds.Should().Be(0);

        instance.MeasuresCost = true;
        for (int frame = 0; frame < MeasuredFrames; frame++)
        {
            Run(instance);
        }

        instance.Report("blend", report);
        report.Seconds.Should().BePositive("a node's cost is an average over frames, which a clock too coarse for one frame still moves");
        instance.Report("output", report);
        report.Seconds.Should().BePositive();
    }

    [Fact]
    public void KeepsTheWatchedNodesPoseThoughLaterNodesWriteOverItsBuffer()
    {
        PoseGraphInstance instance = _builder.WithParameter("weight", "Weight").WithBlendBy("weight").BuildInstance();
        instance.SetParameter("Weight", 0.5f);
        instance.WatchedNode = "wave";

        instance.Update(0.25f);
        instance.Evaluate();

        PoseBuffer expected = _builder.Sample(PoseGraphTestsBuilder.Wave, 0.25f);
        PoseGraphTestsBuilder.ShouldMatch(instance.WatchedPose!, expected);
        instance.WatchedNode = null;
        instance.WatchedPose.Should().BeNull();
    }

    private static void Run(PoseGraphInstance instance)
    {
        instance.Update(0.1f);
        instance.Evaluate();
    }
}
