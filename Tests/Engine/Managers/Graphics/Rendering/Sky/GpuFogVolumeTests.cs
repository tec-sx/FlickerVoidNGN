using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Sky;

using AwesomeAssertions;


namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Sky;

public sealed class GpuFogVolumeTests
{
    private readonly GpuFogVolumeTestsBuilder _builder = new GpuFogVolumeTestsBuilder();

    [Fact]
    public void TheBoxIsCentredOnTheVolumesPlace()
    {
        Vector3 place = new Vector3(1, 2, 3);

        GpuFogVolume record = _builder.Record(place, Vector3.Zero);

        record.Center.Should().Be(place);
        record.HalfY.Should().Be(1);
    }

    [Fact]
    public void TheNoiseDriftsAtTheVolumesOwnWindSpeedAndScale()
    {
        _builder.Volume.WindSpeed = 2;
        _builder.Volume.NoiseScale = 7;

        GpuFogVolume record = _builder.Record(Vector3.Zero, new Vector3(3, 0, 1));

        record.Drift.Should().Be(new Vector3(6, 0, 2));
        record.NoiseScale.Should().Be(7);
    }
}
