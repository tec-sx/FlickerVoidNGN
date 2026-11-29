using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Editor.Core.Music.Arrangements;
using FlickerVoid.Editor.Core.Timelines;
using FlickerVoid.Engine.Audio.Music;

using NSubstitute;

namespace FlickerVoid.Editor.Core.Tests.Music;

public sealed class MusicEditorViewModelTests
{
    [Fact]
    public void ShowsAHeaderPerLaneWithAFillsLaneUnderItsLayerAndSelectsTheFirstLayer()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithLayer("Bass", MusicEditorViewModelTestsBuilder.Clip(1, 4)).WithLayer("Drums");
        builder.Arrangement.Layers[1].Fills.Add(new MusicFill { Cue = "Street", Kind = MusicFillKind.In, Sound = "Fill.wav" });

        MusicEditorViewModel editor = builder.Build();

        editor.Rows.Select(row => row.Title).Should().Equal("Bass", "Drums", "fills");
        editor.Rows.Select(row => row.IsSub).Should().Equal(false, false, true);
        editor.Rows[2].Layer.Should().BeNull("a fills lane has no strip of its own");
        editor.SelectedLayer.Should().BeSameAs(editor.Layers[0]);
        editor.Rows[0].IsSelected.Should().BeTrue();
        editor.Timeline.Regions.Should().ContainSingle();
    }

    [Fact]
    public void AddsMovesAndRemovesLayersAndReportsEachEdit()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        MusicEditorViewModel editor = builder.Build();

        editor.AddLayerCommand.Execute(null);
        editor.AddLayerCommand.Execute(null);
        editor.MoveUpCommand.Execute(null);

        editor.Layers.Select(layer => layer.Title).Should().Equal("Layer 2", "Layer 1");
        editor.Layers.Select(layer => layer.Index).Should().Equal(0, 1);
        editor.Rows.Select(row => row.Title).Should().Equal("Layer 2", "Layer 1");
        editor.SelectedPlace.Should().Be("Street / layer 1");
        editor.RemoveLayerCommand.Execute(null);
        builder.Arrangement.Layers.Should().ContainSingle().Which.Name.Should().Be("Layer 1");
        builder.Edits.Should().Be(4);
    }

    [Fact]
    public void ShowsACuePickedOnTheTimelineInTheCueTabAndAMarkerInTheMarkerTab()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 8).WithCue("Inn", 9, 4).WithLayer("Bass");
        MusicEditorViewModel editor = builder.Build();

        editor.Timeline.SelectRegion(editor.Timeline.Regions[1]);

        editor.SideTab.Should().Be(1);
        editor.SelectedCue!.Cue.Name.Should().Be("Inn");
        editor.SelectedCue.Place.Should().Be("Street / cue 2 / bars 9 to 12");

        editor.Timeline.Cursor = 5;
        editor.AddMarkerCommand.Execute(null);

        editor.SideTab.Should().Be(2);
        editor.SelectedMarker!.Marker.Bar.Should().Be(6);
        editor.SelectedMarker.Layer.Should().Be("Bass", "a marker is placed on the selected layer");
    }

    [Fact]
    public void PicksTheLayerAndTheClipOfAClipClickedOnTheTimeline()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithLayer("Bass").WithLayer("Drums", MusicEditorViewModelTestsBuilder.Clip(1, 2, "Drums.ogg"));
        MusicEditorViewModel editor = builder.Build();
        editor.SideTab = 1;
        TimelineItem clip = editor.Timeline.Lanes[1].Items[0];

        editor.Timeline.Select(clip);

        editor.SelectedLayer.Should().BeSameAs(editor.Layers[1]);
        editor.SideTab.Should().Be(0);
        editor.SelectedClip!.Clip.Sound.Should().Be("Drums.ogg");
        editor.HasSelectedClip.Should().BeTrue();
        editor.Rows.Select(row => row.IsSelected).Should().Equal(false, true);
    }

    [Fact]
    public void DropsASoundAsAClipOnALayerAFillOnAFillsLaneAndANewLayerBelowTheLanes()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithCue("Inn", 5, 4).WithLayer("Drums");
        builder.Arrangement.Layers[0].Fills.Add(new MusicFill { Cue = "Street", Kind = MusicFillKind.Out, Sound = "Out.wav" });
        MusicEditorViewModel editor = builder.Build();
        TimelineLane drums = editor.Timeline.Lanes[0];
        TimelineLane fills = drums.Children[0];

        editor.DropSound("Music/DrumsLoop.ogg", drums, 4.2);
        editor.DropSound("Music/DrumsFillIn.ogg", fills, 3.5);
        editor.DropSound("Music/Pad.ogg", null, 0);

        MusicLayer layer = builder.Arrangement.Layers[0];
        layer.Clips.Should().ContainSingle().Which.Bar.Should().Be(5, "the clip starts on the bar it was dropped in");
        layer.Fills.Should().Contain(fill => fill.Cue == "Inn" && fill.Kind == MusicFillKind.In && fill.Sound == "Music/DrumsFillIn.ogg");
        builder.Arrangement.Layers.Select(each => each.Name).Should().Equal("Drums", "Pad");
        editor.SelectedLayer!.Title.Should().Be("Pad");
        builder.Edits.Should().Be(3);
    }

    [Fact]
    public void SaysAFillNeedsACueWhenOneIsDroppedOnAFillsLaneWithoutCues()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithLayer("Drums");
        MusicEditorViewModel editor = builder.Build();
        TimelineLane lane = new() { Source = new LayerFills(builder.Arrangement.Layers[0]) };

        editor.DropSound("Music/DrumsFillIn.ogg", lane, 2);

        editor.Status.Should().Be("Fills play at a cue's edge: make a cue first.");
        builder.Arrangement.Layers[0].Fills.Should().BeEmpty();
    }

    [Fact]
    public void AsksTheViewBeforeDeletingACueThatHoldsClipsAndLetsTheCueTabGo()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithLayer("Bass", MusicEditorViewModelTestsBuilder.Clip(1, 4));
        builder.Prompts.AskDeleteCue("Street", 1).Returns(CueDeleteChoice.KeepClips);
        MusicEditorViewModel editor = builder.Build();
        editor.Timeline.SelectRegion(editor.Timeline.Regions[0]);

        editor.SelectedCue!.RemoveCommand.Execute(null);

        builder.Prompts.Received(1).AskDeleteCue("Street", 1);
        builder.Arrangement.Cues.Should().BeEmpty();
        builder.Arrangement.Layers[0].Clips.Should().ContainSingle("the clips were kept as bars that play once");
        editor.SelectedCue.Should().BeNull();
        editor.CueBar.HasCues.Should().BeFalse();
    }

    [Fact]
    public void SnapsToTheGridChosenOrNowhere()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        MusicEditorViewModel editor = builder.Build();
        TimeRange range = editor.Timeline.Range;

        editor.Snap.Should().Be(MusicQuantize.Bar);
        editor.Timeline.Scale.GetSnapStep(range).Should().Be(1);
        editor.Snap = MusicQuantize.Beat;
        editor.Timeline.Scale.GetSnapStep(range).Should().Be(0.25);
        editor.Snap = MusicQuantize.Phrase;
        editor.Timeline.Scale.GetSnapStep(range).Should().Be(builder.Arrangement.PhraseBars);
        editor.Snap = MusicQuantize.None;
        editor.Timeline.Snaps.Should().BeFalse();
    }

    [Fact]
    public void LaysTheLanesOnTheHoursOfTheDayWhenTheTempoIsTakenAway()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        MusicEditorViewModel editor = builder.Build();

        editor.HeaderNote.Should().Be("drag to add a cue");
        editor.Tempo = 0;

        editor.Timeline.Scale.Should().BeOfType<HourScale>();
        editor.HasGrid.Should().BeFalse();
        editor.HeaderNote.Should().Be("hours of the day");
        editor.Transport.IsHours.Should().BeTrue();
        builder.Edits.Should().Be(1);
    }

    [Fact]
    public void KeepsTheDocksHeightThroughTheEditor()
    {
        using MusicEditorViewModelTestsBuilder builder = new() { DockHeight = 300 };
        MusicEditorViewModel editor = builder.Build();

        editor.DockHeight.Should().Be(300);
        editor.DockHeight = 280;

        builder.DockHeight.Should().Be(280);
    }

    [Fact]
    public void PicksTheLayersOnRequestForTheCueBarAndGivesTheirTogglesToTheTransport()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithLayer("Bass").WithLayerOnRequest("Pad", "Music.Pad");
        MusicEditorViewModel editor = builder.Build();

        editor.CueBar.Cues.Select(cue => cue.Name).Should().Equal("Street");
        editor.CueBar.Layers.Should().ContainSingle().Which.Layer.Name.Should().Be("Pad");

        editor.CueBar.Toggle(editor.CueBar.Layers[0]);

        editor.Transport.LiveRows[1].State.Should().Be("asked");
    }
}
