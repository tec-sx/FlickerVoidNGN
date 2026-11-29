using FlickerVoid.Editor.Core.Music;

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
}
