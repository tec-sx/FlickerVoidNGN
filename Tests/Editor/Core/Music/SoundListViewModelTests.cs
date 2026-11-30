using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Editor.Core.Tests.Music;

public sealed class SoundListViewModelTests
{
    [Fact]
    public void ListsEachSoundWithItsBarsAtTheTempoOrTheTempoItsLengthSays()
    {
        SoundListViewModelTestsBuilder builder = new();
        builder.WithSound("Music/BassLoop.wav", 4, 96).WithSound("Music/DrumsFillIn.wav", 1, 96).WithSound("Music/GarageJam.wav", 4, 87.4);
        builder.Sounds.Add("Sounds/KeyFound.fvsound");
        builder.Arrangements.Add("Music/Hub.fvmusic");

        SoundListViewModel list = builder.Build();

        list.Sounds.Select(sound => (sound.Name, sound.Detail)).Should().Equal(
            ("BassLoop", "4 bars · 96"),
            ("DrumsFillIn", "1 bar · 96"),
            ("GarageJam", "87.4 → 96"),
            ("KeyFound", "sound"));
        list.Arrangements.Select(arrangement => arrangement.Name).Should().Equal("Hub");
    }

    [Fact]
    public void CallsAFileFarFromAnyWholeNumberOfBarsAStinger()
    {
        SoundListViewModelTestsBuilder builder = new();
        builder.WithSound("Music/KeyFound.wav", 1, 120).WithSound("Sounds/DogBark1.wav", 1, 480);

        SoundListViewModel list = builder.Build();

        list.Sounds.Select(sound => sound.Detail).Should().Equal("stinger", "stinger");
        list.Sounds.Select(sound => sound.IsStretched).Should().Equal(false, false);
    }

    [Fact]
    public void MarksASoundStretchedToTheTempo()
    {
        SoundListViewModelTestsBuilder builder = new();
        builder.WithSound("Music/BassLoop.wav", 4, 96).WithSound("Music/GarageJam.wav", 4, 87.4);

        SoundListViewModel list = builder.Build();

        list.Sounds.Select(sound => sound.IsStretched).Should().Equal(false, true);
    }

    [Fact]
    public void SearchesBothListsByName()
    {
        SoundListViewModelTestsBuilder builder = new();
        builder.Sounds.AddRange(["Music/BassLoop.wav", "Music/DrumsLoop.wav"]);
        builder.Arrangements.AddRange(["Music/Hub.fvmusic", "Music/Street.fvmusic"]);
        SoundListViewModel list = builder.Build();

        list.Search = "bass";

        list.Sounds.Select(sound => sound.Name).Should().Equal("BassLoop");
        list.Arrangements.Should().BeEmpty();
    }

    [Fact]
    public void ShowsAPillForEveryGroupWithItsCountAndEachSoundsGroup()
    {
        SoundListViewModelTestsBuilder builder = new();
        builder.Groups.WithGroups("Sound.Bass", "Sound.Drums");
        builder.WithSound("Music/BassLoop.wav", 4, 96).WithSound("Music/BassWalk.wav", 4, 96).WithSound("Music/DrumsLoop.wav", 2, 96).WithSound("Music/Pad.wav", 8, 96);
        builder.Arrangement.Layers.AddRange([new MusicLayer { Name = "Drums" }, new MusicLayer { Name = "Bass", Group = new Tag("Sound.Bass") }]);
        SoundListViewModel list = builder.Build();

        builder.SoundGroups.SetGroup(["Music/BassLoop.wav", "Music/BassWalk.wav"], new Tag("Sound.Bass"));

        list.Pills.Select(pill => (pill.Name, pill.Count, pill.IsSelected)).Should().Equal(("All", 4, true), ("Bass", 2, false), ("Drums", 0, false));
        list.Sounds.Select(sound => (sound.Name, sound.Group)).Should().Equal(("BassLoop", "Bass"), ("BassWalk", "Bass"), ("DrumsLoop", ""), ("Pad", ""));
        list.Sounds.Select(sound => sound.Detail).Should().Equal(["4 bars", "4 bars", "2 bars · 96", "8 bars · 96"], "a row with its group's chip leaves the tempo out, as the designs do");
        list.Sounds.Select(sound => sound.TintKey).Should().Equal(["EditorTrack2", "EditorTrack2", "EditorTrack1", "EditorTrack1"], "a sound takes the colour of the layer that picks from its group");
    }

    [Fact]
    public void ShowsOnlyAGroupsSoundsWhenItsPillIsPicked()
    {
        SoundListViewModelTestsBuilder builder = new();
        builder.Groups.WithGroups("Sound.Bass");
        builder.Sounds.AddRange(["Music/BassLoop.wav", "Music/DrumsLoop.wav"]);
        SoundListViewModel list = builder.Build();
        builder.SoundGroups.SetGroup(["Music/BassLoop.wav"], new Tag("Sound.Bass"));

        list.ShowGroup(list.Pills[1]);
        list.SelectedPaths = ["Music/BassLoop.wav"];

        list.Sounds.Select(sound => sound.Name).Should().Equal("BassLoop");
        list.Pills.Select(pill => pill.IsSelected).Should().Equal(false, true);
        list.Hint.Should().Be("Showing the group Bass. 1 selected: Ctrl or Shift click picks several. Right-click a pill to rename or delete its group.");
    }

    [Fact]
    public void TicksInTheMenuTheGroupAllPickedSoundsAreInAndDashesOneSomeAreIn()
    {
        SoundListViewModelTestsBuilder builder = new();
        builder.Groups.WithGroups("Sound.Bass", "Sound.Fills", "Sound.Hats");
        builder.Sounds.AddRange(["Music/BassLoop.wav", "Music/BassWalk.wav", "Music/BassBreak.wav"]);
        SoundListViewModel list = builder.Build();
        builder.SoundGroups.SetGroup(["Music/BassLoop.wav", "Music/BassWalk.wav"], new Tag("Sound.Bass"));
        builder.SoundGroups.SetGroup(["Music/BassBreak.wav"], new Tag("Sound.Fills"));

        IReadOnlyList<GroupMenuItem> menu = list.MenuFor(["Music/BassLoop.wav", "Music/BassWalk.wav", "Music/BassBreak.wav"]);

        menu.Select(item => (item.Name, item.Tick, item.Note)).Should().Equal(
            ("Bass", GroupTick.Some, "2 of 3"),
            ("Fills", GroupTick.Some, "1 of 3"),
            ("Hats", GroupTick.None, ""));
        list.MenuFor(["Music/BassLoop.wav", "Music/BassWalk.wav"])[0].Should().Be(new GroupMenuItem(new Tag("Sound.Bass"), "Bass", GroupTick.All, "all 2"));
    }

    [Fact]
    public void LoopsALoopUntilItIsStoppedShowingHowFarItHasPlayedAndPulsingOnTheBeat()
    {
        using SoundListViewModelTestsBuilder builder = new();
        builder.Arrangement.Tempo = 240;
        builder.WithPlayable("Music/Loop.wav", 1);
        SoundListViewModel list = builder.Build();
        SoundItem loop = list.Sounds[0];

        list.TogglePlay(loop);
        SoundListViewModelTestsBuilder.Pump(list, 150);
        list.Tick(TimeSpan.FromSeconds(0.125));

        loop.IsPlaying.Should().BeTrue("a loop plays on past its end until it is stopped");
        loop.Progress.Should().BeApproximately(0.625, 0.01, "it is five eighths into its second pass");
        loop.Pulse.Should().BeApproximately(0.775, 0.01, "it is half a beat on from the last");
        list.TogglePlay(loop);
        loop.IsPlaying.Should().BeFalse();
        loop.Progress.Should().Be(0);
    }

    [Fact]
    public void PlaysAStingerOnceAndStopsByItself()
    {
        using SoundListViewModelTestsBuilder builder = new();
        builder.Arrangement.Tempo = 240;
        builder.WithPlayable("Music/Hit.wav", 0.3);
        SoundListViewModel list = builder.Build();
        SoundItem hit = list.Sounds[0];

        list.TogglePlay(hit);
        hit.IsPlaying.Should().BeTrue();
        SoundListViewModelTestsBuilder.PumpUntil(list, () => !hit.IsPlaying, TimeSpan.FromSeconds(5));

        hit.Detail.Should().Be("stinger");
        hit.IsPlaying.Should().BeFalse("a stinger plays once");
        hit.Progress.Should().Be(0);
    }

    [Fact]
    public void StopsTheSoundPlayingWhenAnotherIsPlayed()
    {
        using SoundListViewModelTestsBuilder builder = new();
        builder.Arrangement.Tempo = 240;
        builder.WithPlayable("Music/Bass.wav", 1).WithPlayable("Music/Drums.wav", 1);
        SoundListViewModel list = builder.Build();

        list.TogglePlay(list.Sounds[0]);
        list.TogglePlay(list.Sounds[1]);
        SoundListViewModelTestsBuilder.Pump(list, 5);

        list.Sounds.Select(sound => sound.IsPlaying).Should().Equal(false, true);
    }
}
