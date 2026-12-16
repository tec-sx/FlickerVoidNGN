using Straylight.Editor.Assets.Clips;
using Straylight.Editor.Core.Timelines;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Extensions.Gameplay.Character.Tests;
using Straylight.Extensions.Gameplay.Character;
using FlickerVoid.Tools.Builder.Formats;

namespace Straylight.Editor.Assets.Tests.Clips;

public sealed class ClipDockViewModelTests : IDisposable
{
    private readonly ClipToolViewModelTestsBuilder _builder = new();

    [Fact]
    public void TheLanesAreTheEventsTheWarpWindowsAndACurveEachWithItsKeys()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();
        clip.AddWarpCommand.Execute(null);
        clip.WarpTo = 0.5f;
        ClipDockViewModel dock = new(clip);

        dock.Timeline.Lanes.Select(static lane => lane.Name).Should().Equal("Events", "Warp windows", "IK.Arm.Right");
        TimelineLane events = dock.Timeline.Lanes[0];
        events.Detail.Should().Be("2");
        events.Items.Select(static item => item.Label).Should().Equal("Footstep.Left", "Footstep.Right");
        events.Items.Select(static item => item.Start).Should().Equal([1.5, 0.2f]);
        events.Items.Should().OnlyContain(static item => item.Kind == TimelineKinds.Marker);
        TimelineItem warp = dock.Timeline.Lanes[1].Items.Single();
        warp.Length.Should().BeApproximately(0.5, 1e-6);
        warp.Label.Should().Be(" to ");
        TimelineLane curve = dock.Timeline.Lanes[2];
        curve.Detail.Should().Be("0.00 to 1.00");
        curve.Items.Count(static item => item.Kind == TimelineKinds.Key).Should().Be(2);
        curve.Items.Single(static item => item.Kind == ClipDockViewModel.CurveKind).CanMove.Should().BeFalse();
    }

    [Fact]
    public void DraggingAnEventRetimesItAndDeleteRemovesIt()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();
        ClipDockViewModel dock = new(clip);
        TimelineItem left = dock.Timeline.Lanes[0].Items[0];

        dock.Apply(new TimelineChange(TimelineChangeKind.MoveItem, left, null, 1.2, 0));
        dock.Complete();

        _builder.Open().Document.File.Events.Select(static found => found.Time).Should().Equal(0.2f, 1.2f);
        TimelineItem right = dock.Timeline.Lanes[0].Items.Single(static item => item.Label == "Footstep.Right");
        dock.Apply(new TimelineChange(TimelineChangeKind.DeleteItem, right, null, right.Start, 0));
        dock.Complete();
        _builder.Open().Document.File.Events.Select(static found => found.Name).Should().Equal("Footstep.Left");
    }

    [Fact]
    public void DeletingSeveralItemsAtOnceDeletesEachAsked()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();
        clip.NewTime = 0.8f;
        clip.AddEventCommand.Execute(null);
        ClipDockViewModel dock = new(clip);
        TimelineItem first = dock.Timeline.Lanes[0].Items.Single(static item => item.Label == "Footstep.Right");
        TimelineItem second = dock.Timeline.Lanes[0].Items.Single(static item => item.Label == "Event");

        dock.Apply(new TimelineChange(TimelineChangeKind.DeleteItem, first, null, first.Start, 0));
        dock.Apply(new TimelineChange(TimelineChangeKind.DeleteItem, second, null, second.Start, 0));
        dock.Complete();

        _builder.Open().Document.File.Events.Select(static found => found.Name).Should().Equal("Footstep.Left");
        clip.Document.History.CanUndo.Should().BeTrue();
    }

    [Fact]
    public void AnEventDraggedPastAnotherKeepsBeingTheOneDragged()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();
        ClipDockViewModel dock = new(clip);
        TimelineItem right = dock.Timeline.Lanes[0].Items.Single(static item => item.Label == "Footstep.Right");

        dock.Apply(new TimelineChange(TimelineChangeKind.MoveItem, right, null, 1.0, 0));
        dock.Apply(new TimelineChange(TimelineChangeKind.MoveItem, right, null, 1.8, 0));
        dock.Complete();

        ClipFile file = _builder.Open().Document.File;
        file.Events.Select(static found => found.Name).Should().Equal("Footstep.Left", "Footstep.Right");
        file.Events.Select(static found => found.Time).Should().Equal(1.5f, 1.8f);
    }

    [Fact]
    public void AWarpWindowMovesAndResizesAndAKeyRetimes()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();
        clip.AddWarpCommand.Execute(null);
        clip.WarpTo = 0.5f;
        ClipDockViewModel dock = new(clip);

        TimelineItem warp = dock.Timeline.Lanes[1].Items.Single();
        dock.Apply(new TimelineChange(TimelineChangeKind.MoveItem, warp, null, 0.25, warp.Length));
        warp = dock.Timeline.Lanes[1].Items.Single();
        dock.Apply(new TimelineChange(TimelineChangeKind.ResizeItem, warp, null, 0.25, 1));
        TimelineItem key = dock.Timeline.Lanes[2].Items.Last(static item => item.Kind == TimelineKinds.Key);
        dock.Apply(new TimelineChange(TimelineChangeKind.MoveItem, key, null, 0.9, 0));

        ClipFile file = _builder.Open().Document.File;
        file.Warps.Single().From.Should().BeApproximately(0.25f, 1e-6f);
        file.Warps.Single().To.Should().BeApproximately(1.25f, 1e-6f);
        file.Curves["IK.Arm.Right"][1].Time.Should().BeApproximately(0.9f, 1e-6f);
    }

    [Fact]
    public void PlayingMovesTheCursorAndStopsAtTheEndUnlessItLoops()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();
        ClipDockViewModel dock = new(clip);
        dock.Duration.Should().BeApproximately(1.5, 1e-6);

        dock.TogglePlay();
        dock.Tick(TimeSpan.FromSeconds(1));

        dock.IsPlaying.Should().BeTrue();
        dock.Time.Should().BeApproximately(1, 1e-6);
        dock.Timeline.Playhead.Should().BeApproximately(1, 1e-6);
        dock.PositionText.Should().Be("0:01.00");

        dock.Tick(TimeSpan.FromSeconds(1));

        dock.IsPlaying.Should().BeFalse();
        dock.Time.Should().BeApproximately(1.5, 1e-6);

        dock.IsLooping = true;
        dock.Speed = 0.5;
        dock.TogglePlay();
        dock.Tick(TimeSpan.FromSeconds(1));

        dock.IsPlaying.Should().BeTrue();
        dock.Time.Should().BeApproximately(0.5, 1e-6);
    }

    [Fact]
    public void AnEditInTheTabShowsOnTheLanes()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();
        ClipDockViewModel dock = new(clip);

        dock.MoveTo(0.75);
        clip.AddEventCommand.Execute(null);

        dock.Timeline.Lanes[0].Items.Should().HaveCount(3);
        TimelineItem added = dock.Timeline.Lanes[0].Items.Single(static item => item.IsSelected);
        added.Label.Should().Be("Event");
        added.Start.Should().BeApproximately(0.75, 1e-6);
    }

    [Fact]
    public void ABuiltClipShowsItsFootstepsAndFrames()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().WithBuilt().Open();
        ClipDockViewModel dock = new(clip);

        TimelineLane footsteps = dock.Timeline.Lanes.Single(static lane => lane.Name == "Footsteps");
        footsteps.Detail.Should().Be("planted");
        footsteps.Items.Select(static item => item.Label).Should().Equal("Left", "Right");
        footsteps.Items.Select(static item => item.Row).Should().Equal(0, 1);
        footsteps.Items.Should().OnlyContain(static item => !item.CanMove && item.Rows == 2);
        dock.Duration.Should().BeApproximately(1, 1e-6);
        dock.MoveTo(0.5);
        dock.FrameText.Should().Be("frame 15 of 31");
        ClipFootstep left = ClipFootsteps.Measure(clip.Document.Built!).First(static step => step.Side == "Left");
        dock.MoveTo((left.Start + left.End) / 2);
        dock.IsPlanted("Left").Should().BeTrue();
    }

    [Fact]
    public void TheCompressionTabIsMadeTheFirstTimeItShows()
    {
        ClipToolViewModel clip = _builder.WithOpenDoor().Open();
        int made = 0;
        ClipDockViewModel dock = new(clip, () =>
        {
            made++;
            return _builder.OpenCompression(clip);
        });

        dock.Compression.Should().BeNull();
        dock.ShowsCompression = true;
        dock.ShowsCompression = false;
        dock.ShowsCompression = true;

        made.Should().Be(1);
        dock.Compression.Should().NotBeNull();
        dock.ShowsLanes.Should().BeFalse();
    }

    public void Dispose() => _builder.Dispose();
}
