using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music.Arrangements;

public sealed class CueViewModelTests
{
    [Fact]
    public void ShowsWhereTheCueIsAndWhatThePreviewDoesWithIt()
    {
        CueViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 8).WithCue("Inn", 10, 4);

        CueViewModel cue = builder.Build("Inn");

        cue.Place.Should().Be("Street / cue 2 / bars 10 to 13");
        cue.Color.Name.Should().Be("Orchid", "the default colour is nearest to the orchid of the palette");
        cue.StartsAt.Should().Be(10);
        cue.Length.Should().Be(4);
        cue.Show(new CuePlayState("Street", "Inn", 3));
        cue.StateText.Should().Be("queued");
        cue.Show(new CuePlayState("Inn", null, double.NaN));
        cue.StateText.Should().Be("playing");
    }

    [Fact]
    public void RenamesTheCueAndTheFillsThatPlayAtIt()
    {
        CueViewModelTestsBuilder builder = new();
        builder.WithCue("Inn", 1, 4).WithFill("Drums", "Inn", MusicFillKind.In, "FillIn.wav");
        CueViewModel cue = builder.Build("Inn");

        cue.Name = " Tavern ";
        cue.Name = "";

        builder.Arrangement.Cues[0].Name.Should().Be("Tavern");
        builder.Arrangement.Layers[0].Fills[0].Cue.Should().Be("Tavern");
        builder.Edits.Should().Be(1, "an empty name is not taken");
    }

    [Fact]
    public void PicksAColourOfThePaletteAndHowTheCueComesInAndGoesOut()
    {
        CueViewModelTestsBuilder builder = new();
        builder.WithCue("Inn", 1, 4);
        CueViewModel cue = builder.Build("Inn");

        cue.Color = CuePalette.Find("Amber")!;
        cue.Enter = "The same place";
        cue.Leave = "On a phrase";

        MusicCue edited = builder.Arrangement.Cues[0];
        edited.Color.Should().Be(CuePalette.Find("Amber")!.Value);
        edited.Enter.Should().Be(MusicCueEnter.SamePosition);
        edited.Leave.Should().Be(MusicCueLeave.Phrase);
        cue.EnterChoices.Should().Equal("Its first bar", "The same place");
        cue.LeaveChoices.Should().Equal("On any bar", "On a phrase", "At the end of the pass");
        builder.Edits.Should().Be(3);
    }

    [Fact]
    public void KeepsTheCueOffItsNeighboursWhenItsStartOrLengthIsTypedIn()
    {
        CueViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 8).WithCue("Inn", 10, 4);
        CueViewModel cue = builder.Build("Inn");

        cue.StartsAt = 7;
        cue.Length = 6;
        cue.StartsAt = 9;

        builder.Arrangement.Cues[1].Bar.Should().Be(9);
        builder.Arrangement.Cues[1].Bars.Should().Be(6);
        builder.Edits.Should().Be(2, "a start inside Street is refused");
    }

    [Fact]
    public void NamesTheMusicAreasThatAskForItsTagsAndTheCueItGoesBackTo()
    {
        CueViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 8).WithCue("Inn", 9, 4, "Music.Street.Inn");
        builder.Areas.Add(new MusicAreaAsks("Inn Room", "Main", ["Music.Street.Inn"]));
        builder.Areas.Add(new MusicAreaAsks("Window Spot", "Main", ["Music.Window"]));

        CueViewModel cue = builder.Build("Inn");

        cue.TriggeredText.Should().Be("An area or a script asks for the tag and this cue is queued. Asked by **Inn Room** in Main. When nothing asks any more, the arrangement goes back to **Street**.");
        builder.Build("Street").TriggeredText.Should().Be("No tags: it plays when nothing asks for another cue, as the arrangement's first.");
    }

    [Fact]
    public void TogglesTheFillsEachLayerPlaysAtTheCuesEdges()
    {
        CueViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithCue("Inn", 5, 4)
            .WithFill("Drums", "Inn", MusicFillKind.In, "DrumsFillIn.wav")
            .WithFill("Hats", "Street", MusicFillKind.In, "HatsFillIn.wav").WithClip("Hats", 5, 4)
            .WithFill("Pad", "Street", MusicFillKind.In, "PadFillIn.wav").WithClip("Pad", 1, 4);
        CueViewModel cue = builder.Build("Inn");

        cue.FillIns.Select(toggle => (toggle.Name, toggle.IsOn)).Should().Equal([("Drums", true), ("Hats", false)], "a layer that plays nothing here has no fill to toggle");
        cue.FillIns.Select(toggle => toggle.Label).Should().Equal("Fill-ins", string.Empty);
        cue.HasFillOuts.Should().BeFalse();

        cue.ToggleFillCommand.Execute(cue.FillIns[1]);
        cue.ToggleFillCommand.Execute(cue.FillIns[0]);

        builder.Arrangement.Layers[0].Fills.Should().BeEmpty();
        builder.Arrangement.Layers[1].Fills.Should().Contain(fill => fill.Cue == "Inn" && fill.Sound == "HatsFillIn.wav", "a layer takes the fill it plays elsewhere");
        cue.FillIns.Select(toggle => (toggle.Name, toggle.IsOn)).Should().Equal(("Hats", true));
    }

    [Fact]
    public void TriggersAndRemovesTheCueFromItsButtons()
    {
        CueViewModelTestsBuilder builder = new();
        builder.WithCue("Inn", 1, 4);
        CueViewModel cue = builder.Build("Inn");

        cue.TriggerNowCommand.Execute(null);
        cue.RemoveCommand.Execute(null);

        builder.Triggered.Should().Equal("Inn");
        builder.Removed.Should().Equal("Inn");
    }
}
