using FlickerVoid.Editor.Core.Music.Arrangements;
using FlickerVoid.Engine.Audio.Mixing;
using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Tests.Music.Arrangements;

public sealed class ShotViewModelTests
{
    private readonly ShotViewModelTestsBuilder _builder = new();

    [Fact]
    public void ShowsTheShotsSoundAndTriggerTagsAsFieldsAndItsSnapGainAndBusAsChoices()
    {
        ShotViewModel shot = _builder.Build("Bell");

        shot.Fields.Fields.Select(field => field.Label).Should().Equal("Sound", "Triggers");
        shot.Snap.Should().Be("On a beat");
        shot.SnapChoices.Should().Equal("At once", "On a beat", "On a bar", "On a phrase");
        shot.GainDb.Should().Be(0);
        shot.Bus.Should().Be(ShotViewModel.OwnBus);
        shot.BusChoices.Should().Equal(ShotViewModel.OwnBus, "Music", "Ambience", "Effects", "Dialogue", "Interface");
        shot.Detail.Should().Be("Bell.ogg · on a beat");
    }

    [Fact]
    public void SetsTheSnapGainAndBusAndReportsEachEdit()
    {
        ShotViewModel shot = _builder.Build("Bell");

        shot.Snap = "On a phrase";
        shot.GainDb = -6;
        shot.Bus = "Effects";
        shot.Bus = ShotViewModel.OwnBus;

        MusicShot edited = _builder.Arrangement.Shots[0];
        edited.Snap.Should().Be(MusicQuantize.Phrase);
        edited.Gain.Should().BeApproximately(0.501f, 0.001f);
        edited.Bus.Should().BeNull();
        _builder.Edits.Should().Be(4);
        shot.Bus = "Effects";
        edited.Bus.Should().Be(AudioBusType.Effects);
    }

    [Fact]
    public void RenamesAShotButNotOntoAnotherOrToNothing()
    {
        _builder.Build("Crash");
        ShotViewModel shot = _builder.Build("Bell");

        shot.Name = "  ";
        shot.Name = "crash";
        shot.Name = "Gong";

        _builder.Arrangement.Shots[1].Name.Should().Be("Gong");
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void FiresAndRemovesTheShot()
    {
        ShotViewModel shot = _builder.Build("Bell");

        shot.FireCommand.Execute(null);
        shot.RemoveCommand.Execute(null);

        _builder.Fired.Should().Equal("Bell");
        _builder.Removed.Should().Equal("Bell");
    }
}
