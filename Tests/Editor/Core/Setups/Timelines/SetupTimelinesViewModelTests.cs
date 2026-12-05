using FlickerVoid.Editor.Core.Setups.Timelines;
using FlickerVoid.Editor.Core.Timelines;
using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Graphs;
using FlickerVoid.Engine.Animation.Timelines;

using TimelineLane = FlickerVoid.Engine.Animation.Timelines.TimelineLane;

namespace FlickerVoid.Editor.Core.Tests.Setups.Timelines;

public sealed class SetupTimelinesViewModelTests
{
    [Fact]
    public void ShowsTheFirstTimelineWithItsBindingsOverTheirLanes()
    {
        SetupTimelinesViewModel timelines = new SetupTimelinesViewModelTestsBuilder().Build();

        timelines.Chosen.Should().Be("Use.Door");
        timelines.Tabs.Select(static tab => tab.Name).Should().Equal("Use.Door");
        timelines.Rows.Select(static row => $"{row.Title} {row.Note}").Should().Equal(
            "Actor Protagonist", "FullBody 2 clips", "Warp 2", "Look 1", "Reach 1", "Events 2", "Door Cellar Door", "Clip 1", "Events 1");
        timelines.Rows[0].IsBinding.Should().BeTrue();
        timelines.Timeline.Lanes.Should().HaveCount(9);
        timelines.Timeline.Lanes[2].Items.Select(static item => item.Label).Should().Equal("Root → Use point", "Hand.Right → Handle");
        timelines.Timeline.Lanes[5].Items.Select(static item => item.Label).Should().Equal("Sound.Door.Handle", "Interact.Use");
        timelines.Timeline.Lanes[5].Items.Should().OnlyContain(static item => item.IsPoint);
    }

    [Fact]
    public void StacksTheOverlappingClipsOfAPlayLaneInTwoRows()
    {
        SetupTimelinesViewModel timelines = new SetupTimelinesViewModelTestsBuilder().Build();

        List<TimelineItem> body = timelines.Timeline.Lanes[1].Items;

        body.Select(static item => (item.Label, item.Row, item.Rows)).Should().Equal(("Reach_Door", 0, 2), ("OpenDoor", 1, 2));
        timelines.Rows[1].Height.Should().BeGreaterThan(timelines.Rows[2].Height);
        timelines.Timeline.Lanes[1].Height.Should().Be(timelines.Rows[1].Height);
    }

    [Fact]
    public void FoldsABindingsLanesUnderIt()
    {
        SetupTimelinesViewModel timelines = new SetupTimelinesViewModelTestsBuilder().Build();

        timelines.ToggleFold(timelines.Rows[0]);

        timelines.Rows.Select(static row => row.Title).Should().Equal("Actor", "Door", "Clip", "Events");
        timelines.Rows[0].IsFolded.Should().BeTrue();
    }

    [Fact]
    public void TellsTheTimeAsTheTransportShowsIt()
    {
        SetupTimelinesViewModel timelines = new SetupTimelinesViewModelTestsBuilder().Build();

        timelines.Time = 1.05;

        timelines.PositionText.Should().Be("0:01.05");
        timelines.TimeText.Should().Be("frame 32 of 72");
        timelines.Timeline.Cursor.Should().Be(1.05);
        timelines.Timeline.Scale.Format(0).Should().Be("0.0");
    }

    [Fact]
    public void ScrubbingTheTimelineMovesTheTime()
    {
        SetupTimelinesViewModel timelines = new SetupTimelinesViewModelTestsBuilder().Build();

        timelines.Timeline.MoveCursor(0.5);

        timelines.Time.Should().Be(0.5);
    }

    [Fact]
    public void ShowsTheSelectedClipInTheClipTab()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        string status = "";
        timelines.StatusChanged += text => status = text;

        timelines.Timeline.Select(FindItem(timelines, builder.HandToHandle));

        timelines.SelectedClip.Should().BeSameAs(builder.HandToHandle);
        timelines.SelectionTitle.Should().Be("Hand.Right to Handle");
        timelines.SelectionKind.Should().Be("Warp · Actor");
        timelines.Target.Should().Be("Door · Handle");
        timelines.TargetChoices.Should().Contain(["Door", "Door · Use point", "Door · Handle"]);
        timelines.ClipStart.Should().BeApproximately(0.7, 1e-6);
        timelines.ClipLength.Should().BeApproximately(0.6, 1e-6);
        timelines.ClipBlendOut.Should().BeApproximately(0.15, 1e-6);
        timelines.IsEase.Should().BeTrue();
        timelines.Form!.Title.Should().Be("Warp");
        timelines.Form.Fields.Select(static field => field.Label).Should().NotContain(["Joint", "Channels", "Start", "Length", "End"]);
        timelines.Form.Objects.Should().BeEmpty();
        timelines.IsWarp.Should().BeTrue();
        timelines.Joint.Should().Be("Hand.Right");
        timelines.IsWarpBoth.Should().BeTrue();
        timelines.Rows[2].IsSelected.Should().BeTrue();
        status.Should().Be("Hand.Right to Handle, 0.70 to 1.30 s");
    }

    [Fact]
    public void ShowsTheSelectedEventInTheClipTab()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        TimelineEvent use = builder.Door.Lanes[4].Events[1];

        timelines.Timeline.Select(FindItem(timelines, use));

        timelines.SelectedEvent.Should().BeSameAs(use);
        timelines.HasClip.Should().BeFalse();
        timelines.SelectionTitle.Should().Be("Interact.Use");
        timelines.SelectionKind.Should().Be("Events · Actor");
        timelines.ClipStart.Should().BeApproximately(1.3, 1e-6);
    }

    [Fact]
    public void DraggingAClipMovesItAsOneEdit()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        TimelineItem item = FindItem(timelines, builder.HandToHandle);

        timelines.Apply(new TimelineChange(TimelineChangeKind.MoveItem, item, null, 0.8, item.Length));
        timelines.Apply(new TimelineChange(TimelineChangeKind.MoveItem, item, null, 0.9, item.Length));
        timelines.Complete();

        builder.HandToHandle.Start.Should().BeApproximately(0.9f, 1e-6f);
        item.Start.Should().BeApproximately(0.9, 1e-6);
        builder.Edits.Should().Be(1);
        timelines.Tabs[0].IsUnsaved.Should().BeTrue();
    }

    [Fact]
    public void ResizingKeepsAClipAFrameLongAndAfterTheStart()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        TimelineItem item = FindItem(timelines, builder.HandToHandle);

        timelines.Apply(new TimelineChange(TimelineChangeKind.ResizeItem, item, null, -0.2, 0));
        timelines.Complete();

        builder.HandToHandle.Start.Should().Be(0);
        builder.HandToHandle.Length.Should().BeApproximately(1 / 30f, 1e-6f);
    }

    [Fact]
    public void DeletingAClipTakesItOffItsLane()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.Timeline.Select(FindItem(timelines, builder.HandToHandle));

        TimelineEdit.DeleteSelected(timelines.Timeline);

        builder.Door.Lanes[1].Clips.Should().ContainSingle();
        timelines.Timeline.Lanes[2].Items.Should().ContainSingle();
        timelines.SelectedClip.Should().BeNull();
        timelines.Rows[2].Note.Should().Be("1");
        builder.Edits.Should().Be(1);
    }

    [Fact]
    public void EditingTheClipTabChangesTheClipAndItsLane()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.Timeline.Select(FindItem(timelines, builder.HandToHandle));

        timelines.ClipStart = 0.5;
        timelines.ClipLength = 0.4;
        timelines.IsLinear = true;
        timelines.Target = "Door · Use point";

        builder.HandToHandle.Start.Should().BeApproximately(0.5f, 1e-6f);
        builder.HandToHandle.Length.Should().BeApproximately(0.4f, 1e-6f);
        builder.HandToHandle.Curve.Should().Be(FadeCurve.Linear);
        builder.HandToHandle.Target.Place.Should().Be(TimelinePlace.UsePoint);
        FindItem(timelines, builder.HandToHandle).Label.Should().Be("Hand.Right → Use point");
        timelines.SelectionTitle.Should().Be("Hand.Right to Use point");
        builder.Edits.Should().Be(4);
    }

    [Fact]
    public void EditsAWarpsJointAndWhatItWarps()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.Timeline.Select(FindItem(timelines, builder.HandToHandle));

        timelines.IsWarpRotation = true;
        timelines.Joint = "Hand.Left";

        builder.HandToHandle.Channels.Should().Be(WarpChannels.Rotation);
        builder.HandToHandle.Joint.Should().Be("Hand.Left");
        timelines.IsWarpBoth.Should().BeFalse();
        timelines.SelectionTitle.Should().Be("Hand.Left to Handle");
        builder.Edits.Should().Be(2);
    }

    [Fact]
    public void PicksAWarpsJointOnTheStage()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.Timeline.Select(FindItem(timelines, builder.HandToHandle));
        timelines.IsPickingJoint = true;

        timelines.PickJoint("Lower.Arm.Right");

        builder.HandToHandle.Joint.Should().Be("Lower.Arm.Right");
        timelines.IsPickingJoint.Should().BeFalse();
    }

    [Fact]
    public void SnapsTheSelectedClipToWholeFrames()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.Timeline.Select(FindItem(timelines, builder.HandToHandle));
        timelines.ClipStart = 0.71;
        timelines.ClipLength = 0.62;

        timelines.SnapToFrames();

        builder.HandToHandle.Start.Should().BeApproximately(21 / 30f, 1e-6f);
        builder.HandToHandle.Length.Should().BeApproximately(19 / 30f, 1e-6f);
        builder.Edits.Should().Be(3);
    }

    [Fact]
    public void AddsAClipOfTheSelectedLanesKindAtTheTime()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.SelectHeader(timelines.Rows[3]);
        timelines.Time = 1.8;

        timelines.AddClip();

        TimelineLane look = builder.Door.Lanes[2];
        look.Clips.Should().HaveCount(2);
        look.Clips[1].Should().BeOfType<LookClip>().Which.Start.Should().BeApproximately(1.8f, 1e-6f);
        ((LookClip)look.Clips[1]).Target.Binding.Should().Be("Door");
        timelines.SelectedClip.Should().BeSameAs(look.Clips[1]);
        FindItem(timelines, look.Clips[1]).IsSelected.Should().BeTrue();
        builder.Edits.Should().Be(1);
    }

    [Fact]
    public void AddsAnEventOnAnEventsLaneWhereItIsDoubleClicked()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();

        timelines.AddAt(builder.Door.Lanes[6], 2.3);

        builder.Door.Lanes[6].Events.Select(static moment => moment.Name).Should().Equal("Door.Opened", "Event");
        timelines.SelectedEvent!.Time.Should().BeApproximately(2.3f, 1e-6f);
    }

    [Fact]
    public void AddsALaneUnderTheSelectedLanesBinding()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.SelectHeader(timelines.Rows[7]);

        timelines.AddLane(TimelineLaneKind.Sound);

        builder.Door.Lanes.Should().HaveCount(8);
        builder.Door.Lanes[^1].Should().Match<TimelineLane>(static lane => lane.Binding == "Door" && lane.Kind == TimelineLaneKind.Sound);
        timelines.Rows.Select(static row => row.Title).TakeLast(3).Should().Equal("Clip", "Events", "Sound");
        timelines.SelectedLane.Should().BeSameAs(builder.Door.Lanes[^1]);
    }

    [Fact]
    public void AddsAPlayLaneIntoTheSetupsFirstScope()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.SelectHeader(timelines.Rows[0]);

        timelines.AddLane(TimelineLaneKind.Play);

        TimelineLane added = builder.Door.Lanes[5];
        added.Should().Match<TimelineLane>(static lane => lane.Binding == "Actor" && lane.Scope == "FullBody");
    }

    [Fact]
    public void AddsAndRemovesBindings()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();

        timelines.AddBinding();
        timelines.RemoveBinding(timelines.Bindings[1]);

        builder.Door.Bindings.Select(static binding => binding.Name).Should().Equal("Actor", "Binding");
        builder.Door.Lanes.Should().OnlyContain(static lane => lane.Binding == "Actor");
        timelines.Bindings.Select(static row => $"{row.Name} {row.Source}").Should().Equal("Actor who plays it", "Binding given");
        timelines.PreviewBindings.Select(static binding => binding.Name).Should().Equal("Actor", "Binding");
        builder.Edits.Should().Be(2);
    }

    [Fact]
    public void ListsTheTimelinesInFoldersByTheFirstPartOfTheirNames()
    {
        SetupTimelinesViewModel timelines = new SetupTimelinesViewModelTestsBuilder().Build();

        timelines.Folders.Select(static folder => $"{folder.Name} {folder.Count}").Should().Equal("Sit 2", "Use 5");
        timelines.Folders[0].Items.Select(static item => $"{item.Name} {item.Detail}").Should().Equal("Sit.Bench hold", "Sit.Chair hold");
        timelines.Folders[1].Items[0].Should().Match<TimelineListItem>(static item => item.Name == "Use.Door" && item.Detail == "2.40 s" && item.IsChosen);

        timelines.Filter = "door";

        timelines.Folders.Should().ContainSingle().Which.Items.Select(static item => item.Name).Should().Equal("Use.Door", "Use.Door_OneHand");
    }

    [Fact]
    public void OpensTimelinesInTabsAndClosesThem()
    {
        SetupTimelinesViewModel timelines = new SetupTimelinesViewModelTestsBuilder().Build();

        timelines.Open("Use.Lever");
        timelines.PickedTimeline = "Sit.Chair";

        timelines.Tabs.Select(static tab => tab.Name).Should().Equal("Use.Door", "Use.Lever", "Sit.Chair");
        timelines.Chosen.Should().Be("Sit.Chair");
        timelines.Tabs[2].IsChosen.Should().BeTrue();

        timelines.CloseTab(timelines.Tabs[2]);

        timelines.Chosen.Should().Be("Use.Lever");
        timelines.Rows.Select(static row => row.Title).Should().Equal("Actor", "FullBody");
    }

    [Fact]
    public void AddsRenamesDuplicatesAndDeletesTimelines()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();

        timelines.AddTimeline();
        timelines.Chosen.Should().Be("Timeline");
        builder.Setup.Timelines["Timeline"].Bindings.Should().ContainSingle(static binding => binding.Source == TimelineBindingSource.Player);

        timelines.Rename("Timeline", "Use.Window").Should().BeTrue();
        timelines.Rename("Use.Window", "Use.Door").Should().BeFalse();
        timelines.Duplicate("Use.Door");
        timelines.Delete("Use.Window");

        builder.Setup.Timelines.Keys.Should().Contain("Use.Door 2").And.NotContain(["Timeline", "Use.Window"]);
        builder.Setup.Timelines["Use.Door 2"].Lanes.Should().HaveCount(7).And.NotContain(builder.Door.Lanes);
        timelines.Tabs.Select(static tab => tab.Name).Should().Equal("Use.Door", "Use.Door 2");
        timelines.Names.Should().Contain("Use.Door 2");
        builder.Edits.Should().Be(4);
    }

    [Fact]
    public void PlaysToTheEndAndStopsThereOrGoesRound()
    {
        SetupTimelinesViewModel timelines = new SetupTimelinesViewModelTestsBuilder().Build();

        timelines.TogglePlay();
        timelines.Tick(1);
        timelines.Time.Should().BeApproximately(1, 1e-9);

        timelines.Tick(2);
        timelines.Time.Should().BeApproximately(2.4, 1e-6);
        timelines.IsPlaying.Should().BeFalse();

        timelines.IsLooping = true;
        timelines.Speed = 2;
        timelines.TogglePlay();
        timelines.Tick(0.5);
        timelines.Time.Should().BeApproximately(1, 1e-6);
        timelines.Tick(0.8);
        timelines.Time.Should().BeApproximately(0.2, 1e-6);

        timelines.Stop();
        timelines.Stop();
        timelines.Time.Should().Be(0);
    }

    [Fact]
    public void SnapsDragsToFramesTenthsOrNothing()
    {
        SetupTimelinesViewModel timelines = new SetupTimelinesViewModelTestsBuilder().Build();

        double frame = timelines.Timeline.Scale.GetSnapStep(timelines.Timeline.Range);
        timelines.Snap = AnimationSnap.Tenth;
        double tenth = timelines.Timeline.Scale.GetSnapStep(timelines.Timeline.Range);
        timelines.Snap = AnimationSnap.Off;

        frame.Should().BeApproximately(1 / 30.0, 1e-9);
        tenth.Should().Be(0.1);
        timelines.Timeline.Snaps.Should().BeFalse();
    }

    [Fact]
    public void AsksThePreviewForTheTimeOnTheEntitiesChosenWhileShown()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();

        timelines.Time = 0.2;
        builder.Preview.Requests.Should().BeEmpty();

        timelines.IsShown = true;
        timelines.Time = 0.5;
        timelines.PreviewBindings[1].Chosen = "Ale";

        TimelinePreviewRequest request = builder.Preview.Requests[^1];
        request.Timeline.Should().Be("Use.Door");
        request.Time.Should().BeApproximately(0.5f, 1e-6f);
        request.Entities.Should().Contain(new KeyValuePair<string, string>("Actor", "Protagonist")).And.Contain(new KeyValuePair<string, string>("Door", "Ale"));
        timelines.Rows[6].Note.Should().Be("Ale");
        timelines.Shot.Should().NotBeNull();

        timelines.IsShown = false;
        builder.Preview.Closes.Should().Be(1);
        timelines.Shot.Should().BeNull();
    }

    [Fact]
    public void AnEditPlaysTheEditedSetupInThePreview()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.IsShown = true;
        int before = builder.Preview.Requests[^1].Revision;
        timelines.Timeline.Select(FindItem(timelines, builder.HandToHandle));

        timelines.ClipStart = 0.6;

        builder.Preview.Requests[^1].Revision.Should().BeGreaterThan(before);
        builder.Preview.Requests[^1].Chosen.Should().BeSameAs(builder.HandToHandle);
    }

    [Fact]
    public void EditsTheTimelinesOwnValues()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();

        timelines.LengthText.Should().Be("2.40 s");
        timelines.Motion.Should().Be("Use.Door");
        timelines.CutUntilChoices.Should().Equal("", "Sound.Door.Handle", "Interact.Use", "Door.Opened");
        timelines.MotionChoices.Should().StartWith("").And.Contain(["Use.Door", "Use.Lever", "Sit.Chair"]);

        timelines.IsHold = true;
        timelines.CanBeCut = false;
        timelines.Motion = "Use.Gate";
        timelines.CutUntil = "Door.Opened";

        builder.Door.AtEnd.Should().Be(TimelineEnd.Hold);
        builder.Door.CanBeCut.Should().BeFalse();
        builder.Door.Motion.Name.Should().Be("Use.Gate");
        builder.Door.CutUntil.Should().Be("Door.Opened");
        builder.Edits.Should().Be(4);
    }

    [Fact]
    public void AnEditKeepsThePickersChoicesAndAClearedChoiceChangesNothing()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.Timeline.Select(FindItem(timelines, builder.HandToHandle));
        IReadOnlyList<string> motions = timelines.MotionChoices;
        IReadOnlyList<string> cuts = timelines.CutUntilChoices;
        IReadOnlyList<string> targets = timelines.TargetChoices;

        timelines.ClipStart = 0.5;
        timelines.Motion = null!;
        timelines.CutUntil = null!;
        timelines.Target = null;

        timelines.MotionChoices.Should().BeSameAs(motions);
        timelines.CutUntilChoices.Should().BeSameAs(cuts);
        timelines.TargetChoices.Should().BeSameAs(targets);
        builder.Door.Motion.Name.Should().Be("Use.Door");
        builder.Door.CutUntil.Should().Be("Interact.Use");
        builder.Edits.Should().Be(1);
    }

    [Fact]
    public void ReadsTheFileAgainAfterAnUndo()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.Open("Use.Lever");

        builder.Setup.Timelines.Remove("Use.Lever");
        builder.Door.Lanes.RemoveAt(4);
        timelines.Reload();

        timelines.Tabs.Select(static tab => tab.Name).Should().Equal("Use.Door");
        timelines.Chosen.Should().Be("Use.Door");
        timelines.Rows.Should().HaveCount(8);
    }

    private static TimelineItem FindItem(SetupTimelinesViewModel timelines, object source)
    {
        IEnumerable<TimelineItem> items = timelines.Timeline.Lanes.SelectMany(static lane => lane.Items);
        return items.First(item => item.Source is TimelineClipSource found && (ReferenceEquals(found.Clip, source) || ReferenceEquals(found.Event, source)));
    }
}
