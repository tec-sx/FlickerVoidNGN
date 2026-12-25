using System.Numerics;
using Straylight.Engine.Graphics.Rendering.Lights;

namespace Straylight.Engine.Graphics.Tests.Rendering.Lights;

public sealed class WindTests
{
    [Fact]
    public void BlowsAtItsMeanSpeedWithoutGusts()
    {
        Wind wind = Follow(5, 0, 12);

        wind.SpeedAt(3, 8).Should().Be(5);
        wind.SpeedAt(-40, 100).Should().Be(5);
    }

    [Fact]
    public void GustsTakeItToEitherSideOfItsMean()
    {
        Wind wind = Follow(10, 1, 0);
        float least = float.MaxValue;
        float most = 0;
        double sum = 0;
        for (int step = 0; step < 6400; step++)
        {
            float speed = wind.SpeedAt((step % 80) * 0.8f, step / 80 * 0.8f);
            least = MathF.Min(least, speed);
            most = MathF.Max(most, speed);
            sum += speed;
        }

        least.Should().BeLessThan(1);
        most.Should().BeInRange(18, 20);
        (sum / 6400).Should().BeApproximately(10, 0.8);
    }

    [Fact]
    public void AGustTravelsWithTheAir()
    {
        Wind before = Follow(4, 1, 0);
        Wind after = Follow(4, 1, 2.5);

        after.SpeedAt(20 + 10, 7).Should().BeApproximately(before.SpeedAt(20, 7), 1e-3f, "four metres a second go ten metres in two and a half");
    }

    [Fact]
    public void ALaterChangeOfSpeedDoesNotMoveTheGustsThatHaveBlown()
    {
        LightingMood mood = Mood(4, 1);
        Wind wind = new Wind();
        wind.Follow(mood, 100, 0);
        float travel = wind.Travel;
        mood.Wind = 30;
        wind.Follow(mood, 100, 100);

        wind.Travel.Should().Be(travel);
        wind.Speed.Should().Be(30);
    }

    private static Wind Follow(float speed, float gusts, double seconds)
    {
        Wind wind = new Wind();
        wind.Follow(Mood(speed, gusts), seconds, 0);
        return wind;
    }

    private static LightingMood Mood(float speed, float gusts)
    {
        LightingMood mood = new LightingMood();
        mood.FogWind = Vector3.UnitX;
        mood.Wind = speed;
        mood.WindGust = gusts;
        return mood;
    }
}
