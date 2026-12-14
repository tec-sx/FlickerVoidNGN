using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EditorLegacy.Core.Timelines;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music.Arrangements;

public sealed class ArrangementTimelineTests
{
    private readonly ArrangementTimelineTestsBuilder _builder = new();

    [Fact]
    public void GivesEachLayerALaneInItsColourAndAFillsLaneUnderTheOnesWithFills()
    {
        _builder.WithLayer("Bass");
        MusicLayer drums = _builder.WithLayer("Drums");
        drums.Fills.Add(ArrangementTimelineTestsBuilder.Fill("Inn", MusicFillKind.In, "DrumsFillIn.ogg"));

        TimelineViewModel timeline = _builder.Build().Timeline;

        timeline.Lanes.Select(lane => lane.Name).Should().Equal("Bass", "Drums", "Add layer", "Add Shot Layer");
        timeline.Lanes.Select(lane => lane.Tint).Should().Equal("EditorTrack1", "EditorTrack2", "", "");
        timeline.Lanes[0].Children.Should().BeEmpty();
        TimelineLane fills = timeline.Lanes[1].Children.Should().ContainSingle().Subject;
        fills.Source.Should().Be(new LayerFills(drums));
        fills.Height.Should().Be(TimelineLane.SubHeight);
        fills.Detail.Should().BeNull();
        timeline.Scale.Should().BeOfType<BarScale>();
        timeline.CanCreateRegions.Should().BeTrue();
        timeline.RegionsOverlap.Should().BeFalse();
    }

    [Fact]
    public void ScalesTheLayersLanesWithinTheirBoundsAndKeepsTheRest()
    {
        MusicLayer drums = _builder.WithLayer("Drums");
        drums.Fills.Add(ArrangementTimelineTestsBuilder.Fill("Inn", MusicFillKind.In, "DrumsFillIn.ogg"));
        ArrangementTimeline arrangement = _builder.Build();

        arrangement.ScaleLanes(3);
        arrangement.Refresh();

        TimelineViewModel timeline = arrangement.Timeline;
        timeline.Lanes[0].Height.Should().BeGreaterThan(TimelineLane.DefaultHeight);
        timeline.Lanes[0].Height.Should().Be(arrangement.LaneHeight);
        timeline.Lanes[0].Children[0].Height.Should().Be(TimelineLane.SubHeight);
        timeline.Lanes[1].Height.Should().Be(ArrangementTimeline.AddLaneHeight);
        arrangement.ScaleLanes(-100);
        arrangement.LaneHeight.Should().Be(ArrangementTimeline.MinLaneHeight);
        arrangement.ScaleLanes(100);
        arrangement.LaneHeight.Should().Be(ArrangementTimeline.MaxLaneHeight);
        timeline.Lanes[0].Height.Should().Be(ArrangementTimeline.MaxLaneHeight);
    }

    [Fact]
    public void DrawsAScatterLayersRegionsAsPlainBlocksNamedAfterTheLayer()
    {
        _builder.WithSound("Music/BassLoop.ogg", 1);
        MusicLayer dogs = _builder.WithLayer("Dogs", ArrangementTimelineTestsBuilder.Clip("", 3, 6), ArrangementTimelineTestsBuilder.Clip("Music/BassLoop.ogg", 10, 2));
        dogs.Scatters = true;

        TimelineViewModel timeline = _builder.Build().Timeline;

        IEnumerable<object> regions = timeline.Lanes[0].Items.Select(item => (object)new { item.Start, item.Length, item.Label, item.Look, item.HasChoices, item.IsRepeat, item.CanMove, item.CanResize });
        regions.Should().BeEquivalentTo(
            [
                new { Start = 2.0, Length = 6.0, Label = "Dogs", Look = (float[]?)null, HasChoices = false, IsRepeat = false, CanMove = true, CanResize = true },
                new { Start = 9.0, Length = 2.0, Label = "Dogs", Look = (float[]?)null, HasChoices = false, IsRepeat = false, CanMove = true, CanResize = true },
            ],
            options => options.WithStrictOrdering(),
            "a region shows neither the sound its clip names nor the passes of a loop");
    }

    [Fact]
    public void DrawsAScatterRegionOnTheHoursOfTheDayWithoutATempo()
    {
        _builder.Arrangement.Tempo = 0;
        MusicLayer dogs = _builder.WithLayer("Dogs", ArrangementTimelineTestsBuilder.Clip("", 19, 4));
        dogs.Scatters = true;

        TimelineViewModel timeline = _builder.Build().Timeline;

        TimelineItem region = timeline.Lanes[0].Items.Should().ContainSingle().Subject;
        (region.Start, region.Length, region.CanMove).Should().Be((18.0, 4.0, true), "18:00 to 22:00");
    }

    [Fact]
    public void DrawsAClipAsPassesOfItsFileTheFirstNamedAndTheRestLighter()
    {
        _builder.WithSound("Music/BassLoop.ogg", 4);
        MusicLayer bass = _builder.WithLayer("Bass", ArrangementTimelineTestsBuilder.Clip("Music/BassLoop.ogg", 1, 10));

        TimelineLane lane = _builder.Build().Timeline.Lanes[0];

        lane.Items.Select(item => (item.Start, item.Length)).Should().Equal((0, 4), (4, 4), (8, 2));
        lane.Items.Select(item => item.IsRepeat).Should().Equal(false, true, true);
        lane.Items[0].Label.Should().Be("BassLoop · 4 bars");
        lane.Items[1].Label.Should().BeNull();
        lane.Items[0].Source.Should().Be(new ClipPass(bass, bass.Clips[0], 0, 4));
        lane.Items.Should().AllSatisfy(item => item.Kind.Should().Be(TimelineKinds.Clip));
        lane.Items.Select(item => item.CanResize).Should().Equal(false, false, true);
        lane.Items.Should().AllSatisfy(item => item.HasChoices.Should().BeTrue("every pass has the triangle that swaps its clip's sound"));
        _builder.Build().Timeline.LeadLabel.Should().Be("once", "the bars before the first cue play once on the way in");
    }

    [Fact]
    public void LetsTheLastPassShrinkTheLoopBackAndShowsOnlyThePartOfTheWaveItPlays()
    {
        _builder.WithSound("Music/BassLoop.ogg", 4);
        _builder.WithLayer("Bass", ArrangementTimelineTestsBuilder.Clip("Music/BassLoop.ogg", 3, 10));

        TimelineLane lane = _builder.Build().Timeline.Lanes[0];

        lane.Items.Select(item => item.WholeStart).Should().Equal(2, 2, 2);
        lane.Items.Select(item => item.LookShare).Should().Equal(1, 1, 0.5);
    }

    [Fact]
    public void DrawsAnEmptyClipWithItsTriangleToPickASound()
    {
        _builder.WithLayer("Bass", ArrangementTimelineTestsBuilder.Clip("", 2, 1));

        TimelineItem item = _builder.Build().Timeline.Lanes[0].Items.Should().ContainSingle().Subject;

        item.Label.Should().Be("Empty");
        item.Look.Should().BeNull();
        item.HasChoices.Should().BeTrue();
        item.CanResize.Should().BeTrue();
        (item.Start, item.Length).Should().Be((1, 1));
    }

    [Fact]
    public void DrawsAClipWhoseFileIsUnknownAsOnePass()
    {
        _builder.WithLayer("Bass", ArrangementTimelineTestsBuilder.Clip("Music/Missing.ogg", 3, 4));

        TimelineLane lane = _builder.Build().Timeline.Lanes[0];

        TimelineItem item = lane.Items.Should().ContainSingle().Subject;
        item.Start.Should().Be(2);
        item.Length.Should().Be(4);
        item.Label.Should().Be("Missing · 4 bars");
        item.CanResize.Should().BeTrue();
    }

    [Fact]
    public void PutsAFillInUnderTheBarBeforeItsCueAndAFillOutUnderTheBarAfterIt()
    {
        _builder.WithSound("Music/DrumsFillIn.ogg", 1).WithSound("Music/DrumsFillOut.ogg", 2);
        _builder.WithCue("Street", 1, 8);
        _builder.WithCue("Inn", 9, 4);
        MusicLayer drums = _builder.WithLayer("Drums");
        MusicFill fillIn = ArrangementTimelineTestsBuilder.Fill("Inn", MusicFillKind.In, "Music/DrumsFillIn.ogg");
        MusicFill fillOut = ArrangementTimelineTestsBuilder.Fill("Inn", MusicFillKind.Out, "Music/DrumsFillOut.ogg");
        drums.Fills.AddRange([fillIn, fillOut]);

        TimelineLane fills = _builder.Build().Timeline.Lanes[0].Children[0];

        fills.Items.Select(item => (item.Start, item.Length, item.Label)).Should().Equal((7, 1, "Fill-in"), (12, 2, "Fill-out"));
        fills.Items.Select(item => item.Source).Should().Equal(fillIn, fillOut);
        fills.Items.Should().AllSatisfy(item => item.Kind.Should().Be(TimelineKinds.Fill));
        fills.Items.Should().AllSatisfy(item => item.CanMove.Should().BeFalse("a fill belongs to its cue's edge"));
    }

    [Fact]
    public void ShowsEachCueAsARegionWithItsKeyAndItsColourFromThePalette()
    {
        _builder.WithCue("Street", 1, 8);
        _builder.WithCue("Inn", 9, 4);

        TimelineViewModel timeline = _builder.Build().Timeline;

        timeline.Regions.Select(region => (region.Name, region.Start, region.Length, region.Key, region.Tint)).Should().Equal(
            ("Street", 0, 8, "1", "EditorCue1"),
            ("Inn", 8, 4, "2", "EditorCue2"));
        timeline.Regions.Should().AllSatisfy(region => region.State.Should().Be(RegionState.Idle));
    }

    [Fact]
    public void GivesKeysToTheFirstNineCuesOnly()
    {
        for (int index = 0; index < 10; index++)
        {
            _builder.WithCue($"Cue {index + 1}", (index * 2) + 1, 2);
        }

        TimelineViewModel timeline = _builder.Build().Timeline;

        timeline.Regions[8].Key.Should().Be("9");
        timeline.Regions[9].Key.Should().BeNull();
    }

    [Fact]
    public void PutsAMarkerOnItsLayersLaneOrOnTheFirst()
    {
        MusicLayer bass = _builder.WithLayer("Bass");
        _builder.WithLayer("Drums");
        _builder.Arrangement.Markers.Add(new MusicMarker { Name = "Turn", Bar = 3.5 });
        _builder.Arrangement.Markers.Add(new MusicMarker { Name = "Drop", Bar = 10, Layer = "Drums" });

        TimelineViewModel timeline = _builder.Build().Timeline;

        TimelineItem turn = timeline.Lanes[0].Items.Should().ContainSingle().Subject;
        turn.Kind.Should().Be(TimelineKinds.Marker);
        turn.Start.Should().Be(2.5);
        turn.IsPoint.Should().BeTrue();
        turn.Label.Should().Be("Turn");
        timeline.Lanes[1].Items.Should().ContainSingle().Which.Label.Should().Be("Drop");
        bass.Should().NotBeNull();
    }

    [Fact]
    public void MarksThePlayingCueLiveAndTheQueuedOneWithTheBarsLeftAndTheFillThatPlaysNext()
    {
        _builder.WithSound("Music/Drums.ogg", 2).WithSound("Music/DrumsFillIn.ogg", 1);
        _builder.WithCue("Street", 1, 8);
        _builder.WithCue("Inn", 9, 4);
        _builder.WithCue("Chase", 13, 8);
        MusicLayer drums = _builder.WithLayer("Drums", ArrangementTimelineTestsBuilder.Clip("Music/Drums.ogg", 9, 4));
        drums.Fills.Add(ArrangementTimelineTestsBuilder.Fill("Inn", MusicFillKind.In, "Music/DrumsFillIn.ogg"));
        drums.Fills.Add(ArrangementTimelineTestsBuilder.Fill("Chase", MusicFillKind.In, "Music/DrumsFillIn.ogg"));
        ArrangementTimeline arrangement = _builder.Build();

        arrangement.ShowPlaying(new CuePlayState("Street", "Inn", 2.4));

        TimelineViewModel timeline = arrangement.Timeline;
        timeline.Regions.Select(region => region.State).Should().Equal(RegionState.Live, RegionState.Queued, RegionState.Idle);
        timeline.Regions.Select(region => region.Note).Should().Equal("playing", "starts in 3 bars", null);
        timeline.Lanes[0].Children[0].Items.Select(item => item.IsQueued).Should().Equal(true, false);

        arrangement.ShowPlaying(CuePlayState.Stopped);

        timeline.Regions.Should().AllSatisfy(region => region.State.Should().Be(RegionState.Idle));
        timeline.Lanes[0].Children[0].Items.Should().AllSatisfy(item => item.IsQueued.Should().BeFalse());
    }

    [Fact]
    public void DimsTheClipsOfALayerPlayedOnRequestWhileItIsNotAskedForAndPlaying()
    {
        _builder.WithCue("Street", 1, 8);
        _builder.WithLayer("Bass", ArrangementTimelineTestsBuilder.Clip("Music/Bass.ogg", 1, 4));
        MusicLayer pad = _builder.WithLayer("Pad", ArrangementTimelineTestsBuilder.Clip("Music/Pad.ogg", 1, 4));
        pad.Triggers.Add(new Tag("Music.Pad"));
        ArrangementTimeline arrangement = _builder.Build();
        TimelineViewModel timeline = arrangement.Timeline;

        arrangement.ShowPlaying(new CuePlayState("Street", null, double.NaN));

        timeline.Lanes[0].Items.Should().AllSatisfy(item => item.IsDimmed.Should().BeFalse());
        timeline.Lanes[1].Items.Should().AllSatisfy(item => item.IsDimmed.Should().BeTrue());

        arrangement.ShowAsked(pad, true);

        timeline.Lanes[1].Items.Should().AllSatisfy(item => item.IsDimmed.Should().BeFalse());

        arrangement.ShowAsked(pad, false);
        arrangement.ShowPlaying(CuePlayState.Stopped);

        timeline.Lanes[1].Items.Should().AllSatisfy(item => item.IsDimmed.Should().BeFalse(), "stopped, every layer is shown to edit");
    }

    [Fact]
    public void KeepsWhatWasSelectedWhenItIsLaidOutAgain()
    {
        _builder.WithCue("Street", 1, 8);
        _builder.WithLayer("Bass", ArrangementTimelineTestsBuilder.Clip("Music/Bass.ogg", 1, 4));
        ArrangementTimeline arrangement = _builder.Build();
        arrangement.Timeline.Select(arrangement.Timeline.Lanes[0].Items[0]);

        arrangement.Refresh();

        arrangement.Timeline.Lanes[0].Items[0].IsSelected.Should().BeTrue();
        arrangement.Timeline.SelectRegion(arrangement.Timeline.Regions[0]);
        arrangement.Refresh();
        arrangement.Timeline.SelectedRegion.Should().NotBeNull();
    }

    [Fact]
    public void LaysAnArrangementWithoutATempoOnTheHoursWithoutFillsLanesOrNewCues()
    {
        _builder.Arrangement.Tempo = 0;
        MusicLayer bed = _builder.WithLayer("Bed", ArrangementTimelineTestsBuilder.Clip("Music/Bed.ogg", 1, 1));
        bed.Fills.Add(ArrangementTimelineTestsBuilder.Fill("Rain", MusicFillKind.In, "Music/Thunder.ogg"));

        TimelineViewModel timeline = _builder.Build().Timeline;

        timeline.Scale.Should().BeOfType<HourScale>();
        timeline.Lanes[0].Children.Should().BeEmpty();
        timeline.CanCreateRegions.Should().BeFalse();
        timeline.Lanes[0].Items.Should().ContainSingle().Which.Length.Should().Be(24, "without a grid a clip loops its file all day");
    }

    [Fact]
    public void DrawsAMarkerHollowOnALayerWithNoClipAtItsBar()
    {
        _builder.WithLayer("Bass", ArrangementTimelineTestsBuilder.Clip("Music/Bass.ogg", 1, 4));
        _builder.Arrangement.Markers.Add(new MusicMarker { Name = "Turn", Bar = 3, Layer = "Bass" });
        _builder.Arrangement.Markers.Add(new MusicMarker { Name = "Drop", Bar = 6, Layer = "Bass" });
        _builder.Arrangement.Markers.Add(new MusicMarker { Name = "Whole", Bar = 6 });

        TimelineLane lane = _builder.Build().Timeline.Lanes[0];

        lane.Items.Where(item => item.Kind == TimelineKinds.Marker).Select(item => (item.Label, item.IsHollow)).Should().Equal(
            ("Turn", false),
            ("Drop", true),
            ("Whole", false));
    }

    [Fact]
    public void PutsALanePerShotLayerUnderTheLayersWithABlockPerPlaceItPlays()
    {
        _builder.WithSound("Key.ogg", 0.5);
        _builder.WithLayer("Bass");
        MusicShot key = _builder.WithShot("KeyFound", "Key.ogg", 3, 7.5);
        ArrangementTimeline arrangement = _builder.Build();

        arrangement.Timeline.Lanes.Select(lane => lane.Name).Should().Equal("Bass", "Add layer", "KeyFound", "Add Shot Layer");
        arrangement.Timeline.Lanes[1].Should().BeSameAs(arrangement.AddLane);
        arrangement.Timeline.Lanes[^1].Should().BeSameAs(arrangement.AddShotLane);
        TimelineLane lane = arrangement.Timeline.Lanes[2];
        (lane.Source, lane.Icon, lane.Tint, lane.Height, lane.Detail).Should().Be((key, ArrangementTimeline.ShotIcon, ArrangementTimeline.ShotTint, TimelineLane.DefaultHeight, null));
        lane.Items.Select(item => (item.Kind, item.Start, item.Length, item.Label, item.CanResize)).Should().Equal(
            (TimelineKinds.Shot, 2.0, 0.5, (string?)null, false),
            (TimelineKinds.Shot, 6.5, 0.5, (string?)null, false));
        lane.Items[1].Source.Should().Be(new ShotBlock(key, key.Blocks[1]));
        lane.Items[0].MinWidth.Should().Be(ArrangementTimeline.BlockMinWidth);
    }

    [Fact]
    public void PutsTheBlocksOfAShotLayerOnTheHoursWithoutATempo()
    {
        _builder.Arrangement.Tempo = 0;
        _builder.WithSound("Bell.ogg", 0.5);
        _builder.WithShot("Bell", "Bell.ogg", 19);

        TimelineLane lane = _builder.Build().Timeline.Lanes[1];

        TimelineItem block = lane.Items.Should().ContainSingle().Subject;
        block.Start.Should().Be(18);
        block.Length.Should().BeApproximately(1.0 / 3600, 1e-9, "a bar of the sounds is two seconds");
    }

    [Fact]
    public void PulsesTheBlockAShotHasQueuedAndFillsTheOnePlaying()
    {
        _builder.WithShot("KeyFound", "Key.ogg", 3, 7);
        ArrangementTimeline arrangement = _builder.Build();
        string path = string.Empty;

        arrangement.Shots.Handle(new MusicShotEvent(path, "KeyFound", MusicShotEventKind.Started, 0, 2, 0));
        arrangement.Shots.Handle(new MusicShotEvent(path, "KeyFound", MusicShotEventKind.Queued, 2, 2, 1));
        arrangement.Shots.Tick(1);
        arrangement.ShowShots();

        List<TimelineItem> blocks = arrangement.Timeline.Lanes[1].Items;
        blocks.Select(item => (item.IsQueued, item.Progress)).Should().Equal((false, 0.5), (true, double.NaN));
    }

    [Fact]
    public void SaysWhetherAShotsBlocksLookDifferent()
    {
        _builder.WithShot("KeyFound", "Key.ogg", 3, 7);
        ArrangementTimeline arrangement = _builder.Build();
        arrangement.ShowShots();

        bool idle = arrangement.ShowShots();
        arrangement.Shots.Handle(new MusicShotEvent(string.Empty, "KeyFound", MusicShotEventKind.Started, 0, 2, 0));
        arrangement.Shots.Tick(1);
        bool playing = arrangement.ShowShots();
        bool again = arrangement.ShowShots();

        idle.Should().BeFalse("nothing played");
        playing.Should().BeTrue("the block playing filled");
        again.Should().BeFalse("nothing moved since");
    }

    [Fact]
    public void CollapsesALayersOrAShotLayersLaneToItsName()
    {
        MusicLayer bass = _builder.WithLayer("Bass");
        MusicShot key = _builder.WithShot("KeyFound", "Key.ogg", 3);
        ArrangementTimeline arrangement = _builder.Build();

        arrangement.SetCollapsed(bass, true);
        arrangement.SetCollapsed(key, true);

        arrangement.IsCollapsed(bass).Should().BeTrue();
        arrangement.Timeline.Lanes.Select(lane => lane.Height).Should().Equal(
            ArrangementTimeline.CollapsedHeight, ArrangementTimeline.AddLaneHeight, ArrangementTimeline.CollapsedHeight, ArrangementTimeline.AddLaneHeight);

        arrangement.ScaleLanes(2);
        arrangement.Timeline.Lanes[0].Height.Should().Be(ArrangementTimeline.CollapsedHeight, "a collapsed lane keeps its height");

        arrangement.SetCollapsed(bass, false);
        arrangement.Timeline.Lanes[0].Height.Should().Be(arrangement.LaneHeight);
    }
}
