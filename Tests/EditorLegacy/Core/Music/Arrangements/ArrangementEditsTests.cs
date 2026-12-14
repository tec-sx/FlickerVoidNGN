using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EditorLegacy.Core.Timelines;
using FlickerVoid.EngineLegacy.Audio.Music;

using NSubstitute;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music.Arrangements;

public sealed class ArrangementEditsTests
{
    private readonly ArrangementEditsTestsBuilder _builder = new();

    [Fact]
    public void MakesACueDrawnOnTheRulerUpToItsNeighboursEdge()
    {
        _builder.Arrangement.WithCue("Street", 5, 4);
        ArrangementEdits edits = _builder.Build();

        edits.Apply(new TimelineChange(TimelineChangeKind.CreateRegion, null, null, 1, 6));

        MusicArrangement arrangement = _builder.Arrangement.Arrangement;
        arrangement.Cues.Select(cue => (cue.Name, cue.Bar, cue.Bars)).Should().Equal(("Cue 2", 2, 3), ("Street", 5, 4));
        CuePalette.Nearest(arrangement.Cues[0].Color).Name.Should().Be("Orchid", "a new cue takes a colour no other cue shows");
        _builder.Timeline.Timeline.SelectedRegion!.Source.Should().BeSameAs(arrangement.Cues[0]);
    }

    [Fact]
    public void RefusesACueDrawnInsideAnother()
    {
        _builder.Arrangement.WithCue("Street", 1, 8);
        ArrangementEdits edits = _builder.Build();

        edits.Apply(new TimelineChange(TimelineChangeKind.CreateRegion, null, null, 2, 3));

        _builder.Arrangement.Arrangement.Cues.Should().ContainSingle();
        _builder.Edits.Should().Be(0);
    }

    [Fact]
    public void StopsAResizedCueAtItsNeighbourWithoutPushingIt()
    {
        MusicCue street = _builder.Arrangement.WithCue("Street", 1, 4);
        MusicCue inn = _builder.Arrangement.WithCue("Inn", 7, 4);
        ArrangementEdits edits = _builder.Build();

        edits.Apply(new TimelineChange(TimelineChangeKind.ResizeRegion, null, _builder.RegionOf(street), 0, 10));
        edits.Complete();

        street.Bars.Should().Be(6);
        inn.Bar.Should().Be(7);
        inn.Bars.Should().Be(4);
    }

    [Fact]
    public void MovesACueWithItsClipsAndMarkersAsOneUndoStep()
    {
        MusicCue inn = _builder.Arrangement.WithCue("Inn", 9, 4);
        MusicClip drums = ArrangementTimelineTestsBuilder.Clip("Music/Drums.ogg", 9, 4);
        MusicClip bass = ArrangementTimelineTestsBuilder.Clip("Music/Bass.ogg", 1, 4);
        _builder.Arrangement.WithLayer("Drums", drums, bass);
        MusicMarker drop = new() { Name = "Drop", Bar = 10 };
        _builder.Arrangement.Arrangement.Markers.Add(drop);
        ArrangementEdits edits = _builder.Build();
        TimelineRegion region = _builder.RegionOf(inn);

        edits.Apply(new TimelineChange(TimelineChangeKind.MoveRegion, null, region, 10, 4));
        edits.Apply(new TimelineChange(TimelineChangeKind.MoveRegion, null, region, 12, 4));
        edits.Complete();

        inn.Bar.Should().Be(13);
        drums.Bar.Should().Be(13);
        drop.Bar.Should().Be(14);
        bass.Bar.Should().Be(1, "a clip outside the cue stays");
        _builder.CountSteps().Should().Be(1, "a drag is one undo step however many moves it made");
    }

    [Fact]
    public void AsksBeforeRemovingACueThatHoldsClipsAndKeepsThemWhenToldTo()
    {
        MusicCue inn = _builder.Arrangement.WithCue("Inn", 9, 4);
        MusicClip drums = ArrangementTimelineTestsBuilder.Clip("Music/Drums.ogg", 9, 4);
        MusicLayer layer = _builder.Arrangement.WithLayer("Drums", drums);
        _builder.Prompts.AskDeleteCue("Inn", 1).Returns(CueDeleteChoice.KeepClips);
        ArrangementEdits edits = _builder.Build();

        edits.Apply(new TimelineChange(TimelineChangeKind.DeleteRegion, null, _builder.RegionOf(inn), 8, 4));

        _builder.Arrangement.Arrangement.Cues.Should().BeEmpty("the last cue may go; the arrangement then plays through once");
        layer.Clips.Should().ContainSingle();
    }

    [Fact]
    public void RemovesACuesClipsWithItWhenToldToAndKeepsEverythingOnCancel()
    {
        MusicCue street = _builder.Arrangement.WithCue("Street", 1, 8);
        MusicCue inn = _builder.Arrangement.WithCue("Inn", 9, 4);
        MusicLayer layer = _builder.Arrangement.WithLayer("Drums", ArrangementTimelineTestsBuilder.Clip("Music/Drums.ogg", 9, 4), ArrangementTimelineTestsBuilder.Clip("Music/Drums.ogg", 1, 2));
        _builder.Prompts.AskDeleteCue("Street", 1).Returns(CueDeleteChoice.Cancel);
        _builder.Prompts.AskDeleteCue("Inn", 1).Returns(CueDeleteChoice.RemoveClips);
        ArrangementEdits edits = _builder.Build();

        edits.Apply(new TimelineChange(TimelineChangeKind.DeleteRegion, null, _builder.RegionOf(street), 0, 8));
        edits.Apply(new TimelineChange(TimelineChangeKind.DeleteRegion, null, _builder.RegionOf(inn), 8, 4));

        _builder.Arrangement.Arrangement.Cues.Should().Equal(street);
        layer.Clips.Should().ContainSingle().Which.Bar.Should().Be(1);
    }

    [Fact]
    public void RemovesAnEmptyCueWithoutAsking()
    {
        MusicCue street = _builder.Arrangement.WithCue("Street", 1, 8);
        ArrangementEdits edits = _builder.Build();

        edits.Apply(new TimelineChange(TimelineChangeKind.DeleteRegion, null, _builder.RegionOf(street), 0, 8));

        _builder.Arrangement.Arrangement.Cues.Should().BeEmpty();
        _ = _builder.Prompts.DidNotReceive().AskDeleteCue(Arg.Any<string>(), Arg.Any<int>());
    }

    [Fact]
    public void CutsADroppedClipToTheCueItWasDroppedIn()
    {
        _builder.Arrangement.WithSound("Music/Bass.ogg", 4);
        _builder.Arrangement.WithCue("Inn", 9, 2);
        MusicLayer bass = _builder.Arrangement.WithLayer("Bass");
        ArrangementEdits edits = _builder.Build();

        edits.DropClip(bass, "Music/Bass.ogg", 8.6);
        edits.DropClip(bass, "Music/Bass.ogg", 1.2);

        bass.Clips.Select(clip => (clip.Sound, clip.Bar, clip.Bars)).Should().Equal(("Music/Bass.ogg", 9, 2), ("Music/Bass.ogg", 2, 4));
    }

    [Fact]
    public void MakesADroppedFillAtTheNearestEdgeOfACue()
    {
        _builder.Arrangement.WithCue("Street", 1, 8);
        _builder.Arrangement.WithCue("Inn", 9, 4);
        MusicLayer drums = _builder.Arrangement.WithLayer("Drums");
        ArrangementEdits edits = _builder.Build();

        edits.DropFill(drums, "Music/DrumsFillIn.ogg", 7.5);
        edits.DropFill(drums, "Music/DrumsFillOut.ogg", 12.4);
        edits.DropFill(drums, "Music/DrumsFillIn2.ogg", 7.2);

        drums.Fills.Select(fill => (fill.Cue, fill.Kind, fill.Sound)).Should().Equal(
            ("Inn", MusicFillKind.In, "Music/DrumsFillIn2.ogg"),
            ("Inn", MusicFillKind.Out, "Music/DrumsFillOut.ogg"));
    }

    [Fact]
    public void MovesAndResizesAClipByAnyOfItsPasses()
    {
        _builder.Arrangement.WithSound("Music/Bass.ogg", 2);
        MusicClip clip = ArrangementTimelineTestsBuilder.Clip("Music/Bass.ogg", 1, 6);
        _builder.Arrangement.WithLayer("Bass", clip);
        ArrangementEdits edits = _builder.Build();
        TimelineItem second = _builder.Timeline.Timeline.Lanes[0].Items[1];

        edits.Apply(new TimelineChange(TimelineChangeKind.MoveItem, second, null, 4, 2));
        edits.Complete();
        TimelineItem last = _builder.Timeline.Timeline.Lanes[0].Items[^1];
        edits.Apply(new TimelineChange(TimelineChangeKind.ResizeItem, last, null, last.Start, 5));
        edits.Complete();

        clip.Bar.Should().Be(3);
        clip.Bars.Should().Be(9, "the last pass's new end is the clip's end");
        _builder.CountSteps().Should().Be(2);
    }

    [Fact]
    public void DeletesClipsFillsAndMarkersPicked()
    {
        _builder.Arrangement.WithCue("Inn", 9, 4);
        MusicClip clip = ArrangementTimelineTestsBuilder.Clip("Music/Drums.ogg", 9, 4);
        MusicLayer drums = _builder.Arrangement.WithLayer("Drums", clip);
        drums.Fills.Add(ArrangementTimelineTestsBuilder.Fill("Inn", MusicFillKind.In, "Music/Fill.ogg"));
        MusicMarker marker = new() { Name = "Drop", Bar = 10 };
        _builder.Arrangement.Arrangement.Markers.Add(marker);
        ArrangementEdits edits = _builder.Build();

        edits.Apply(new TimelineChange(TimelineChangeKind.DeleteItem, _builder.ItemOf(clip), null, 0, 0));
        edits.Apply(new TimelineChange(TimelineChangeKind.DeleteItem, _builder.ItemOf(drums.Fills[0]), null, 0, 0));
        edits.Apply(new TimelineChange(TimelineChangeKind.DeleteItem, _builder.ItemOf(marker), null, 0, 0));

        drums.Clips.Should().BeEmpty();
        drums.Fills.Should().BeEmpty();
        _builder.Arrangement.Arrangement.Markers.Should().BeEmpty();
        _builder.Edits.Should().Be(3);
    }

    [Fact]
    public void RemovesOnlyTheSectionPickedLeavingAGapOrTheWholeLoopAsAsked()
    {
        _builder.Arrangement.WithSound("Music/Bass.ogg", 1);
        MusicLayer bass = _builder.Arrangement.WithLayer("Bass", ArrangementTimelineTestsBuilder.Clip("Music/Bass.ogg", 1, 4));
        ArrangementEdits edits = _builder.Build();
        TimelineItem second = _builder.Timeline.Timeline.Lanes[0].Items[1];

        edits.Apply(new TimelineChange(TimelineChangeKind.DeleteItem, second, null, second.Start, second.Length));

        bass.Clips.Select(clip => (clip.Sound, clip.Bar, clip.Bars)).Should().Equal(("Music/Bass.ogg", 1, 1), ("Music/Bass.ogg", 3, 2));
        TimelineItem last = _builder.Timeline.Timeline.Lanes[0].Items[^1];
        edits.Apply(new TimelineChange(TimelineChangeKind.DeleteWhole, last, null, last.Start, last.Length));
        bass.Clips.Select(clip => (clip.Bar, clip.Bars)).Should().Equal((1, 1));
    }

    [Fact]
    public void SwapsTheSoundOfOneSectionOfALoopSoTheSoundsPlayOneAfterAnother()
    {
        _builder.Arrangement.WithSound("Music/Bass01.ogg", 1).WithSound("Music/Bass02.ogg", 1);
        MusicLayer bass = _builder.Arrangement.WithLayer("Bass", ArrangementTimelineTestsBuilder.Clip("Music/Bass01.ogg", 1, 3));
        ArrangementEdits edits = _builder.Build();
        ClipPass second = (ClipPass)_builder.Timeline.Timeline.Lanes[0].Items[1].Source!;

        MusicClip played = edits.SwapSound(second, "Music/Bass02.ogg");

        bass.Clips.Select(clip => (clip.Sound, clip.Bar, clip.Bars)).Should().Equal(
            ("Music/Bass01.ogg", 1, 1),
            ("Music/Bass02.ogg", 2, 1),
            ("Music/Bass01.ogg", 3, 1));
        played.Should().BeSameAs(bass.Clips[1]);
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void AddsAnEmptyBarOnTheBeatClickedCutShortAtTheNextClip()
    {
        MusicLayer bass = _builder.Arrangement.WithLayer("Bass", ArrangementTimelineTestsBuilder.Clip("Music/Bass.ogg", 5, 4));
        ArrangementEdits edits = _builder.Build();

        MusicClip? made = edits.AddEmptyClip(bass, 1.6);
        MusicClip? cut = edits.AddEmptyClip(bass, 3.6);
        MusicClip? refused = edits.AddEmptyClip(bass, 4.5);

        (made!.Sound, made.Bar, made.Bars).Should().Be(("", 2.5, 1), "it starts on the beat clicked and lasts a bar");
        (cut!.Bar, cut.Bars).Should().Be((4.5, 0.5));
        refused.Should().BeNull("a clip is already there");
        _builder.Timeline.Timeline.SelectedItems.Should().ContainSingle().Which.Source.Should().Be(new ClipPass(bass, cut, 0, 0.5));
    }

    [Fact]
    public void AddsAScatterRegionOfAPhraseFromTheBarClickedCutShortAtTheNextRegion()
    {
        MusicLayer dogs = _builder.Arrangement.WithLayer("Dogs", ArrangementTimelineTestsBuilder.Clip("", 7, 2));
        dogs.Scatters = true;
        ArrangementEdits edits = _builder.Build();

        MusicClip? made = edits.AddEmptyClip(dogs, 0.6);
        MusicClip? cut = edits.AddEmptyClip(dogs, 4.2);
        MusicClip? refused = edits.AddEmptyClip(dogs, 7.5);

        (made!.Sound, made.Bar, made.Bars).Should().Be(("", 1, 4), "a region starts on the bar clicked and lasts a phrase");
        (cut!.Bar, cut.Bars).Should().Be((5, 2));
        refused.Should().BeNull("a region is already there");
        _builder.Timeline.Timeline.SelectedItems.Should().ContainSingle().Which.Source.Should().Be(new ClipPass(dogs, cut, 0, 2));
    }

    [Fact]
    public void AddsAScatterRegionOfSixHoursUpToMidnightWithoutATempo()
    {
        _builder.Arrangement.Arrangement.Tempo = 0;
        MusicLayer dogs = _builder.Arrangement.WithLayer("Dogs");
        dogs.Scatters = true;
        MusicLayer bed = _builder.Arrangement.WithLayer("Bed");
        ArrangementEdits edits = _builder.Build();

        MusicClip? made = edits.AddEmptyClip(dogs, 20.4);
        MusicClip? loop = edits.AddEmptyClip(bed, 2);

        (made!.Bar, made.Bars).Should().Be((21, 4), "20:00 to midnight");
        loop.Should().BeNull("a loop without a tempo plays all day");
    }

    [Fact]
    public void ResizesAScatterRegionFromEitherEdgeAndMovesIt()
    {
        MusicClip region = ArrangementTimelineTestsBuilder.Clip("", 3, 4);
        MusicLayer dogs = _builder.Arrangement.WithLayer("Dogs", region);
        dogs.Scatters = true;
        ArrangementEdits edits = _builder.Build();

        edits.Apply(new TimelineChange(TimelineChangeKind.ResizeItem, _builder.ItemOf(region), null, 1, 5));
        (double Bar, double Bars) started = (region.Bar, region.Bars);
        edits.Apply(new TimelineChange(TimelineChangeKind.ResizeItem, _builder.ItemOf(region), null, 1, 3));
        (double Bar, double Bars) ended = (region.Bar, region.Bars);
        edits.Apply(new TimelineChange(TimelineChangeKind.MoveItem, _builder.ItemOf(region), null, 6, 3));

        started.Should().Be((2, 5));
        ended.Should().Be((2, 3));
        (region.Bar, region.Bars).Should().Be((7, 3));
    }

    [Fact]
    public void AnEmptyClipTakesThePickedSoundsLengthUpToTheNextClip()
    {
        _builder.Arrangement.WithSound("Music/Bass.ogg", 4).WithSound("Music/Hit.ogg", 1);
        MusicClip empty = ArrangementTimelineTestsBuilder.Clip("", 1, 1);
        MusicClip other = ArrangementTimelineTestsBuilder.Clip("", 6, 1);
        MusicLayer bass = _builder.Arrangement.WithLayer("Bass", empty, ArrangementTimelineTestsBuilder.Clip("Music/Hit.ogg", 4, 1), other);
        ArrangementEdits edits = _builder.Build();

        edits.SwapSound(new ClipPass(bass, empty, 0, 1), "Music/Bass.ogg");
        edits.SwapSound(new ClipPass(bass, other, 0, 1), "Music/Bass.ogg");

        (empty.Sound, empty.Bars).Should().Be(("Music/Bass.ogg", 3));
        other.Bars.Should().Be(4, "nothing comes after it");
    }

    [Fact]
    public void MovesAMarkerAndAddsOneOnALayer()
    {
        MusicLayer drums = _builder.Arrangement.WithLayer("Drums");
        MusicMarker marker = new() { Name = "Turn", Bar = 3 };
        _builder.Arrangement.Arrangement.Markers.Add(marker);
        ArrangementEdits edits = _builder.Build();

        edits.Apply(new TimelineChange(TimelineChangeKind.MoveItem, _builder.ItemOf(marker), null, 5.5, 0));
        edits.Complete();
        MusicMarker added = edits.AddMarker(2.25, drums);

        marker.Bar.Should().Be(6.5);
        added.Name.Should().Be("Marker 2");
        added.Bar.Should().Be(3.25);
        added.Layer.Should().Be("Drums");
    }

    [Fact]
    public void GivesAMarkerMovedOntoACuesEdgeToTheCueItStartsIn()
    {
        MusicCue street = _builder.Arrangement.WithCue("Street", 1, 8);
        MusicCue inn = _builder.Arrangement.WithCue("Inn", 9, 4);
        _builder.Arrangement.WithLayer("Drums");
        MusicMarker marker = new() { Name = "Turn", Bar = 3 };
        _builder.Arrangement.Arrangement.Markers.Add(marker);
        ArrangementEdits edits = _builder.Build();

        edits.Apply(new TimelineChange(TimelineChangeKind.MoveItem, _builder.ItemOf(marker), null, 8, 0));
        edits.Complete();
        edits.Apply(new TimelineChange(TimelineChangeKind.MoveRegion, null, _builder.RegionOf(inn), 10, 4));
        edits.Complete();

        marker.Bar.Should().Be(11, "on the edge it starts Inn, so it moves with Inn");
        street.Bar.Should().Be(1);
    }

    [Fact]
    public void LeavesAMarkerOnTheEndOfACueWhenThatCueMoves()
    {
        _builder.Arrangement.WithCue("Street", 1, 8);
        MusicCue inn = _builder.Arrangement.WithCue("Inn", 13, 4);
        MusicMarker marker = new() { Name = "Turn", Bar = 13 };
        _builder.Arrangement.Arrangement.Markers.Add(marker);
        ArrangementEdits edits = _builder.Build();

        edits.Apply(new TimelineChange(TimelineChangeKind.MoveRegion, null, _builder.RegionOf(_builder.Arrangement.Arrangement.Cues[0]), 2, 8));
        edits.Complete();

        marker.Bar.Should().Be(13, "it starts Inn, not the end of Street");
        inn.Bar.Should().Be(13);
    }

    [Fact]
    public void MovingACueTakesTheBlocksInItAlong()
    {
        MusicCue inn = _builder.Arrangement.WithCue("Inn", 9, 4);
        MusicShot key = _builder.Arrangement.WithShot("KeyFound", "Key.ogg", 10, 2);
        ArrangementEdits edits = _builder.Build();

        edits.Apply(new TimelineChange(TimelineChangeKind.MoveRegion, null, _builder.RegionOf(inn), 12, 4));
        edits.Complete();

        key.Blocks.Select(block => block.Bar).Should().Equal(14, 2);
    }

    [Fact]
    public void AddsABlockToAShotLayerOnTheBeatClickedAndSelectsIt()
    {
        MusicShot key = _builder.Arrangement.WithShot("KeyFound", "Key.ogg", 2);
        ArrangementEdits edits = _builder.Build();

        MusicShotBlock? made = edits.AddShotBlock(key, 4.6);

        made.Should().NotBeNull();
        key.Blocks.Select(block => block.Bar).Should().Equal(2, 5.5);
        _builder.Timeline.Timeline.SelectedItems.Should().ContainSingle().Which.Source.Should().Be(new ShotBlock(key, made!));
        edits.AddShotBlock(key, 4.7).Should().BeNull("a block already starts on that beat");
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void AddsABlockOnTheQuarterHourWithoutATempo()
    {
        _builder.Arrangement.Arrangement.Tempo = 0;
        MusicShot bell = _builder.Arrangement.WithShot("Bell", "Bell.ogg");
        ArrangementEdits edits = _builder.Build();

        edits.AddShotBlock(bell, 18.4);
        edits.AddShotBlock(bell, 25);

        bell.Blocks.Select(block => block.Bar).Should().Equal(19.25);
    }

    [Fact]
    public void MovesAndDeletesABlock()
    {
        MusicShot key = _builder.Arrangement.WithShot("KeyFound", "Key.ogg", 2, 6);
        ArrangementEdits edits = _builder.Build();

        edits.Apply(new TimelineChange(TimelineChangeKind.MoveItem, _builder.ItemOf(new ShotBlock(key, key.Blocks[0])), null, 3.5, 0.5));
        edits.Complete();
        edits.Apply(new TimelineChange(TimelineChangeKind.DeleteItem, _builder.ItemOf(new ShotBlock(key, key.Blocks[1])), null, 0, 0));

        key.Blocks.Select(block => block.Bar).Should().Equal(4.5);
    }

    [Fact]
    public void MakesOneShotLayerPerSoundFileNamedAfterIt()
    {
        _builder.Arrangement.WithShot("KeyFound", "Music/Other.ogg");
        ArrangementEdits edits = _builder.Build();

        MusicShot made = edits.AddShotLayer("Music/KeyFound.ogg");
        MusicShot again = edits.AddShotLayer("Music/KeyFound.ogg");

        again.Should().BeSameAs(made);
        (made.Name, made.Sound).Should().Be(("KeyFound 2", "Music/KeyFound.ogg"));
        made.Blocks.Should().BeEmpty();
        _builder.Arrangement.Arrangement.Shots.Should().HaveCount(2);
        _builder.Timeline.Timeline.Lanes.Should().Contain(lane => lane.Source == made);
    }
}
