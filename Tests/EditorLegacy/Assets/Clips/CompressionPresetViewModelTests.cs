using System.Text.Json;

using FlickerVoid.EditorLegacy.Assets.Clips;
using FlickerVoid.EngineLegacy.Animation.Compression;
using FlickerVoid.EngineLegacy.Animation.Serialization;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Clips;

public sealed class CompressionPresetViewModelTests : IDisposable
{
    private const string Hands = "Presets/Hands.fvcompression";

    private readonly ClipToolViewModelTestsBuilder _builder = new();

    [Fact]
    public void APresetFilesValuesShowAndEachEditIsWrittenToIt()
    {
        _builder.WithPreset(Hands, """{ "largestError": 0.5, "masks": { "Hands": 0.25 }, "rate": 30, "appliesTo": ["Animations/Hero"] }""");
        CompressionPresetViewModel preset = _builder.OpenPreset(Hands);

        preset.Name.Should().Be("Hands");
        preset.IsReadOnly.Should().BeFalse();
        preset.LargestError.Should().Be(0.5);
        preset.Masks.Select(static mask => (mask.Name, mask.Multiplier)).Should().Equal(("Hands", 0.25));
        preset.RateIndex.Should().Be(1);
        preset.AppliesTo.Should().Equal("Animations/Hero");

        preset.LargestError = 2;
        preset.RateIndex = 2;
        preset.Masks[0].Multiplier = 0.5;
        preset.AddMaskCommand.Execute("Feet");
        preset.RemoveAppliesToCommand.Execute("Animations/Hero");
        preset.AddAppliesToCommand.Execute("Locomotion");
        preset.DropConstant = false;
        preset.CurvesIndex = 1;

        CompressionPresetFile file = Read(Hands);
        file.LargestError.Should().Be(2);
        file.Rate.Should().Be(15);
        file.Masks.Should().BeEquivalentTo(new Dictionary<string, float> { ["Hands"] = 0.5f, ["Feet"] = 1 });
        file.AppliesTo.Should().Equal("Locomotion");
        file.DropConstant.Should().BeFalse();
        file.Curves.Should().Be(CurveKeeping.Reduce);
        preset.CurvesIndex.Should().Be(1);
        preset.Masks.Select(static mask => mask.Name).Should().Equal("Hands", "Feet");
    }

    [Fact]
    public void AnEnginePresetShowsItsValuesAndCantBeEdited()
    {
        CompressionPresetViewModel preset = CompressionPresetViewModel.ForEngine(CompressionSettings.Fine);

        preset.Name.Should().Be("Fine");
        preset.IsReadOnly.Should().BeTrue();
        preset.LargestError.Should().Be(0.25);
        preset.MeasuredAt.Should().Be(3);
        preset.RateIndex.Should().Be(0);
    }

    [Fact]
    public void TheDocksChosenPresetIsEditedAndTheDockMeasuresAgain()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().WithPreset(Hands, "{}").Open();
        ClipCompressionViewModel dock = _builder.OpenCompression(clip);
        dock.Selected = dock.Rows.Single(static row => row.Name == "Hands");
        string before = dock.Selected.Size;

        dock.Preset!.LargestError = 20;

        dock.Selected!.Name.Should().Be("Hands");
        dock.Selected.Size.Should().NotBe(before, "a looser tolerance keeps fewer keys");
        dock.KeysText.Should().Contain(" of ");
        dock.StillText.Should().EndWith(" joints");
    }

    public void Dispose() => _builder.Dispose();

    private CompressionPresetFile Read(string path)
    {
        byte[] bytes = _builder.Content.Read(path);
        return JsonSerializer.Deserialize(bytes, AnimationJsonContext.Default.CompressionPresetFile)!;
    }
}
