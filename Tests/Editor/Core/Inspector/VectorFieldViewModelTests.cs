using System.Numerics;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Tests.Inspector;

public sealed class VectorFieldViewModelTests
{
    private readonly VectorFieldViewModelTestsBuilder _builder = new VectorFieldViewModelTestsBuilder();

    [Fact]
    public void LinkingKeepsTheSignedRatioAcrossZeroAndUnlinkingStopsIt()
    {
        VectorFieldViewModel scale = _builder.Build(new Vector3(1, 2, -1));
        scale.HasLink.Should().BeTrue();
        scale.IsLinked = true;
        scale.Y.Should().Be(2);
        scale.X = 0;
        scale.Y.Should().Be(0);
        scale.X = 2;
        scale.Y.Should().Be(4);
        scale.Z.Should().Be(-2);
        scale.IsLinked = false;
        scale.Y = 1;
        scale.X.Should().Be(2);
        scale.Z.Should().Be(-2);
    }

    [Fact]
    public void ZeroDriversAreFiniteAndOtherAxesNeverJumpOnLink()
    {
        VectorFieldViewModel scale = _builder.Build(new Vector3(0, 2, 4));
        scale.IsLinked = true;
        scale.X = 1;
        scale.Y.Should().Be(2);
        scale.Z.Should().Be(4);
        scale.Y = 4;
        scale.X.Should().Be(2);
        scale.Z.Should().Be(8);
        scale = _builder.Build(Vector3.Zero);
        scale.IsLinked = true;
        scale.Z = 3;
        scale.X.Should().Be(3);
        scale.Y.Should().Be(3);
    }
}
