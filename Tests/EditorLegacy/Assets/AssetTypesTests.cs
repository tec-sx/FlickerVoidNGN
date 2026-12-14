using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Audio.Serialization;
using FlickerVoid.EngineLegacy.Rendering.Moods;
using FlickerVoid.EngineLegacy.Rendering.Serialization;

namespace FlickerVoid.EditorLegacy.Assets.Tests;

public sealed class AssetTypesTests
{
    [Fact]
    public void GivesEachExtensionToOneType()
    {
        IEnumerable<AssetType> told = AssetTypes.Files.Where(static type => type != AssetTypes.Ambience);
        IEnumerable<string> extensions = told.SelectMany(static type => type.Extensions);

        extensions.Should().OnlyHaveUniqueItems(static extension => extension.ToLowerInvariant());
    }

    [Fact]
    public void WritesNewFilesOnlyOfTypesWithAnExtension()
    {
        IEnumerable<AssetType> made = AssetTypes.Files.Where(static type => type.New is not null);

        made.Should().OnlyContain(static type => type.Extensions.Count > 0);
    }

    [Fact]
    public void WritesANewMusicWithAGridAndANewAmbienceWithout()
    {
        string music = AssetTypes.Music.New!.Write(".schemas/data.schema.json");
        string ambience = AssetTypes.Ambience.New!.Write(".schemas/data.schema.json");

        MusicArrangement? readMusic = System.Text.Json.JsonSerializer.Deserialize(music, AudioJsonContext.Default.MusicArrangement);
        MusicArrangement? readAmbience = System.Text.Json.JsonSerializer.Deserialize(ambience, AudioJsonContext.Default.MusicArrangement);

        readMusic!.Tempo.Should().BeGreaterThan(0);
        readMusic.Bus.Should().Be(AudioBusType.Music);
        readAmbience!.Tempo.Should().Be(0);
        readAmbience.Bus.Should().Be(AudioBusType.Ambience);
        AssetTypes.Find("Music/Street.fvmusic").Should().BeSameAs(AssetTypes.Music, "the name alone can't tell an ambience");
    }

    [Fact]
    public void KnowsEnvironmentsAndLenses()
    {
        AssetTypes.Find("Street.fvenv").Should().BeSameAs(AssetTypes.Environment);
        AssetTypes.Find("Cameras/Main.fvlens").Should().BeSameAs(AssetTypes.Lens);
    }

    [Fact]
    public void WritesANewEnvironmentAndLensTheGameCanRead()
    {
        string environment = AssetTypes.Environment.New!.Write(".schemas/environment.schema.json");
        string lens = AssetTypes.Lens.New!.Write(".schemas/lens.schema.json");

        LightingEnvironment? readEnvironment = System.Text.Json.JsonSerializer.Deserialize(environment, RenderingJsonContext.Default.LightingEnvironment);
        CameraLens? readLens = System.Text.Json.JsonSerializer.Deserialize(lens, RenderingJsonContext.Default.CameraLens);

        readEnvironment!.Numbers.Should().BeEmpty();
        readLens.Should().NotBeNull();
        AssetTypes.Environment.New.Schema.Should().Be("environment");
        AssetTypes.Lens.New!.Schema.Should().Be("lens");
    }
}
