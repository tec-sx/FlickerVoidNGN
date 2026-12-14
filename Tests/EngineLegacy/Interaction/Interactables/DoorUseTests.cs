using System.Numerics;

using FlickerVoid.EngineLegacy.Interaction.Interactables;

namespace FlickerVoid.EngineLegacy.Interaction.Tests.Interactables;

public sealed class DoorUseTests
{
    private readonly DoorUseTestsBuilder _builder = new();

    [Fact]
    public void ALeafIsTouchedAtItsHandle()
    {
        Vector3 handle = new(0.75f, 1, 0.03f);

        _builder.WithHandle(handle).Build();

        _builder.Use.Offset.Should().Be(handle);
        _builder.Use.Kind.Should().Be(InteractableKinds.Door);
    }

    [Fact]
    public void ALeafWithoutAHandleIsTouchedATenthInFromItsFreeEdge()
    {
        _builder.WithLeaf(new Vector3(1, 0.5f, 2), new Vector3(1, 0.5f, 3), 2.2f).Build();

        Vector3.Distance(_builder.Use.Offset, new Vector3(1, 1.6f, 2.9f)).Should().BeLessThan(1e-5f);
    }

    [Fact]
    public void ALeafFacesAcrossItselfAndIsUsedFromBothSides()
    {
        _builder.Build();

        MathF.Abs(_builder.Use.Face.Z).Should().BeApproximately(1, 1e-5f);
        _builder.Use.Face.X.Should().BeApproximately(0, 1e-5f);
        _builder.Use.Face.Y.Should().Be(0);
        _builder.Use.TwoSided.Should().BeTrue();
        _builder.Use.StandOn.Should().BeFalse();
    }

    [Theory]
    [InlineData(90, -1)]
    [InlineData(-90, 1)]
    public void ALeafSweepsTheSideItOpensTo(float degrees, float side)
    {
        _builder.Opening(degrees).Build();

        UseSweep sweep = _builder.Sweep;
        Vector3 swept = sweep.Front ? _builder.Use.Face : -_builder.Use.Face;
        swept.Z.Should().BeApproximately(side, 1e-5f, "turning +X about +Y by a positive angle takes its free edge toward -Z");
        sweep.Pivot.Should().Be(Vector3.Zero);
        sweep.Radius.Should().BeApproximately(0.9f, 1e-5f);
    }

    [Fact]
    public void ALeafMayBeTouchedAnywhereUpItsHeight()
    {
        _builder.Build();

        _builder.Use.Offset.Y.Should().BeApproximately(1, 1e-5f);
        _builder.Use.Span.Should().BeApproximately(1, 1e-5f);
    }
}
