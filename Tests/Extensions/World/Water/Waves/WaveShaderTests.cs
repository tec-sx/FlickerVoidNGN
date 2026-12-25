using System.Numerics;
using AwesomeAssertions;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Water.Looks;
using Straylight.Extensions.Water.Waves;
using Xunit;

namespace Straylight.Extensions.Water.Tests.Waves;

/// <summary>The surface the shaders draw is the one the processor answers with: floats would sink into it else.</summary>
public sealed class WaveShaderTests : IDisposable
{
    private const int Places = 200;

    private readonly WaveShaderTestsBuilder _builder = new WaveShaderTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData("CalmLake")]
    [InlineData("GreySea")]
    public void TheDrawnSurfaceIsTheOneAsked(string name)
    {
        WaterWaves waves = WaveSet.Make(WaterLooks.AsBuilt(name), 65, 0.5f);
        Vector4[] asked = new Vector4[Places * 2];
        for (int i = 0; i < Places; i++)
        {
            asked[i * 2] = new Vector4((i % 20) * 3.7f - 40, (i / 20) * 5.1f - 20, i * 0.83f, (i % 5) * 0.25f);
        }

        Vector4[] drawn = _builder.Run(waves, asked);

        for (int i = 0; i < Places; i++)
        {
            Vector4 at = asked[i * 2];
            WavePoint point = WaveFunction.Move(waves, at.W, new Vector2(at.X, at.Y), at.Z, 0);
            Vector4 first = drawn[i * 2];
            Vector4 second = drawn[(i * 2) + 1];
            Vector3.Distance(new Vector3(first.X, first.Y, first.Z), point.Offset).Should().BeLessThan(0.002f);
            first.W.Should().BeApproximately(point.Area, 0.002f);
            Vector3.Distance(new Vector3(second.X, second.Y, second.Z), point.Normal).Should().BeLessThan(0.002f);
        }
    }

    [Fact]
    public void TheDrawnRiverIsTheOneAsked()
    {
        WaterLook look = WaterLooks.AsBuilt("MountainRiver");
        WaterWaves waves = WaveSet.MakeRipples(look, 1.5f);
        Vector4[] asked = new Vector4[Places * 2];
        for (int i = 0; i < Places; i++)
        {
            asked[i * 2] = new Vector4(0, 0, i * 0.61f, 1);
            asked[(i * 2) + 1] = new Vector4(i * 0.9f, (i % 9 * 0.25f) - 1, i % 7 * 0.4f, look.Values.Ripple);
        }

        Vector4[] drawn = _builder.Run(waves, asked);

        for (int i = 0; i < Places; i++)
        {
            Vector4 at = asked[(i * 2) + 1];
            float height = RiverRipple.Height(waves, at.W, at.X, at.Y, at.Z, asked[i * 2].Z);
            drawn[(i * 2) + 1].W.Should().BeApproximately(height, 0.001f);
        }
    }
}
