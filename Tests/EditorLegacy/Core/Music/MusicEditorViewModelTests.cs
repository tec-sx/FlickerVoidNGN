using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EditorLegacy.Core.Timelines;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

using NSubstitute;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

public sealed class MusicEditorViewModelTests
{
    private static readonly Tag Bass = new("Sound.Bass");

    private static readonly Tag Drums = new("Sound.Drums");

    [Fact]
    public void ShowsAHeaderPerLaneWithAFillsLaneUnderItsLayerAndSelectsTheFirstLayer()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithLayer("Bass", MusicEditorViewModelTestsBuilder.Clip(1, 4)).WithLayer("Drums");
        builder.Arrangement.Layers[1].Fills.Add(new MusicFill { Cue = "Street", Kind = MusicFillKind.In, Sound = "Fill.wav" });

        MusicEditorViewModel editor = builder.Build();

        editor.Rows.Select(row => row.Title).Should().Equal("Bass", "Drums", "fills", "Add layer", "Add Shot Layer");
        editor.Rows.Select(row => row.IsSub).Should().Equal(false, false, true, false, false);
        editor.Rows.Select(row => row.IsAddLayer).Should().Equal([false, false, false, true, false], "Add layer sits under the layers, above the shot layers");
        editor.Rows[4].IsAddShotLayer.Should().BeTrue();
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
        editor.Rows.Select(row => row.Title).Should().Equal("Layer 2", "Layer 1", "Add layer", "Add Shot Layer");
        editor.SelectedPlace.Should().Be("Street / layer 1");
        editor.RemoveLayerCommand.Execute(null);
        builder.Arrangement.Layers.Should().ContainSingle().Which.Name.Should().Be("Layer 1");
        builder.Edits.Should().Be(4);
    }

    [Fact]
    public void MovesALayerDraggedByItsHeaderToItsNewPlace()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithLayer("Bass").WithLayer("Drums").WithLayer("Pad");
        MusicEditorViewModel editor = builder.Build();

        editor.MoveLayerTo(editor.Layers[0], 2);

        builder.Arrangement.Layers.Select(layer => layer.Name).Should().Equal("Drums", "Pad", "Bass");
        editor.Rows.Select(row => row.Title).Should().Equal("Drums", "Pad", "Bass", "Add layer", "Add Shot Layer");
        editor.SelectedLayer!.Title.Should().Be("Bass");
        builder.Edits.Should().Be(1);
        editor.MoveLayerTo(editor.Layers[2], 2);
        builder.Edits.Should().Be(1, "a layer dropped where it was is no edit");
    }

    [Fact]
    public void ADraggedHeaderDropsBetweenTheLayersNearestThePointerWithItsFillsKept()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithLayer("Bass").WithLayer("Drums").WithLayer("Pad");
        builder.Arrangement.Layers[1].Fills.Add(new MusicFill { Cue = "Street", Kind = MusicFillKind.In, Sound = "Fill.wav" });
        MusicEditorViewModel editor = builder.Build();
        double lane = TimelineLane.DefaultHeight;
        double drums = lane + TimelineLane.SubHeight;

        LayerDrop below = editor.FindLayerDrop(editor.Layers[0], lane + drums + 20);
        LayerDrop top = editor.FindLayerDrop(editor.Layers[2], 10);
        LayerDrop past = editor.FindLayerDrop(editor.Layers[0], 1000);

        below.Should().Be(new LayerDrop(1, lane + drums), "Bass dropped past Drums and its fills lands after them");
        top.Should().Be(new LayerDrop(0, 0));
        past.Should().Be(new LayerDrop(2, (2 * lane) + drums));
    }

    [Fact]
    public void CtrlAndTheWheelScaleTheLayersRowsAndShortRowsShowOnlyTheName()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithLayer("Bass");
        MusicEditorViewModel editor = builder.Build();

        editor.ScaleLanes(2);

        editor.Rows[0].Height.Should().BeGreaterThan(TimelineLane.DefaultHeight);
        editor.Rows[0].Details.Should().BeSameAs(editor.Layers[0]);
        editor.ScaleLanes(-20);
        editor.Rows[0].Height.Should().Be(ArrangementTimeline.MinLaneHeight);
        editor.Rows[0].Details.Should().BeNull("a short row shows only the layer's name and buttons");
    }

    [Fact]
    public async Task AScatterLayerTakesRegionsButRefusesSoundsDroppedOnIt()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithLayer("Dogs").WithLayer("Bass");
        builder.Arrangement.Layers[0].Scatters = true;
        MusicEditorViewModel editor = builder.Build();
        TimelineLane dogs = editor.Timeline.Lanes[0];

        LaneMenu menu = editor.DescribeMenu(dogs, onItem: false, 1);
        MusicClip? region = editor.AddEmptyClip(dogs, 1);
        LaneMenu onRegion = editor.DescribeMenu(dogs, onItem: true, 1);
        await editor.DropSound("Sounds/Bark.fvsound", dogs, 6);

        (menu.AddTo, menu.AddText).Should().Be((builder.Arrangement.Layers[0], "Add a scatter region here"));
        (region!.Sound, region.Bar).Should().Be(("", 2));
        (onRegion.Remove, onRegion.RemoveWhole).Should().Be(("Remove this region", null));
        builder.Arrangement.Layers[0].Clips.Should().ContainSingle();
        builder.Arrangement.Layers[0].ScatterSounds.Should().BeEmpty();
        editor.Status.Should().Be("A scatter layer throws the sounds of its Scatter card: it takes none on its lane.");
        editor.TakesSounds(dogs).Should().BeFalse();
        editor.TakesSounds(editor.Timeline.Lanes[1]).Should().BeTrue();
    }

    [Fact]
    public async Task TurningScatterOnOverLoopsAsksYesOrNoNamingThem()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithLayer("Bass", MusicEditorViewModelTestsBuilder.Clip(1, 4));
        MusicEditorViewModel editor = builder.Build();
        builder.Prompts.Confirm("Scatter Bass? Its 1 loop will be lost.", "A scatter layer throws single sounds around the listener in its regions, in place of loops.", "Yes", "No").Returns(true);

        await editor.Layers[0].SetScatters(true);

        MusicClip region = builder.Arrangement.Layers[0].Clips.Should().ContainSingle().Subject;
        (region.Sound, region.Bar, region.Bars).Should().Be(("", 1, 4), "it scatters over the whole arrangement until its region is changed");
        editor.Timeline.Lanes[0].Items.Should().ContainSingle().Which.Label.Should().Be("Bass");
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
        editor.Rows.Select(row => row.IsSelected).Should().Equal(false, true, false, false);
    }

    [Fact]
    public async Task DropsASoundAsAClipOnALayerAFillOnAFillsLaneAndANewLayerBelowTheLanes()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithCue("Inn", 5, 4).WithLayer("Drums");
        builder.Arrangement.Layers[0].Fills.Add(new MusicFill { Cue = "Street", Kind = MusicFillKind.Out, Sound = "Out.wav" });
        MusicEditorViewModel editor = builder.Build();
        TimelineLane drums = editor.Timeline.Lanes[0];
        TimelineLane fills = drums.Children[0];

        await editor.DropSound("Music/DrumsLoop.ogg", drums, 4.2);
        await editor.DropSound("Music/DrumsFillIn.ogg", fills, 3.5);
        await editor.DropSound("Music/Pad.ogg", null, 0);
        await editor.DropSound("Music/Hats.ogg", editor.Arrangement.AddLane, 0);

        MusicLayer layer = builder.Arrangement.Layers[0];
        layer.Clips.Should().ContainSingle().Which.Bar.Should().Be(5, "the clip starts on the bar it was dropped in");
        layer.Fills.Should().Contain(fill => fill.Cue == "Inn" && fill.Kind == MusicFillKind.In && fill.Sound == "Music/DrumsFillIn.ogg");
        builder.Arrangement.Layers.Select(each => each.Name).Should().Equal("Drums", "Pad", "Hats");
        editor.SelectedLayer!.Title.Should().Be("Hats");
        builder.Edits.Should().Be(4);
    }

    [Fact]
    public void AddsAnEmptyClipOnALayersFreeBarsAndOffersToRemoveASectionOrTheWholeLoop()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithLayer("Bass", MusicEditorViewModelTestsBuilder.Clip(5, 4));
        MusicEditorViewModel editor = builder.Build();
        TimelineLane bass = editor.Timeline.Lanes[0];

        LaneMenu free = editor.DescribeMenu(bass, onItem: false, 1.3);
        MusicClip? made = editor.AddEmptyClip(bass, 1.3);
        LaneMenu onClip = editor.DescribeMenu(bass, onItem: true, 1.3);

        free.AddTo.Should().BeSameAs(builder.Arrangement.Layers[0]);
        (made!.Bar, made.Bars, made.Sound).Should().Be((2.25, 1, ""));
        (onClip.AddTo, onClip.Remove, onClip.RemoveWhole).Should().Be((null, "Remove this section", "Remove the whole loop"), "the new clip is picked");
        editor.AddEmptyClip(bass, 1.5).Should().BeNull();
        editor.Status.Should().Be("An empty clip goes on a layer's free bars.");
        editor.DescribeMenu(editor.Arrangement.AddLane, onItem: false, 0).AddTo.Should().BeNull();
    }

    [Fact]
    public async Task SaysAFillNeedsACueWhenOneIsDroppedOnAFillsLaneWithoutCues()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithLayer("Drums");
        MusicEditorViewModel editor = builder.Build();
        TimelineLane lane = new() { Source = new LayerFills(builder.Arrangement.Layers[0]) };

        await editor.DropSound("Music/DrumsFillIn.ogg", lane, 2);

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
    public void LaysAnAmbiencesLanesOnTheHoursOfTheDay()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.Arrangement.Tempo = 0;
        MusicEditorViewModel editor = builder.Build();

        editor.Timeline.Scale.Should().BeOfType<HourScale>();
        editor.HasGrid.Should().BeFalse();
        editor.Transport.IsHours.Should().BeTrue();
        editor.Icon.Should().Be("Wind");
        editor.Settings.Title.Should().Be("Ambience");
    }

    [Fact]
    public void KeepsMusicOnItsGridWhateverTempoIsTyped()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        MusicEditorViewModel editor = builder.Build();

        editor.Tempo = 0;

        builder.Arrangement.Tempo.Should().Be(1, "a music file never turns into an ambience");
        editor.HasGrid.Should().BeTrue();
    }

    [Fact]
    public void KeepsAnAmbienceOnTheHoursWhateverTempoIsTyped()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.Arrangement.Tempo = 0;
        MusicEditorViewModel editor = builder.Build();

        editor.Tempo = 96;

        builder.Arrangement.Tempo.Should().Be(0, "an ambience never gets a grid");
        editor.HasGrid.Should().BeFalse();
        builder.Edits.Should().Be(0);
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

    [Fact]
    public async Task PutsASoundInNoGroupDroppedOnALaneWithAGroupInThatGroup()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.Groups.WithGroups("Sound.Bass").WithFile("Music/BassWalk.ogg");
        builder.WithLayer("Bass");
        builder.Arrangement.Layers[0].Group = Bass;
        MusicEditorViewModel editor = builder.Build();

        await editor.DropSound("Music/BassWalk.ogg", editor.Timeline.Lanes[0], 0);

        editor.Groups.GroupOf("Music/BassWalk.ogg").Should().Be(Bass);
        builder.Arrangement.Layers[0].Clips.Should().ContainSingle();
        await builder.Prompts.DidNotReceiveWithAnyArgs().Confirm(default!, default!, default!);
    }

    [Fact]
    public async Task AsksBeforeMovingASoundFromAnotherGroupOnADropAndDropsNothingWhenCancelled()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.Groups.WithGroups("Sound.Bass", "Sound.Drums").WithFile("Music/Kick.ogg");
        builder.WithLayer("Bass").WithLayer("Drums", MusicEditorViewModelTestsBuilder.Clip(1, 1, "Music/Kick.ogg"), MusicEditorViewModelTestsBuilder.Clip(2, 1, "Music/Kick.ogg"));
        builder.Arrangement.Layers[0].Group = Bass;
        string question = "This sound is in Drums. Change its group to Bass?";
        string detail = "2 clips elsewhere use it. Layers set to Drums no longer list it.";
        builder.Prompts.Confirm(question, detail, "Change group").Returns(false, true);
        MusicEditorViewModel editor = builder.Build();
        editor.Groups.SetGroup(["Music/Kick.ogg"], Drums);

        await editor.DropSound("Music/Kick.ogg", editor.Timeline.Lanes[0], 0);
        builder.Arrangement.Layers[0].Clips.Should().BeEmpty();
        editor.Groups.GroupOf("Music/Kick.ogg").Should().Be(Drums);

        await editor.DropSound("Music/Kick.ogg", editor.Timeline.Lanes[0], 0);
        builder.Arrangement.Layers[0].Clips.Should().ContainSingle();
        editor.Groups.GroupOf("Music/Kick.ogg").Should().Be(Bass);
    }

    [Fact]
    public async Task DropsAPlainClipOnALaneWithoutAGroup()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.Groups.WithGroups("Sound.Drums").WithFile("Music/Kick.ogg");
        builder.WithLayer("Bass");
        MusicEditorViewModel editor = builder.Build();
        editor.Groups.SetGroup(["Music/Kick.ogg"], Drums);

        await editor.DropSound("Music/Kick.ogg", editor.Timeline.Lanes[0], 0);

        builder.Arrangement.Layers[0].Clips.Should().ContainSingle();
        editor.Groups.GroupOf("Music/Kick.ogg").Should().Be(Drums);
    }

    [Fact]
    public void OffersToAddTheSoundsOfClipsOutsideALayersNewGroupToIt()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.Groups.WithGroups("Sound.Bass").WithFile("Music/BassLoop.ogg").WithFile("Music/BassWalk.ogg");
        builder.WithLayer("Bass", MusicEditorViewModelTestsBuilder.Clip(1, 4, "Music/BassLoop.ogg"), MusicEditorViewModelTestsBuilder.Clip(5, 4, "Music/BassWalk.ogg"));
        builder.Prompts.Confirm("2 clips on Bass use sounds outside Bass. Add those sounds to it?", "A sound is in one group at a time, so this takes them out of any other.", "Add them").Returns(true);
        MusicEditorViewModel editor = builder.Build();

        editor.Layers[0].GroupChoice = "Bass";

        editor.Groups.GroupOf("Music/BassLoop.ogg").Should().Be(Bass);
        editor.Groups.GroupOf("Music/BassWalk.ogg").Should().Be(Bass);
    }

    [Fact]
    public async Task AsksBeforeTakingSoundsClipsUseOutOfTheirGroup()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.Groups.WithGroups("Sound.Bass").WithFile("Music/BassLoop.ogg");
        builder.WithLayer("Bass", MusicEditorViewModelTestsBuilder.Clip(1, 4, "Music/BassLoop.ogg"));
        builder.Prompts.Confirm("Take 1 sound out of its group?", "1 clip uses it and keeps its sound.", "Take out").Returns(true);
        MusicEditorViewModel editor = builder.Build();
        editor.Groups.SetGroup(["Music/BassLoop.ogg"], Bass);

        await editor.RemoveFromGroup(["Music/BassLoop.ogg"]);

        editor.Groups.GroupOf("Music/BassLoop.ogg").IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task AsksBeforeDeletingAGroupLayersUseAndNamesThem()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.Groups.WithGroups("Sound.Bass");
        builder.WithLayer("Bass").WithLayer("Bass 2");
        builder.Arrangement.Layers[0].Group = Bass;
        builder.Arrangement.Layers[1].Group = Bass;
        builder.Prompts.Confirm("Delete the group Bass?", "Bass and Bass 2 pick from it; they keep their clips and fills.", "Delete").Returns(true);
        MusicEditorViewModel editor = builder.Build();

        await editor.DeleteGroup(Bass);

        editor.Groups.All.Should().BeEmpty();
        builder.Arrangement.Layers[0].Group.IsValid.Should().BeFalse();
        builder.Arrangement.Layers[1].Group.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task NamesANewGroupForTheSoundsPickedAndRenamesOne()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.Groups.WithFile("Music/HatsLoop.ogg");
        builder.Prompts.AskName("New group", "Group 1").Returns("Hats");
        builder.Prompts.AskName("Rename the group Hats", "Hats").Returns("Shakers");
        MusicEditorViewModel editor = builder.Build();

        await editor.NewGroup(["Music/HatsLoop.ogg"]);
        await editor.RenameGroup(new Tag("Sound.Hats"));

        editor.Groups.GroupOf("Music/HatsLoop.ogg").Should().Be(new Tag("Sound.Shakers"));
        editor.SoundList.Pills.Select(pill => pill.Name).Should().Equal("All", "Shakers");
    }

    [Fact]
    public void OpensTheChoicesOfAClipAndStepsThroughThemWithTheWheel()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.Groups.WithGroups("Sound.Bass").WithFile("Music/BassLoop.ogg").WithFile("Music/BassWalk.ogg");
        builder.WithLayer("Bass", MusicEditorViewModelTestsBuilder.Clip(1, 4, "Music/BassLoop.ogg"));
        builder.Arrangement.Layers[0].Group = Bass;
        MusicEditorViewModel editor = builder.Build();
        editor.Groups.SetGroup(["Music/BassLoop.ogg", "Music/BassWalk.ogg"], Bass);
        TimelineItem clip = editor.Timeline.Lanes[0].Items[0];

        ClipChoicesViewModel? choices = editor.OpenChoices(clip);
        editor.StepChoices(clip, 1);

        choices!.Choices.Select(choice => choice.Name).Should().Equal("BassLoop", "BassWalk");
        builder.Arrangement.Layers[0].Clips[0].Sound.Should().Be("Music/BassWalk.ogg");
    }

    [Fact]
    public async Task MakesAShotLayerOfASoundDroppedUnderTheShotLayersWithABlockWhereItFell()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithLayer("Bass");
        MusicEditorViewModel editor = builder.Build();
        editor.SideTab = 1;

        await editor.DropSound("Music/Bell.ogg", editor.Arrangement.AddShotLane, 2.3);

        MusicShot shot = builder.Arrangement.Shots.Should().ContainSingle().Subject;
        (shot.Name, shot.Sound).Should().Be(("Bell", "Music/Bell.ogg"));
        shot.Blocks.Select(block => block.Bar).Should().Equal(3.25);
        editor.SelectedShot!.Shot.Should().BeSameAs(shot);
        (editor.ShowsShotCard, editor.ShowsLayerCard, editor.SideTab).Should().Be((true, false, 0));
        editor.Rows.Should().Contain(row => row.Shot == editor.SelectedShot && row.IsSelected);
    }

    [Fact]
    public async Task AddsABlockForTheSameSoundDroppedOnAShotLayerAndAnotherLayerForAnotherSound()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4);
        builder.Arrangement.Shots.Add(new MusicShot { Name = "Bell", Sound = "Music/Bell.ogg" });
        MusicEditorViewModel editor = builder.Build();
        TimelineLane lane = editor.Timeline.Lanes.First(each => each.Source == builder.Arrangement.Shots[0]);

        await editor.DropSound("Music/Bell.ogg", lane, 1);
        await editor.DropSound("Music/Gong.ogg", lane, 2);

        builder.Arrangement.Shots.Select(shot => (shot.Name, shot.Blocks.Count)).Should().Equal(("Bell", 1), ("Gong", 1));
    }

    [Fact]
    public void ShowsAShotLayersCardsWhenItsBlockIsPickedAndTheLayerWhenALayerIs()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithLayer("Bass");
        builder.Arrangement.Shots.Add(new MusicShot { Name = "KeyFound", Sound = "Music/KeyFound.ogg", Blocks = [new MusicShotBlock { Bar = 2 }] });
        MusicEditorViewModel editor = builder.Build();
        editor.SideTab = 1;
        TimelineItem block = editor.Timeline.Lanes.SelectMany(lane => lane.Items).First(item => item.Source is ShotBlock);

        editor.Timeline.Select(block);

        (editor.SelectedShot?.Title, editor.SideTab, editor.SelectedPlace).Should().Be(("KeyFound", 0, "Street / shot layer 1"));
        editor.SelectLayer(editor.Layers[0]);
        editor.SelectedShot.Should().BeNull();

        editor.SelectShot(editor.ShotLayers[0]);
        editor.RemoveShotLayerCommand.Execute(null);
        builder.Arrangement.Shots.Should().BeEmpty();
        editor.ShotLayers.Should().BeEmpty();
        editor.SelectedShot.Should().BeNull();
    }

    [Fact]
    public void AddsAShotLayerWithoutASoundFromItsRow()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4);
        MusicEditorViewModel editor = builder.Build();

        editor.AddShotLayerCommand.Execute(null);
        editor.AddShotLayerCommand.Execute(null);

        builder.Arrangement.Shots.Select(shot => (shot.Name, shot.Sound)).Should().Equal(("Shot 1", ""), ("Shot 2", ""));
        editor.SelectedShot!.Title.Should().Be("Shot 2");
        editor.Rows.Select(row => row.Kind).Should().EndWith([MusicLaneRowKind.Lane, MusicLaneRowKind.Lane, MusicLaneRowKind.AddShotLayer]);
    }

    [Fact]
    public void CollapsesALanesHeaderToItsNameOverAThinMeter()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithLayer("Bass");
        builder.Arrangement.Shots.Add(new MusicShot { Name = "KeyFound", Sound = "Music/KeyFound.ogg" });
        MusicEditorViewModel editor = builder.Build();
        MusicLaneRow bass = editor.Rows[0];
        bass.Details.Should().Be(editor.Layers[0]);

        editor.ToggleCollapsed(bass);
        editor.ToggleCollapsed(editor.Rows.First(row => row.Shot is not null));

        MusicLaneRow collapsed = editor.Rows[0];
        (collapsed.IsCollapsed, collapsed.IsLayerCollapsed, collapsed.Details, collapsed.Height, collapsed.CollapseText).Should().Be((true, true, null, ArrangementTimeline.CollapsedHeight, "Expand"));
        editor.Rows.First(row => row.Shot is not null).IsShotCollapsed.Should().BeTrue();

        editor.ToggleCollapsed(collapsed);
        editor.Rows[0].IsCollapsed.Should().BeFalse();
    }

    [Fact]
    public void ListsWhatTheLevelAsksForInTheLiveDockAndAsksForALayersTagThroughItsToggle()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithLayerOnRequest("Pad", "Music.Pad");
        builder.Areas.Add(new MusicAreaAsks("Inn Room Cue", "Main", ["Music.Pad"]));
        MusicEditorViewModel editor = builder.Build();

        editor.ShowLiveCommand.Execute(null);

        LiveAskViewModel row = editor.Live.Rows.Should().ContainSingle().Subject;
        (row.Tag, row.Who, row.Brings).Should().Be(("Music.Pad", "Inn Room Cue", "layer Pad"));
        editor.Live.Toggle(row);
        editor.CueBar.Layers[0].IsOn.Should().BeTrue("asking for a layer's tag is the same as its toggle");
        editor.Transport.LiveRows[0].State.Should().Be("asked");
    }

    [Fact]
    public void ColoursATagByTheCueItTriggersElseTheLayerOrShotItBringsIn()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithCue("Inn", 5, 4).WithLayer("Bass").WithLayerOnRequest("Pad", "Music.Pad");
        builder.Arrangement.Cues[1].Triggers.Add(new Tag("Music.Street.Inn"));
        builder.Arrangement.Cues[1].Color = CuePalette.Colors[1].Value;
        builder.Arrangement.Shots.Add(new MusicShot { Name = "KeyFound", Triggers = [new Tag("Music.KeyFound")] });
        MusicEditorViewModel editor = builder.Build();

        editor.FindTint("Music.Street.Inn").Should().Be(CuePalette.Colors[1].ThemeKey);
        editor.FindTint("Music.Pad").Should().Be("EditorTrack2");
        editor.FindTint("Music.KeyFound").Should().Be(ArrangementTimeline.ShotTint);
        editor.FindTint("Music.Hub").Should().BeNull();
    }
    [Fact]
    public void AsksForWhatTheListenerHearsAndLetsGoOfWhatItLeaves()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithLayerOnRequest("Pad", "Music.Pad").WithLayerOnRequest("Drums", "Music.Drums");
        builder.Areas.Add(new MusicAreaAsks("Inn Room Cue", "Main", ["Music.Pad", "Music.Drums"]));
        MusicEditorViewModel editor = builder.Build();
        editor.ShowLiveCommand.Execute(null);

        editor.Listen(["Music.Pad", "Music.Drums"]);

        editor.CueBar.Layers.Select(toggle => toggle.IsOn).Should().Equal(true, true);
        editor.Live.Rows.Should().OnlyContain(row => row.IsAsked);

        editor.Listen(["Music.Drums"]);

        editor.CueBar.Layers.Select(toggle => toggle.IsOn).Should().Equal(false, true);
        editor.StopListening();
        editor.CueBar.Layers.Should().OnlyContain(toggle => !toggle.IsOn);
        editor.Live.Rows.Should().OnlyContain(row => !row.IsAsked);
    }

    [Fact]
    public void NamesTheFileInTheStatusLineAndWhatIsQueuedWhilePlaying()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.WithPreview().WithCue("Street", 1, 4).WithCue("Inn", 5, 4).WithLayer("Bass", MusicEditorViewModelTestsBuilder.Clip(1, 8));
        builder.Arrangement.Tempo = 60;
        builder.Arrangement.Shots.Add(new MusicShot { Name = "Crash", Sound = "Loop.wav", Blocks = [new MusicShotBlock { Bar = 1.5 }] });
        MusicEditorViewModel editor = builder.Build();

        editor.StatusLine.Should().Be("Street.fvmusic");
        editor.ChipText.Should().BeEmpty();

        editor.Transport.TogglePlay();
        MusicEditorViewModelTestsBuilder.Pump(editor, 20);
        editor.Transport.Trigger(builder.Arrangement.Cues[1]);
        editor.SelectShot(editor.ShotLayers[0]);
        editor.TriggerShotCommand.Execute(null);
        MusicEditorViewModelTestsBuilder.Pump(editor, 10);

        editor.StatusLine.Should().Be("Street.fvmusic · Inn queued, starts after Street bar 1 · Crash queued for bar 1.5", "a cue leaves on its next bar");
        editor.ChipText.Should().MatchRegex("^Street · 1\\.[1-4]$");
        editor.Transport.Stop();
    }

    [Fact]
    public async Task AsksBeforeDeletingSoundsAndNamesTheClipsAndShotsLeftWithoutThem()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.Groups.WithGroups("Sound.Bass").WithFile("Music/BassLoop.ogg").WithFile("Music/Bell.ogg");
        builder.WithLayer("Bass", MusicEditorViewModelTestsBuilder.Clip(1, 4, "Music/BassLoop.ogg"), MusicEditorViewModelTestsBuilder.Clip(5, 4, "Music/BassLoop.ogg"));
        builder.Arrangement.Shots.Add(new MusicShot { Name = "Bell", Sound = "Music/Bell.ogg" });
        builder.Prompts.Confirm("Delete 2 sounds?", "They leave the project's Content for good. 2 clips and 1 shot here play nothing until they are given another sound.", "Delete").Returns(true);
        MusicEditorViewModel editor = builder.Build();
        editor.Groups.SetGroup(["Music/BassLoop.ogg"], Bass);

        await editor.DeleteSounds(["Music/BassLoop.ogg", "Music/Bell.ogg"]);

        builder.Deleted.Should().BeEquivalentTo("Music/BassLoop.ogg", "Music/BassLoop.fvsound", "Music/Bell.ogg");
    }

    [Fact]
    public async Task DeletesNothingWhenTheDeleteIsCancelled()
    {
        using MusicEditorViewModelTestsBuilder builder = new();
        builder.Groups.WithFile("Music/Bell.ogg");
        builder.Prompts.Confirm("Delete 1 sound?", "It leaves the project's Content for good.", "Delete").Returns(false);
        MusicEditorViewModel editor = builder.Build();

        await editor.DeleteSounds(["Music/Bell.ogg"]);

        builder.Deleted.Should().BeEmpty();
    }
}
