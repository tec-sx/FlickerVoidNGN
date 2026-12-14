using FlickerVoid.EditorLegacy.Assets.Clips;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Clips;

public sealed class ClipCompressionViewModelTests : IDisposable
{
    private readonly ClipToolViewModelTestsBuilder _builder = new();

    [Fact]
    public void ThePresetsListAfterTheSourceWithTheirSizesRatiosErrorsAndClips()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().WithPreset("Presets/Hands.fvcompression", """{ "largestError": 0.5, "appliesTo": ["Animations/Hero"] }""").Open();

        ClipCompressionViewModel dock = _builder.OpenCompression(clip);

        dock.Rows.Select(static row => row.Name).Should().Equal("Source", "Body", "Fine", "Crowd", "Hands");
        ClipPresetRow source = dock.Rows[0];
        source.Size.Should().Be("7.1 KB");
        source.Ratio.Should().Be("1.0 ×");
        source.Error.Should().BeEmpty();
        ClipPresetRow body = dock.Rows[1];
        body.Ratio.Should().EndWith(" ×");
        body.Error.Should().EndWith(" at hand");
        body.Clips.Should().Be(0);
        dock.Rows[4].Clips.Should().Be(1, "the door opening names none, so the preset that applies to its folder compresses it");
        dock.Selected.Should().BeSameAs(dock.Rows[4], "the preset the clip is built with is chosen first");
    }

    [Fact]
    public void TheChosenPresetsJointsShowTheirErrorLargestFirst()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();
        ClipCompressionViewModel dock = _builder.OpenCompression(clip);

        dock.Selected = dock.Rows[3];

        dock.Joints.First().Name.Should().Be("hand");
        dock.Joints.First().Errors.Should().HaveCount(61);
        dock.Largest.Should().HaveCount(61);
        dock.Joints.Select(static joint => joint.Largest).Should().BeInDescendingOrder();
    }

    [Fact]
    public void UsingAPresetForTheClipWritesItIntoTheClipsFile()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().WithPreset("Presets/Hands.fvcompression", "{}").Open();
        ClipCompressionViewModel dock = _builder.OpenCompression(clip);

        dock.Selected = dock.Rows.Single(static row => row.Name == "Hands");
        dock.UseCommand.Execute(null);

        _builder.Open().Compression.Should().Be("Presets/Hands.fvcompression");
        dock.Rows.Single(static row => row.Name == "Hands").Clips.Should().Be(1);
    }

    [Fact]
    public void AddingAPresetWritesANewPresetFileBesideTheClipAndChoosesIt()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();
        ClipCompressionViewModel dock = _builder.OpenCompression(clip);
        string folder = clip.Path[..clip.Path.LastIndexOf('/')];

        dock.AddPresetCommand.Execute(null);
        dock.AddPresetCommand.Execute(null);

        dock.Rows.Select(static row => row.Preset).Should().Contain([$"{folder}/Preset.fvcompression", $"{folder}/Preset 2.fvcompression"]);
        dock.Selected!.Name.Should().Be("Preset 2");
        File.ReadAllText(_builder.Disk.GetFullPath($"{folder}/Preset 2.fvcompression")).Should().Contain("\"largestError\": 1");
    }

    [Fact]
    public void APresetsMasksLoosenTheToleranceOnTheirSkeletonsJoints()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().WithPreset("Presets/Tight.fvcompression", "{}").WithPreset("Presets/Loose.fvcompression", """{ "masks": { "Arm": 50 } }""").Open();
        ClipCompressionViewModel dock = _builder.OpenCompression(clip, static mask => mask == "Arm" ? ["arm", "hand"] : []);

        ClipPresetRow tight = dock.Rows.Single(static row => row.Name == "Tight");
        ClipPresetRow loose = dock.Rows.Single(static row => row.Name == "Loose");

        dock.FindMeasure(loose.Preset)!.Size.Should().BeLessThan(dock.FindMeasure(tight.Preset)!.Size);
    }

    public void Dispose() => _builder.Dispose();
}
