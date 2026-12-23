using AwesomeAssertions;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Water.Looks;
using Straylight.Extensions.Water.Waves;
using Xunit;

namespace Straylight.Extensions.Water.Tests.Waves;

public sealed class RiverRippleTests
{
    private const float Ripple = 0.06f;

    private readonly WaterLook _look = WaterLooks.AsBuilt("MountainRiver");

    [Fact]
    public void RipplesGrowWithTheSpeedOfTheWaterUpToAMost()
    {
        WaterWaves waves = WaveSet.MakeRipples(_look, 1);

        Highest(waves, 0).Should().Be(0);
        Highest(waves, 1).Should().BeInRange(0.5f * Ripple, Ripple);
        Highest(waves, 1.4f).Should().BeApproximately(1.96f * Highest(waves, 1), 1e-4f);
        Highest(waves, 20).Should().BeInRange(0.5f * RiverRipple.MostHeight, RiverRipple.MostHeight);
    }

    [Fact]
    public void TheWaterIsStillAtTheBanks()
    {
        WaterWaves waves = WaveSet.MakeRipples(_look, 1);

        for (int i = 0; i < 20; i++)
        {
            RiverRipple.Height(waves, Ripple, i * 0.3f, 1, 2, i).Should().Be(0);
            RiverRipple.Height(waves, Ripple, i * 0.3f, -1.1f, 2, i).Should().Be(0);
        }
    }

    [Fact]
    public void RipplesRunDownstreamSlowerThanTheWater()
    {
        WaterWaves waves = WaveSet.MakeRipples(_look, 2);

        float now = RiverRipple.Height(waves, Ripple, 5, 0, 2, 10);
        float later = RiverRipple.Height(waves, Ripple, 5 + (0.6f * 2 * 3), 0, 2, 13);

        later.Should().BeApproximately(now, 1e-3f);
    }

    private static float Highest(in WaterWaves waves, float speed)
    {
        float highest = 0;
        for (int i = 0; i < 4000; i++)
        {
            highest = MathF.Max(highest, RiverRipple.Height(waves, Ripple, i * 0.01f, 0, speed, 0));
        }

        return highest;
    }
}
