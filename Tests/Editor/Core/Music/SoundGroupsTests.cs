using System.Text.Json.Nodes;

using Straylight.Editor.Core.Music;
using Straylight.Editor.Music.Files;

namespace Straylight.Editor.Core.Tests.Music;

public sealed class SoundGroupsTests
{
    private static readonly Tag Bass = new("Sound.Bass");
    private static readonly Tag Drums = new("Sound.Drums");

    [Fact]
    public void ListsTheGroupsDeclaredUnderSoundWithHowManySoundsEachHolds()
    {
        SoundGroupsTestsBuilder builder = new();
        builder.WithGroups("Sound.Drums", "Sound.Bass", "Music.Street").WithFile("Music/HatsLoop.ogg").WithFile("Music/BassLoop.ogg");
        builder.WithSound("Music/BassLoop.slsound", """{ "files": [ "Music/BassLoop.ogg" ], "group": "Sound.Bass" }""");

        SoundGroups groups = builder.Build();

        groups.All.Should().Equal(Bass, Drums);
        groups.CountIn(Bass).Should().Be(1);
        groups.CountIn(Drums).Should().Be(0);
        groups.SoundsIn(Tag.None).Should().Equal(["Music/HatsLoop.ogg", "Music/BassLoop.ogg"], "a sound holding only the group of the file beside it is not listed");
        SoundGroups.NameOf(Bass).Should().Be("Bass");
    }

    [Fact]
    public void PutsASoundFileInAGroupThroughASoundWrittenBesideIt()
    {
        SoundGroupsTestsBuilder builder = new();
        builder.WithGroups("Sound.Bass").WithFile("Music/BassLoop.ogg");
        SoundGroups groups = builder.Build();

        groups.SetGroup(["Music/BassLoop.ogg"], Bass);

        JsonNode sound = JsonNode.Parse(builder.Files["Music/BassLoop.slsound"])!;
        sound["files"]!.AsArray().Select(file => file!.GetValue<string>()).Should().Equal("Music/BassLoop.ogg");
        sound["group"]!.GetValue<string>().Should().Be("Sound.Bass");
        sound["bus"]!.GetValue<string>().Should().Be("Music");
        sound["spatial"]!.GetValue<bool>().Should().BeFalse();
        groups.GroupOf("Music/BassLoop.ogg").Should().Be(Bass);
    }

    [Fact]
    public void ChangesTheGroupOfASoundWithCommentsAndKeepsThem()
    {
        const string bark = """{ "files": [ "Sounds/DogBark1.wav" ], /* far */ "gain": 0.50, "group": "Sound.Drums" }""";
        SoundGroupsTestsBuilder builder = new();
        builder.WithGroups("Sound.Bass", "Sound.Drums").WithFile("Sounds/DogBark1.wav").WithSound("Sounds/DogBark.slsound", bark);
        SoundGroups groups = builder.Build();

        groups.SetGroup(["Sounds/DogBark.slsound"], Bass);

        builder.Files["Sounds/DogBark.slsound"].Should().Be(bark.Replace("Sound.Drums", "Sound.Bass"));
    }

    [Fact]
    public void ChangesTheGroupOfASoundKeepingTheRestOfIt()
    {
        SoundGroupsTestsBuilder builder = new();
        builder.WithGroups("Sound.Bass", "Sound.Drums").WithFile("Sounds/DogBark1.wav");
        builder.WithSound("Sounds/DogBark.slsound", """{ "files": [ "Sounds/DogBark1.wav" ], "gain": 0.5, "group": "Sound.Drums" }""");
        SoundGroups groups = builder.Build();

        groups.SetGroup(["Sounds/DogBark1.wav"], Bass);

        JsonNode sound = JsonNode.Parse(builder.Files["Sounds/DogBark.slsound"])!;
        sound["group"]!.GetValue<string>().Should().Be("Sound.Bass");
        sound["gain"]!.GetValue<double>().Should().Be(0.5);
        groups.GroupOf("Sounds/DogBark.slsound").Should().Be(Bass);
        groups.GroupOf("Sounds/DogBark1.wav").Should().Be(Bass);
        builder.Files.Should().NotContainKey("Sounds/DogBark1.slsound");
    }

    [Fact]
    public void RemovesSeveralSoundsFromTheirGroupsAtOnce()
    {
        SoundGroupsTestsBuilder builder = new();
        builder.WithGroups("Sound.Bass").WithFile("Music/BassLoop.ogg").WithFile("Music/BassWalk.ogg");
        SoundGroups groups = builder.Build();
        groups.SetGroup(["Music/BassLoop.ogg", "Music/BassWalk.ogg"], Bass);

        groups.SetGroup(["Music/BassLoop.ogg", "Music/BassWalk.ogg"], Tag.None);

        groups.GroupOf("Music/BassLoop.ogg").Should().Be(Tag.None);
        groups.GroupOf("Music/BassWalk.ogg").Should().Be(Tag.None);
        JsonNode.Parse(builder.Files["Music/BassLoop.slsound"])!["group"].Should().BeNull();
        groups.CountIn(Bass).Should().Be(0);
    }

    [Fact]
    public void TicksAGroupAllTheSelectedSoundsAreInAndDashesOneSomeAreIn()
    {
        SoundGroupsTestsBuilder builder = new();
        builder.WithGroups("Sound.Bass", "Sound.Drums").WithFile("Music/BassLoop.ogg").WithFile("Music/BassWalk.ogg").WithFile("Music/DrumsLoop.ogg");
        SoundGroups groups = builder.Build();
        groups.SetGroup(["Music/BassLoop.ogg", "Music/BassWalk.ogg"], Bass);
        groups.SetGroup(["Music/DrumsLoop.ogg"], Drums);

        groups.TickOf(["Music/BassLoop.ogg", "Music/BassWalk.ogg"], Bass).Should().Be(GroupTick.All);
        groups.TickOf(["Music/BassLoop.ogg", "Music/DrumsLoop.ogg"], Bass).Should().Be(GroupTick.Some);
        groups.TickOf(["Music/BassLoop.ogg"], Drums).Should().Be(GroupTick.None);
    }

    [Fact]
    public void AddsAGroupAsATagUnderSound()
    {
        SoundGroupsTestsBuilder builder = new();
        SoundGroups groups = builder.Build();

        Tag added = groups.AddGroup(" Hats ");

        added.Should().Be(new Tag("Sound.Hats"));
        builder.Tags.Contains("Sound.Hats").Should().BeTrue();
        groups.All.Should().Equal(added);
        groups.AddGroup("  ").IsValid.Should().BeFalse();
    }

    [Fact]
    public void DeletesAGroupFromItsSoundsAndTheLayersSetToIt()
    {
        SoundGroupsTestsBuilder builder = new();
        builder.WithGroups("Sound.Bass").WithFile("Music/BassLoop.ogg");
        builder.Arrangement.Layers.Add(new MusicLayer { Name = "Bass", Group = Bass });
        SoundGroups groups = builder.Build();
        groups.SetGroup(["Music/BassLoop.ogg"], Bass);

        groups.LayersUsing(Bass, builder.Arrangement).Should().Equal("Bass");
        bool deleted = groups.DeleteGroup(Bass, builder.Arrangement, out string? why);

        deleted.Should().BeTrue(why);

        groups.All.Should().BeEmpty();
        groups.GroupOf("Music/BassLoop.ogg").Should().Be(Tag.None);
        builder.Arrangement.Layers[0].Group.Should().Be(Tag.None);
    }

    [Fact]
    public void RenamesAGroupInItsSoundsAndLayers()
    {
        SoundGroupsTestsBuilder builder = new();
        builder.WithGroups("Sound.Bass").WithFile("Music/BassLoop.ogg");
        builder.Arrangement.Layers.Add(new MusicLayer { Name = "Bass", Group = Bass });
        SoundGroups groups = builder.Build();
        groups.SetGroup(["Music/BassLoop.ogg"], Bass);

        bool renamed = groups.RenameGroup(Bass, "Low end", builder.Arrangement, out string? why);

        renamed.Should().BeTrue(why);
        Tag lowEnd = new("Sound.Low end");
        groups.All.Should().Equal(lowEnd);
        groups.GroupOf("Music/BassLoop.ogg").Should().Be(lowEnd);
        builder.Arrangement.Layers[0].Group.Should().Be(lowEnd);
    }

    [Fact]
    public void CountsTheClipsThatUseASoundOnOtherLayersAndInOtherArrangements()
    {
        SoundGroupsTestsBuilder builder = new();
        builder.WithFile("Music/BassLoop.ogg");
        builder.WithArrangement("Music/Hub.slmusic", """{ "layers": [ { "clips": [ { "sound": "Music/BassLoop.ogg" }, { "sound": "Music/Other.ogg" } ] } ] }""");
        builder.WithArrangement("Music/Street.slmusic", """{ "layers": [ { "clips": [ { "sound": "Music/BassLoop.ogg" } ] } ] }""");
        MusicLayer bass = new() { Clips = [new MusicClip { Sound = "Music/BassLoop.ogg" }] };
        MusicLayer drums = new() { Clips = [new MusicClip { Sound = "Music/BassLoop.ogg" }], Fills = [new MusicFill { Sound = "Music/BassLoop.ogg" }] };
        builder.Arrangement.Layers.AddRange([bass, drums]);
        SoundGroups groups = builder.Build();

        int clips = groups.CountClipsUsing("Music/BassLoop.ogg", builder.Arrangement, "Music/Street.slmusic", bass);

        clips.Should().Be(3);
    }
}
