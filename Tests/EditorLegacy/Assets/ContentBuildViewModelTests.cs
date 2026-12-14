using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Assets.Tests;

public sealed class ContentBuildViewModelTests : IDisposable
{
    private readonly ContentBuildViewModelTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void SaysNothingWhileTheBuilderIsIdle()
    {
        ContentBuildViewModel build = _builder.Build();

        build.HasLine.Should().BeFalse();
    }

    [Fact]
    public void SaysWhichFileIsBuildingAndHowFarThrough()
    {
        ContentBuildViewModel build = _builder.Build();

        _builder.WriteStatus(new ContentBuildStatus("Characters/FV_Base.glb", 0, 2, []));

        build.Line.Should().Be("Building FV_Base.glb · 1 of 2");
        build.HasFailed.Should().BeFalse();
    }

    [Fact]
    public void SaysWhatFailedOnceTheBuildEnds()
    {
        ContentBuildViewModel build = _builder.Build();

        _builder.WriteStatus(new ContentBuildStatus(null, 0, 0, [new ContentBuildProblem("Characters/FV_Base.glb", "Out of memory.")]));

        build.Line.Should().Be("Build failed: FV_Base.glb");
        build.HasFailed.Should().BeTrue();
        build.Details.Should().Be("Characters/FV_Base.glb: Out of memory.");
    }
}
