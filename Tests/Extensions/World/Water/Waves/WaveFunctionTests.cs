using System.Numerics;
using System.Runtime.Intrinsics;
using AwesomeAssertions;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Water.Looks;
using Straylight.Extensions.Water.Waves;
using Straylight.Tests;
using Xunit;

namespace Straylight.Extensions.Water.Tests.Waves;

public sealed class WaveFunctionTests
{
    [Fact]
    public void AShareOfNothingIsFlatWaterFacingUp()
    {
        WaterWaves waves = WaveSet.Make(WaterLooks.AsBuilt("GreySea"), 20, 0.5f);

        WavePoint point = WaveFunction.Move(waves, 0, new Vector2(3, 4), 12, 0);

        point.Offset.Should().Be(Vector3.Zero);
        point.Normal.Should().Be(Vector3.UnitY);
        point.Area.Should().Be(1);
    }

    [Fact]
    public void WithoutSteepnessTheSurfaceIsAPlainSumOfWaves()
    {
        WaterLook look = WaterLooks.Read("""{ "waves": { "wavelength": 6, "height": 0.8, "steepness": 0 } }""");
        WaterWaves waves = WaveSet.Make(look, 70, 0.25f);

        WavePoint point = WaveFunction.Over(waves, 0.7f, new Vector2(12, -7), 31, 0);

        double height = 0;
        for (int i = 0; i < WaterWaves.Count; i++)
        {
            double along = (waves.DirectionX.GetElement(i) * 12) - (waves.DirectionZ.GetElement(i) * 7);
            height += 0.7 * waves.Amplitude.GetElement(i) * Math.Cos((waves.Number.GetElement(i) * along) - (waves.Frequency.GetElement(i) * 31) + waves.Phase.GetElement(i));
        }

        point.Offset.X.Should().Be(0);
        point.Offset.Y.Should().BeApproximately((float)height, 1e-4f);
    }

    [Theory]
    [InlineData("CalmLake")]
    [InlineData("MountainRiver")]
    [InlineData("GreySea")]
    [InlineData("CityCanal")]
    [InlineData("Sewage")]
    [InlineData("Swamp")]
    public void TheHeightOverAPlaceIsThatOfTheWaterMovedThere(string name)
    {
        WaterWaves waves = WaveSet.Make(WaterLooks.AsBuilt(name), 40, 0.25f);

        float worst = 0;
        for (int i = 0; i < 400; i++)
        {
            Vector2 place = new Vector2((i % 20) * 1.7f, (i / 20) * 1.3f);
            float time = i * 0.37f;
            Vector2 rest = place;
            for (int step = 0; step < 60; step++)
            {
                WavePoint moved = WaveFunction.Move(waves, 1, rest, time, 0);
                rest = place - new Vector2(moved.Offset.X, moved.Offset.Z);
            }

            float exact = WaveFunction.Move(waves, 1, rest, time, 0).Offset.Y;
            float found = WaveFunction.Over(waves, 1, place, time, 0).Offset.Y;
            worst = MathF.Max(worst, MathF.Abs(found - exact));
        }

        worst.Should().BeLessThan(0.02f);
    }

    [Fact]
    public void TheNormalIsThatOfTheMovedSurface()
    {
        WaterWaves waves = WaveSet.Make(WaterLooks.AsBuilt("GreySea"), 0, 0.5f);
        const float Step = 0.01f;

        for (int i = 0; i < 50; i++)
        {
            Vector2 rest = new Vector2(i * 1.1f, i * -0.6f);
            Vector3 right = Place(waves, rest + new Vector2(Step, 0), i) - Place(waves, rest - new Vector2(Step, 0), i);
            Vector3 forward = Place(waves, rest + new Vector2(0, Step), i) - Place(waves, rest - new Vector2(0, Step), i);
            Vector3 normal = Vector3.Normalize(Vector3.Cross(forward, right));
            float area = Vector3.Cross(forward, right).Y / (4 * Step * Step);

            WavePoint point = WaveFunction.Move(waves, 1, rest, i, 0);

            Vector3.Distance(point.Normal, normal).Should().BeLessThan(0.04f);
            point.Area.Should().BeApproximately(area, 0.02f);
        }
    }

    [Fact]
    public void ASteepCrestFolds()
    {
        WaterLook look = WaterLooks.Read("""{ "waves": { "wavelength": 10, "height": 1, "steepness": 0.9, "spread": 0 } }""");
        WaterWaves waves = WaveSet.Make(look, 0, 0.25f);

        float least = 1;
        for (int i = 0; i < 40000; i++)
        {
            least = MathF.Min(least, WaveFunction.Move(waves, 1, new Vector2(0, i * 0.1f), 5, 0).Area);
        }

        least.Should().BeInRange(0, 0.65f);
    }

    [Fact]
    public void WhatIsLongDoesNotFeelWavesShorterThanTwiceItsLength()
    {
        WaterWaves waves = WaveSet.Make(WaterLooks.AsBuilt("CalmLake"), 0, 0.1f);

        WavePoint boat = WaveFunction.Over(waves, 1, new Vector2(2, 3), 4, 8);
        WavePoint cork = WaveFunction.Over(waves, 1, new Vector2(2, 3), 4, 0.1f);

        boat.Offset.Should().Be(Vector3.Zero);
        cork.Offset.Y.Should().NotBe(0);
    }

    [Fact]
    public void WavesRiseWithTheWindAndWithTheDepth()
    {
        WaveFunction.WindShare(0.25f, 10, 0).Should().Be(0.25f);
        WaveFunction.WindShare(0.25f, 10, 5).Should().Be(0.625f);
        WaveFunction.WindShare(0.25f, 10, 30).Should().Be(1);
        WaveFunction.DepthShare(-1, 2).Should().Be(0);
        WaveFunction.DepthShare(0, 2).Should().Be(0);
        WaveFunction.DepthShare(1, 2).Should().Be(0.5f);
        WaveFunction.DepthShare(2, 2).Should().Be(1);
        WaveFunction.DepthShare(60, 2).Should().Be(1);
    }

    [Fact]
    public void AfterDaysOfPlayTheWavesStillRunSmoothly()
    {
        WaterWaves waves = WaveSet.Make(WaterLooks.AsBuilt("CityCanal"), 0, 0.1f);
        const double Days = 1_000_000;

        float first = WaveFunction.Move(waves, 1, Vector2.Zero, WaveFunction.ToWaveTime(Days), 0).Offset.Y;
        float next = WaveFunction.Move(waves, 1, Vector2.Zero, WaveFunction.ToWaveTime(Days + 0.001), 0).Offset.Y;
        float turned = WaveFunction.Move(waves, 1, Vector2.Zero, WaveFunction.ToWaveTime(Days + WaterWaves.Period), 0).Offset.Y;

        next.Should().NotBe(first).And.BeApproximately(first, 1e-3f);
        turned.Should().BeApproximately(first, 1e-4f);
    }

    [Fact]
    public void AskingForTheSurfaceMakesNothing()
    {
        WaterWaves waves = WaveSet.Make(WaterLooks.AsBuilt("GreySea"), 0, 0.5f);
        float sum = 0;

        long made = Allocations.Least(() =>
        {
            for (int i = 0; i < 1000; i++)
            {
                sum += WaveFunction.Over(waves, 1, new Vector2(i, i), i, 1).Offset.Y;
            }
        });

        made.Should().Be(0);
        sum.Should().NotBe(0);
    }

    private static Vector3 Place(in WaterWaves waves, Vector2 rest, float time)
    {
        return new Vector3(rest.X, 0, rest.Y) + WaveFunction.Move(waves, 1, rest, time, 0).Offset;
    }
}
