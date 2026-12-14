using FlickerVoid.EditorLegacy.Core.Music;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

public sealed class LiveAsksTests
{
    private readonly LiveAsksTestsBuilder _builder = new();

    [Fact]
    public void ListsTheTagsTheLevelsAreasAndScriptsAskForWithWhoAsksAndWhatTheyBringIn()
    {
        _builder.WithArea("Inn Room Cue", "Music.Street.Inn", "Music.Drums").WithArea("Bar Corner", "Music.Drums").WithScript("Cellar", "Music.KeyFound");
        LiveAsks asks = _builder.Build();

        asks.Refresh("Main", _builder.Areas, _builder.Scripts);

        asks.Rows.Select(row => (row.Tag, row.Who, row.Brings, row.IsWarning)).Should().Equal(
            ("Music.Street.Inn", "Inn Room Cue", "cue Inn", false),
            ("Music.Drums", "Inn Room Cue, Bar Corner", "layer Drums", false),
            ("Music.KeyFound", "script Cellar", "shot KeyFound", false));
        asks.HasLevel.Should().BeTrue();
        asks.Note.Should().Be("What the level Main asks for. Click a tag to ask for it here.");
    }

    [Fact]
    public void ShowsATagOfTheProjectNothingHereCarriesAsAskingForNothing()
    {
        _builder.WithArea("Hub Door", "Music.Hub");
        LiveAsks asks = _builder.Build();

        asks.Refresh("Main", _builder.Areas, _builder.Scripts);

        asks.Rows.Should().ContainSingle().Which.Should().Match<LiveAskViewModel>(row => row.Brings == "nothing in this arrangement" && !row.IsWarning);
    }

    [Fact]
    public void WarnsOfATagTheProjectDoesNotHave()
    {
        _builder.WithArea("Inn Room Cue", "Music.Street.Tavern");
        LiveAsks asks = _builder.Build();

        asks.Refresh("Main", _builder.Areas, _builder.Scripts);

        LiveAskViewModel row = asks.Rows.Should().ContainSingle().Subject;
        row.IsWarning.Should().BeTrue();
        row.Brings.Should().Be("not a tag of the project: renamed?");
    }

    [Fact]
    public void SaysWhenNoLevelIsOpenAndListsTheMusicsTagsToAskByHand()
    {
        LiveAsks asks = _builder.Build();

        asks.Refresh(null, [], []);

        asks.HasLevel.Should().BeFalse();
        asks.Note.Should().Be("No level is open: ask for the music's tags by hand.");
        asks.Rows.Select(row => (row.Tag, row.Who, row.Brings)).Should().Equal(
            ("Music.Drums", "", "layer Drums"),
            ("Music.Hub", "", "nothing in this arrangement"),
            ("Music.KeyFound", "", "shot KeyFound"),
            ("Music.Street.Inn", "", "cue Inn"));
    }

    [Fact]
    public void AsksForATagInThePreviewWithAClickAndLetsItGoWithAnother()
    {
        _builder.WithArea("Inn Room Cue", "Music.Street.Inn");
        LiveAsks asks = _builder.Build();
        asks.Refresh("Main", _builder.Areas, _builder.Scripts);

        asks.Toggle(asks.Rows[0]);
        asks.Rows[0].IsAsked.Should().BeTrue();
        asks.Refresh("Main", _builder.Areas, _builder.Scripts);
        asks.Rows[0].IsAsked.Should().BeTrue("a tag asked for stays asked when the list is read again");
        asks.Toggle(asks.Rows[0]);

        _builder.Asked.Should().Equal(("Music.Street.Inn", true), ("Music.Street.Inn", false));
        asks.Rows[0].IsAsked.Should().BeFalse();
    }
}
