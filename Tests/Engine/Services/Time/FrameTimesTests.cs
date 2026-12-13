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
}
