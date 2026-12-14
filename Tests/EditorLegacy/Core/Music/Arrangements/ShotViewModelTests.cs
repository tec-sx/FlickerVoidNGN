using FlickerVoid.EditorLegacy.Core.Inspector;
using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music.Arrangements;

public sealed class ShotViewModelTests
{
    private readonly ShotViewModelTestsBuilder _builder = new();

    [Fact]
    public void ShowsTheSoundInTheShotCardTheTagsInTheTriggeredByCardAndTheBusInRouting()
    {
        ShotViewModel shot = _builder.Build("Bell");

        shot.Sound.Fields.Select(field => field.Label).Should().Equal("Sound");
        shot.Triggers.Fields.Select(field => field.Label).Should().Equal("Triggers");
        shot.BusChoice.Should().Be("Music");
        shot.BusChoices.Should().Equal("Music", "Ambience", "Effects", "Dialogue", "Interface");
        shot.BusText.Should().Be("to Music bus");
        shot.GainDb.Should().Be(0);
    }

    [Fact]
    public void ShowsItsTriggerTagsForItsHeader()
    {
        ShotViewModel shot = _builder.Build("Bell");

        shot.HasTriggers.Should().BeFalse();
        shot.Shot.Triggers.Add(new Tag("Music.Street.Key"));
        shot.Shot.Triggers.Add(new Tag("Music.Bell"));

        shot.TriggersText.Should().Be("Music.Street.Key, Music.Bell");
        shot.HasTriggers.Should().BeTrue();
    }

    [Fact]
    public void SetsTheBusLeavingTheArrangementsOwnUnwritten()
    {
        ShotViewModel shot = _builder.Build("Bell");

        shot.BusChoice = "Effects";
        _builder.Arrangement.Shots[0].Bus.Should().Be(AudioBusType.Effects);
        shot.BusChoice = "Music";

        _builder.Arrangement.Shots[0].Bus.Should().BeNull();
        _builder.Edits.Should().Be(2);
    }

    [Fact]
    public void SetsTheGainInDecibelsAsAGainEdit()
    {
        ShotViewModel shot = _builder.Build("Bell");

        shot.GainDb = -6;

        _builder.Arrangement.Shots[0].Gain.Should().BeApproximately(0.501f, 0.001f);
        _builder.GainEdits.Should().Be(1);
        _builder.Edits.Should().Be(0);
    }

    [Fact]
    public void RenamesAShotNamedAfterItsSoundWhenTheSoundChanges()
    {
        ShotViewModel bell = _builder.Build("Bell");
        ShotViewModel key = _builder.Build("KeyFound", "Music/Sting.ogg");
        TextFieldViewModel bellSound = bell.Sound.Fields.OfType<TextFieldViewModel>().Single();
        TextFieldViewModel keySound = key.Sound.Fields.OfType<TextFieldViewModel>().Single();

        bellSound.Value = "Music/Gong.ogg";
        keySound.Value = "Music/Chord.ogg";

        (bell.Shot.Name, bell.Shot.Sound).Should().Be(("Gong", "Music/Gong.ogg"));
        key.Shot.Name.Should().Be("KeyFound", "it was not named after its sound");
        bell.Title.Should().Be("Gong");
    }
}
