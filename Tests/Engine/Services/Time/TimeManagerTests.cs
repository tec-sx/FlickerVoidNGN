using Straylight.Engine.Services.Time;

namespace Straylight.Engine.Services.Tests.Time;

public class TimeManagerTests
{
    [Fact]
    public void AManualClockMovesOnlyWhenATestMovesIt()
    {
        TimeManager time = new TimeManager(true);

        time.Advance(TimeSpan.FromMilliseconds(16));
        time.BeginFrame();
        TimeSpan first = time.Elapsed;
        float seconds = time.ElapsedSeconds;
        time.EndFrame();
        time.BeginFrame();

        first.Should().Be(TimeSpan.FromMilliseconds(16));
        seconds.Should().BeApproximately(0.016f, 0.000001f);
        time.Elapsed.Should().Be(TimeSpan.Zero);
        time.FrameCount.Should().Be(2);
    }

    [Fact]
    public void AddsUpTheFramesTime()
    {
        TimeManager time = new TimeManager(true);

        time.Advance(TimeSpan.FromMilliseconds(10));
        time.BeginFrame();
        time.EndFrame();
        time.Advance(TimeSpan.FromMilliseconds(15));
        time.BeginFrame();

        time.Total.Should().Be(TimeSpan.FromMilliseconds(25));
    }

    [Fact]
    public void TheRealClockMeasuresTheTimeBetweenFrames()
    {
        TimeManager time = new TimeManager(false);
        time.BeginFrame();
        time.EndFrame();

        Thread.Sleep(20);
        time.BeginFrame();

        time.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(15));
        time.WasClamped.Should().BeFalse();
    }

    [Fact]
    public void ALongerFrameCountsAsTheLongestAllowed()
    {
        TimeManager time = new TimeManager(false);
        time.MaxElapsed = TimeSpan.FromMilliseconds(5);
        time.BeginFrame();
        time.EndFrame();

        Thread.Sleep(30);
        time.BeginFrame();

        time.Elapsed.Should().Be(TimeSpan.FromMilliseconds(5));
        time.WasClamped.Should().BeTrue();
    }

    [Fact]
    public void OnlyAManualClockCanBeMovedByHand()
    {
        TimeManager time = new TimeManager(false);

        Action advance = () => time.Advance(TimeSpan.FromSeconds(1));

        advance.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MeasuresAPartOfTheFrameInMilliseconds()
    {
        long start = TimeManager.GetTimestamp();
        Thread.Sleep(10);
        long end = TimeManager.GetTimestamp();

        double milliseconds = TimeManager.GetMilliseconds(start, end);

        milliseconds.Should().BeGreaterThanOrEqualTo(8);
    }
}
