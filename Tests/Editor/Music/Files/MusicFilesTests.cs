using System.Text.Json.Nodes;

using Straylight.Editor.Music.Files;
using Straylight.Engine.Managers.Sound;

namespace Straylight.Editor.Tests.Music.Files;

public sealed class MusicFilesTests
{
    private readonly MusicFilesTestsBuilder _builder = new MusicFilesTestsBuilder();

    [Fact]
    public void ReadsTheGamesMusicFileWithItsScatterGathered()
    {
        MusicArrangement yard = MusicFiles.Read(_builder.ReadYard());

        yard.Tempo.Should().Be(0);
        yard.Bus.Should().Be(AudioBusType.Ambience);
        yard.Layers.Should().HaveCount(2);
        MusicLayer birds = yard.Layers[1];
        birds.Scatters.Should().BeTrue();
        birds.ScatterSounds.Should().Equal("Sounds/Chirp.slsound");
        birds.ScatterSeed.Should().Be(5);
        birds.EveryMin.Should().Be(1.5f);
        birds.EveryMax.Should().Be(4);
        birds.NearDistance.Should().Be(4);
        birds.FarDistance.Should().Be(12);
        yard.Layers[0].Scatters.Should().BeFalse();
    }

    [Fact]
    public void WritesTheFileAsTheGameReadsItAndReadsItBackTheSame()
    {
        MusicArrangement yard = MusicFiles.Read(_builder.ReadYard());

        byte[] written = MusicFiles.Write(yard);
        JsonNode file = MusicFilesTestsBuilder.Parse(written);
        MusicArrangement again = MusicFiles.Read(written);

        file["bus"]!.GetValue<string>().Should().Be("ambience");
        JsonObject scatter = file["layers"]![1]!["scatter"]!.AsObject();
        scatter["sounds"]![0]!.GetValue<string>().Should().Be("Sounds/Chirp.slsound");
        scatter["near"]!.GetValue<double>().Should().Be(4);
        file["layers"]![1]!.AsObject().ContainsKey("scatterSounds").Should().BeFalse("the scatter is one object in the file");
        file["layers"]![0]!["scatter"].Should().BeNull();
        MusicFiles.Write(again).Should().Equal(written);
    }

    [Fact]
    public void KeepsTheEditorsOwnKeysAndWritesShotBlocksAsBars()
    {
        MusicArrangement street = new MusicArrangement { Tempo = 96 };
        street.Layers.Add(new MusicLayer { Name = "Drums", Icon = "Drum", Group = new Tag("Sound.Drums") });
        street.Shots.Add(new MusicShot { Name = "Stinger", Blocks = [new MusicShotBlock { Bar = 3 }, new MusicShotBlock { Bar = 7 }] });

        JsonNode file = MusicFilesTestsBuilder.Parse(MusicFiles.Write(street));
        MusicArrangement again = MusicFiles.Read(MusicFiles.Write(street));

        file["layers"]![0]!["icon"]!.GetValue<string>().Should().Be("Drum");
        file["layers"]![0]!["group"]!.GetValue<string>().Should().Be("Sound.Drums");
        file["shots"]![0]!["blocks"]!.AsArray().Select(block => block!.GetValue<double>()).Should().Equal(3, 7);
        again.Layers[0].Group.Name.Should().Be("Sound.Drums");
        again.Shots[0].Blocks.Select(block => block.Bar).Should().Equal(3, 7);
    }

    [Fact]
    public void ReadsAndWritesTheMixAsTheGameDoes()
    {
        MixSet mix = MixSet.Default();

        byte[] written = MusicFiles.WriteMix(mix);
        JsonNode file = MusicFilesTestsBuilder.Parse(written);
        MixSet again = MusicFiles.ReadMix(written);

        file["states"]![0]!["name"]!.GetValue<string>().Should().Be("Mix.Indoors");
        file["states"]![0]!["ducks"]![0]!["bus"]!.GetValue<string>().Should().Be("ambience");
        again.States.Select(state => state.Name).Should().Equal("Mix.Indoors", "Mix.Paused");
        again.States[0].Ducks[0].Cutoff.Should().Be(1200);
    }
}
