using System.Diagnostics;

using Straylight.Engine.Sound.Devices;

namespace Straylight.Engine.Sound.Tests;

public sealed class AudioTimingTests
{
    private readonly AudioTimingTestsBuilder _builder = new AudioTimingTestsBuilder();

    [Fact]
    public void CountsTheCallbacksAndHowMuchOfTheirTimeMixingTook()
    {
        AudioTiming timing = _builder.Build(960);

        _builder.Call(timing, 2);
        _builder.Call(timing, 4);

        AudioTimingReport report = timing.Take();
        report.Callbacks.Should().Be(2);
        report.LongestRender.TotalMilliseconds.Should().BeApproximately(4, 0.01);
        report.Load.Should().BeApproximately(0.15, 0.001, "6 ms of mixing for 40 ms of sound");
        report.Late.Should().Be(0);
    }

    [Fact]
    public void CountsACallbackThatCameLateAsAStall()
    {
        AudioTiming timing = _builder.Build(960);
        _builder.Call(timing, 1);
        _builder.Call(timing, 1);

        _builder.Wait(35);
        _builder.Call(timing, 1);

        AudioTimingReport report = timing.Take();
        report.Late.Should().Be(1, "the device asked 55 ms after its last call, where 20 ms of sound was queued");
        report.LongestGap.TotalMilliseconds.Should().BeApproximately(55, 0.01);
    }

    [Fact]
    public void ADeviceThatTakesItsTimeToStartIsNotLate()
    {
        AudioTiming timing = _builder.Build(960);
        _builder.Call(timing, 1);

        _builder.Wait(35);
        _builder.Call(timing, 1);

        timing.LateEver.Should().Be(0);
    }

    [Fact]
    public void StartsAfreshAfterEachReport()
    {
        AudioTiming timing = _builder.Build(960);
        _builder.Call(timing, 3);
        timing.Take();

        _builder.Call(timing, 1);

        AudioTimingReport report = timing.Take();
        report.Callbacks.Should().Be(1);
        report.LongestRender.TotalMilliseconds.Should().BeApproximately(1, 0.01);
    }

    [Fact]
    public void ReadsTheClockItIsGiven()
    {
        long before = Stopwatch.GetTimestamp();
        AudioTiming timing = new AudioTiming(1024);

        long started = timing.Begin();
        timing.End(started, 1024);

        timing.Take().Callbacks.Should().Be(1);
        started.Should().BeGreaterThanOrEqualTo(before);
    }
}
