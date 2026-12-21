using Straylight.Engine.Services.Time;

namespace Straylight.Engine.Services.Tests.Time;

public class FrameTimesTests
{
    [Fact]
    public void TheFirstFrameIsTakenAsItIs()
    {
        FrameTimes times = new FrameTimes();

        times.AddStep(2);
        times.AddStep(2);
        times.AddSystems(5);
        times.AddDrawing(3);
        times.EndFrame();

        times.Steps.Should().Be(4);
        times.StepsPerFrame.Should().Be(2);
        times.Systems.Should().Be(5);
        times.Drawing.Should().Be(3);
    }

    [Fact]
    public void LaterFramesMoveTheAverageAPart()
    {
        FrameTimes times = new FrameTimes();
        times.AddSystems(10);
        times.EndFrame();

        times.AddSystems(30);
        times.EndFrame();

        times.Systems.Should().BeApproximately(11, 0.0001);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ATimeThatIsNotFiniteIsLeftOutOfTheAverages(double odd)
    {
        FrameTimes times = new FrameTimes();
        times.AddStep(2);
        times.AddSystems(5);
        times.AddInterface(1);
        times.AddDrawing(3);
        times.AddWaiting(4);
        times.EndFrame();

        times.AddStep(odd);
        times.AddSystems(odd);
        times.AddInterface(odd);
        times.AddDrawing(odd);
        times.AddWaiting(odd);
        times.EndFrame();
        times.AddStep(2);
        times.AddSystems(5);
        times.AddInterface(1);
        times.AddDrawing(3);
        times.AddWaiting(4);
        times.EndFrame();

        double.IsFinite(times.Steps).Should().BeTrue();
        double.IsFinite(times.Systems).Should().BeTrue();
        double.IsFinite(times.Interface).Should().BeTrue();
        double.IsFinite(times.Drawing).Should().BeTrue();
        double.IsFinite(times.Waiting).Should().BeTrue();
        times.Systems.Should().BeLessThanOrEqualTo(5);
    }
}
