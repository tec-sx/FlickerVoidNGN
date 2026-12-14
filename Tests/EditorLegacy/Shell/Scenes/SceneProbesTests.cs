using FlickerVoid.EditorLegacy.Core.Scenes;
using FlickerVoid.EditorLegacy.Core.Tests.Scenes;
using FlickerVoid.EditorLegacy.Scenes;
using FlickerVoid.EngineLegacy.Rendering.GlobalIllumination;

namespace FlickerVoid.EditorLegacy.Tests.Scenes;

public sealed class SceneProbesTests : IDisposable
{
    private readonly SceneProbesTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void BakesEachVolumeIntoItsProbesFile()
    {
        _builder.WithGreenGlowingCube().WithVolume("Hall", "Hall.fvprobes");

        IReadOnlyList<string> baked = _builder.Bake();

        baked.Should().Equal("Hall.fvprobes");
        _builder.Scene.IsUnsaved.Should().BeFalse("the volumes already name their probes files");
        IrradianceProbes probes = _builder.LoadProbes("Hall.fvprobes");
        probes.CountX.Should().Be(SceneProbesTestsBuilder.ProbesPerAxis);
        IrradianceProbe probe = probes.Probes[0];
        probe.Green.X.Should().BeGreaterThan(probe.Red.X + 0.05f, "the probes see the cube glowing green");
    }

    [Fact]
    public void NamesTheProbesFileOfAVolumeWithoutOneAfterTheSceneAndTheVolume()
    {
        _builder.WithVolume("Hall", probes: null);

        IReadOnlyList<string> baked = _builder.Bake();

        baked.Should().Equal("Untitled.Hall.fvprobes");
        _builder.VolumeProbes("Hall").Should().Be("Untitled.Hall.fvprobes");
        _builder.Scene.IsUnsaved.Should().BeTrue("the scene must be saved to keep the name");
        _builder.LoadProbes("Untitled.Hall.fvprobes").CountY.Should().Be(SceneProbesTestsBuilder.ProbesPerAxis);
    }

    [Fact]
    public void BakesNothingWithoutVolumes()
    {
        IReadOnlyList<string> baked = _builder.Bake();

        baked.Should().BeEmpty();
    }
}
