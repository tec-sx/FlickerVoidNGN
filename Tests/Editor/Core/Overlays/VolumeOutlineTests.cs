using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Overlays;

namespace Straylight.Editor.Core.Tests.Overlays;

public sealed class VolumeOutlineTests
{
    private readonly VolumeOutlineTestsBuilder _builder = new VolumeOutlineTestsBuilder();

    [Fact]
    public void ReadsAVolumeBoxAsHalfItsSize()
    {
        JsonObject entry = _builder.Parse("{ \"volume\": { \"shape\": \"box\", \"size\": [4, 2, 6] }, \"fog\": {} }");

        VolumeOutline outline;
        bool found = VolumeOutline.TryRead(entry, out outline);

        found.Should().BeTrue();
        outline.IsBall.Should().BeFalse();
        outline.Half.Should().Be(new Vector3(2, 1, 3));
    }

    [Fact]
    public void ReadsAVolumeBallByItsWidth()
    {
        JsonObject entry = _builder.Parse("{ \"volume\": { \"shape\": \"ball\", \"size\": [3, 1, 3] } }");

        VolumeOutline outline;
        VolumeOutline.TryRead(entry, out outline);

        outline.IsBall.Should().BeTrue();
        outline.Half.X.Should().Be(1.5f);
    }

    [Fact]
    public void ReadsATriggersOwnBoxWhenItHasNoVolume()
    {
        JsonObject entry = _builder.Parse("{ \"trigger\": { \"shape\": { \"box\": [2, 1, 2] } } }");

        VolumeOutline outline;
        bool found = VolumeOutline.TryRead(entry, out outline);

        found.Should().BeTrue();
        outline.Half.Should().Be(new Vector3(2, 1, 2));
    }

    [Fact]
    public void FindsNoneWithoutAVolumeOrAShape()
    {
        JsonObject entry = _builder.Parse("{ \"pointLight\": {} }");

        VolumeOutline outline;
        bool found = VolumeOutline.TryRead(entry, out outline);

        found.Should().BeFalse();
    }
}
