using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using AwesomeAssertions;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Water.Looks;
using Straylight.Extensions.Water.Waves;
using Xunit;

namespace Straylight.Extensions.Water.Tests.Waves;

public sealed class WaveSetTests
{
    private readonly WaterLook _look = WaterLooks.Read("""{ "waves": { "wavelength": 8, "height": 0.6, "steepness": 0.8, "spread": 60, "seed": 3 } }""");

    [Fact]
    public void TheSameLookGivesTheSameWavesAndAnotherSeedOthers()
    {
        WaterWaves first = WaveSet.Make(_look, 30, 0.5f);
        WaterWaves second = WaveSet.Make(_look, 30, 0.5f);
        _look.Seed = 4;
        WaterWaves other = WaveSet.Make(_look, 30, 0.5f);

        BytesOf(second).Should().Equal(BytesOf(first));
        BytesOf(other).Should().NotEqual(BytesOf(first));
    }

    [Fact]
    public void TheWavesAreAsLongAndHighAsTheLookSaysTheLongestFirst()
    {
        WaterWaves waves = WaveSet.Make(_look, 0, 0.1f);

        for (int i = 0; i < WaterWaves.Count; i++)
        {
            float length = MathF.Tau / waves.Number.GetElement(i);
            length.Should().BeInRange(16 * MathF.Pow(2, -2 * (i + 1) / 8f), 16 * MathF.Pow(2, -2 * i / 8f));
        }

        float squares = Vector256.Sum(waves.Amplitude * waves.Amplitude);
        (2 * MathF.Sqrt(squares)).Should().BeApproximately(0.6f, 1e-4f);
        Vector256.Sum(waves.Steepness * waves.Number * waves.Amplitude).Should().BeApproximately(0.8f, 1e-4f);
    }

    [Theory]
    [InlineData(0, 0, -1)]
    [InlineData(90, 1, 0)]
    [InlineData(180, 0, 1)]
    public void TheLongestWaveRunsAlongTheHeadingTheWayACompassTurns(float heading, float x, float z)
    {
        WaterWaves waves = WaveSet.Make(_look, heading, 0.5f);

        waves.DirectionX.GetElement(0).Should().BeApproximately(x, 1e-5f);
        waves.DirectionZ.GetElement(0).Should().BeApproximately(z, 1e-5f);
        for (int i = 1; i < WaterWaves.Count; i++)
        {
            float along = (waves.DirectionX.GetElement(i) * x) + (waves.DirectionZ.GetElement(i) * z);
            along.Should().BeGreaterThanOrEqualTo(MathF.Cos(float.DegreesToRadians(30)) - 1e-5f);
        }
    }

    [Fact]
    public void AWaveShorterThanFourCellsOnlyTiltsTheSurface()
    {
        WaterWaves waves = WaveSet.Make(_look, 0, 2);

        for (int i = 0; i < WaterWaves.Count; i++)
        {
            float length = MathF.Tau / waves.Number.GetElement(i);
            waves.Geometric.GetElement(i).Should().Be(length >= 8 ? 1 : 0);
        }

        waves.Geometric.GetElement(0).Should().Be(1);
        waves.Geometric.GetElement(7).Should().Be(0);
    }

    [Fact]
    public void EveryWaveStandsWhereItStoodAfterThePeriod()
    {
        WaterWaves waves = WaveSet.Make(_look, 0, 0.5f);
        WaterWaves ripples = WaveSet.MakeRipples(_look, 1.7f);

        for (int i = 0; i < WaterWaves.Count; i++)
        {
            double turns = waves.Frequency.GetElement(i) * WaterWaves.Period / Math.Tau;
            (turns - Math.Round(turns)).Should().BeApproximately(0, 1e-3);
            turns = ripples.Frequency.GetElement(i) * WaterWaves.Period / Math.Tau;
            (turns - Math.Round(turns)).Should().BeApproximately(0, 1e-3);
        }
    }

    [Fact]
    public void FlatWaterHasNoWavesAndNothingThatIsNoNumber()
    {
        _look.Height = 0;

        WaterWaves waves = WaveSet.Make(_look, 0, 0.5f);

        waves.Amplitude.Should().Be(Vector256<float>.Zero);
        waves.Steepness.Should().Be(Vector256<float>.Zero);
    }

    private static byte[] BytesOf(WaterWaves waves)
    {
        return MemoryMarshal.AsBytes(new ReadOnlySpan<WaterWaves>(in waves)).ToArray();
    }
}
