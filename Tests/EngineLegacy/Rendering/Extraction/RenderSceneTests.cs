using System.Numerics;

using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.GlobalIllumination;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Rendering.Tests.Extraction;

public sealed class RenderSceneTests
{
    private readonly RenderSceneTestsBuilder _builder = new();

    [Fact]
    public void ACopyHoldsEverythingTheSceneHolds()
    {
        RenderScene source = _builder.BuildFull();
        RenderScene copy = new();

        copy.CopyFrom(source);

        copy.Should().BeEquivalentTo(source);
    }

    [Fact]
    public void ACopyKeepsTheIndoorVolumesAndTheCutaway()
    {
        RenderScene source = _builder.BuildFull();
        RenderScene copy = new();

        copy.CopyFrom(source);

        copy.Indoors.Should().Equal(source.Indoors);
        copy.Cutaway.Should().Be(source.Cutaway);
    }

    [Fact]
    public void ACopyReplacesWhatTheSceneHeldBefore()
    {
        RenderScene copy = _builder.BuildFull();
        RenderScene empty = new();

        copy.CopyFrom(empty);

        copy.Should().BeEquivalentTo(empty);
    }
}
