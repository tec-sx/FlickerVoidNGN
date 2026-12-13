using System;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Rendering;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering;

public sealed class RenderProfileTests
{
    private readonly RenderProfileTestsBuilder _builder = new RenderProfileTestsBuilder();

    [Fact]
    public void PublishesEachRowsAverageWhenAWindowIsOver()
    {
        RenderProfile profile = _builder.WithWindow(2).Build();
        profile.AddCpu(RenderProfileTestsBuilder.Geometry, RenderProfileTestsBuilder.Ticks(1));
        profile.AddFrame(RenderProfileTestsBuilder.Ticks(2));
        profile.EndFrame();
        int afterOne = profile.Count;

        profile.AddCpu(RenderProfileTestsBuilder.Geometry, RenderProfileTestsBuilder.Ticks(3));
        profile.AddFrame(RenderProfileTestsBuilder.Ticks(4));
        profile.EndFrame();

        afterOne.Should().Be(0, "nothing is published before the first window is over");
        profile.Windows.Should().Be(1);
        profile.Count.Should().Be(1);
        profile.Names[0].Should().Be("Geometry");
        profile.Depths[0].Should().Be(0);
        profile.CpuMilliseconds[0].Should().BeApproximately(2, 0.01);
        profile.FrameCpuMilliseconds.Should().BeApproximately(3, 0.01);
    }

    [Fact]
    public void AddsTheTimesOfAStepTimedTwiceInAFrame()
    {
        RenderProfile profile = _builder.WithWindow(1).Build();
        profile.AddCpu(RenderProfileTestsBuilder.Culling, RenderProfileTestsBuilder.Ticks(1));
        profile.AddCpu(RenderProfileTestsBuilder.Culling, RenderProfileTestsBuilder.Ticks(0.5));

        profile.EndFrame();

        profile.CpuMilliseconds[0].Should().BeApproximately(1.5, 0.01);
    }

    [Fact]
    public void AveragesARowOverTheFramesItRanIn()
    {
        RenderProfile profile = _builder.WithWindow(4).Build();
        profile.AddCpu(RenderProfileTestsBuilder.Lighting, RenderProfileTestsBuilder.Ticks(2));
        profile.EndFrame();
        profile.EndFrame();
        profile.AddCpu(RenderProfileTestsBuilder.Lighting, RenderProfileTestsBuilder.Ticks(4));
        profile.EndFrame();

        profile.EndFrame();

        profile.CpuMilliseconds[0].Should().BeApproximately(3, 0.01);
    }

    [Fact]
    public void ListsOnlyTheRowsThatRanInTheWindow()
    {
        RenderProfile profile = _builder.WithWindow(1).Build();
        profile.AddCpu(RenderProfileTestsBuilder.Culling, RenderProfileTestsBuilder.Ticks(1));
        profile.AddCpu(RenderProfileTestsBuilder.Lighting, RenderProfileTestsBuilder.Ticks(1));
        profile.EndFrame();
        int first = profile.Count;

        profile.AddCpu(RenderProfileTestsBuilder.Lighting, RenderProfileTestsBuilder.Ticks(1));
        profile.EndFrame();

        first.Should().Be(2);
        profile.Count.Should().Be(1);
        profile.Names[0].Should().Be("Lighting");
    }

    [Fact]
    public void MatchesGpuTimersToTheRowsOfTheirNamesUnderTheFrameTimer()
    {
        RenderProfile profile = _builder.WithWindow(1).Build();
        GpuTiming geometry = RenderProfileTestsBuilder.Timer("Geometry", 1, 1);
        GpuTiming lighting = RenderProfileTestsBuilder.Timer("Lighting", 1, 2);
        GpuTiming[] timings = RenderProfileTestsBuilder.Frame(3.5, geometry, lighting);

        profile.AddGpu(timings);
        profile.EndFrame();

        profile.Count.Should().Be(2);
        profile.Names[0].Should().Be("Geometry");
        profile.GpuMilliseconds[0].Should().BeApproximately(1, 0.001);
        profile.Names[1].Should().Be("Lighting");
        profile.GpuMilliseconds[1].Should().BeApproximately(2, 0.001);
        profile.FrameGpuMilliseconds.Should().BeApproximately(3.5, 0.001);
    }

    [Fact]
    public void ListsATimerNestedInAPassRightAfterThePass()
    {
        RenderProfile profile = _builder.WithWindow(1).Build();
        GpuTiming geometry = RenderProfileTestsBuilder.Timer("Geometry", 1, 1);
        GpuTiming opaque = RenderProfileTestsBuilder.Timer("Opaque", 2, 0.75);
        GpuTiming lighting = RenderProfileTestsBuilder.Timer("Lighting", 1, 2);
        GpuTiming[] timings = RenderProfileTestsBuilder.Frame(3, geometry, opaque, lighting);

        profile.AddGpu(timings);
        profile.EndFrame();

        profile.Count.Should().Be(3);
        profile.Names.ToArray().Should().Equal("Geometry", "Opaque", "Lighting");
        profile.Depths.ToArray().Should().Equal(0, 1, 0);
        profile.GpuMilliseconds[1].Should().BeApproximately(0.75, 0.001);
    }

    [Fact]
    public void MeasuresTheFrameFromWhereTheRendererWasNestedIn()
    {
        RenderProfile profile = _builder.WithWindow(1).Build();
        GpuTiming[] timings = new GpuTiming[]
        {
            new GpuTiming(RenderProfile.FrameTimer, 2, 0, 3),
            RenderProfileTestsBuilder.Timer("Geometry", 3, 1),
        };

        profile.AddGpu(timings);
        profile.EndFrame();

        profile.Depths[0].Should().Be(0, "depths count from the renderer's own frame timer");
        profile.FrameGpuMilliseconds.Should().BeApproximately(3, 0.001);
    }

    [Fact]
    public void RefusesAWindowOfNoFrames()
    {
        RenderProfile profile = _builder.Build();

        Action none = () => profile.Window = 0;

        none.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void PublishesWithoutAllocatingOnceItsRowsAreKnown()
    {
        RenderProfile profile = _builder.WithWindow(1).Build();
        GpuTiming geometry = RenderProfileTestsBuilder.Timer("Geometry", 1, 1);
        GpuTiming opaque = RenderProfileTestsBuilder.Timer("Opaque", 2, 0.75);
        GpuTiming[] timings = RenderProfileTestsBuilder.Frame(3, geometry, opaque);
        profile.AddGpu(timings);
        profile.EndFrame();

        long before = GC.GetAllocatedBytesForCurrentThread();
        profile.AddCpu(RenderProfileTestsBuilder.Geometry, RenderProfileTestsBuilder.Ticks(1));
        profile.AddGpu(timings);
        profile.AddFrame(RenderProfileTestsBuilder.Ticks(1));
        profile.EndFrame();
        long after = GC.GetAllocatedBytesForCurrentThread();

        (after - before).Should().Be(0);
    }
}
