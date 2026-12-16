using Straylight.Framework.Rules;
using Straylight.Editor.Core.Setups.Files;
using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Editor.Core.Timelines;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Timelines;

using TimelineLane = Straylight.Framework.Gameplay.Animation.Timelines.TimelineLane;

namespace Straylight.Editor.Core.Tests.Setups.Timelines;

public sealed class SetupTimelinesViewModelTests
{
    [Fact]
    public void ShowsTheFirstTimelineWithItsBindingsOverTheirLanes()
    {
        SetupTimelinesViewModel timelines = new SetupTimelinesViewModelTestsBuilder().Build();

        timelines.Chosen.Should().Be("Use.Door");
        timelines.Tabs.Select(static tab => tab.Name).Should().Equal("Use.Door");
        timelines.Rows.Select(static row => $"{row.Title} {row.Note}".TrimEnd()).Should().Equal(
            "Actor", "FullBody 2 clips", "Warp 2", "Look 1", "Reach 1", "Events 2", "Door", "Swing 1", "Events 1");
        timelines.Rows[0].IsBinding.Should().BeTrue();
        timelines.Timeline.Lanes.Should().HaveCount(9);
        timelines.Timeline.Lanes[2].Items.Select(static item => item.Label).Should().Equal("Root → Door · Reach", "Hand.Right → Door · Handle");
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

        timelines.Rows.Select(static row => row.Title).Should().Equal("Actor", "Door", "Swing", "Events");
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
        timelines.SelectionTitle.Should().Be("Hand.Right to Door · Handle");
        timelines.SelectionKind.Should().Be("Warp · Actor");
        timelines.Target.Should().Be("Door · Handle");
        timelines.TargetChoices.Should().Contain(["Door", "Door · Reach", "Door · Handle"]);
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
        status.Should().Be("Hand.Right to Door · Handle, 0.70 to 1.30 s");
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
        timelines.Target = "Door · Reach";

        builder.HandToHandle.Start.Should().BeApproximately(0.5f, 1e-6f);
        builder.HandToHandle.Length.Should().BeApproximately(0.4f, 1e-6f);
        builder.HandToHandle.Curve.Should().Be(FadeCurve.Linear);
        builder.HandToHandle.Target.Place.Should().Be(TimelinePlace.Reach);
        FindItem(timelines, builder.HandToHandle).Label.Should().Be("Hand.Right → Door · Reach");
        timelines.SelectionTitle.Should().Be("Hand.Right to Door · Reach");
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
        timelines.SelectionTitle.Should().Be("Hand.Left to Door · Handle");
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
        timelines.Rows.Select(static row => row.Title).TakeLast(3).Should().Equal("Swing", "Events", "Sound");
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
        timelines.Bindings.Select(static row => $"{row.Name} {row.Source}").Should().Equal("Actor Player", "Binding Named");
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
        timelines.PreviewBindings[1].Chosen = Choose(timelines, 1, "Ale");

        TimelinePreviewRequest request = builder.Preview.Requests[^1];
        request.Timeline.Should().Be("Use.Door");
        request.Time.Should().BeApproximately(0.5f, 1e-6f);
        request.Entities["Actor"].Should().Be(TimelineChoice.Of("Protagonist"));
        request.Entities["Door"].Should().Be(TimelineChoice.Of("Ale"));
        timelines.Rows[6].Note.Should().BeEmpty("the stand-in shows only in the preview bar");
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
        SetupTags.Name(builder.Door.Motion).Should().Be("Use.Gate");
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
        SetupTags.Name(builder.Door.Motion).Should().Be("Use.Door");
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

    [Fact]
    public void RenamesABindingInItsLanesPlacesAndStance()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.AddStance();
        timelines.SelectedBinding = timelines.Bindings[1];

        timelines.BindingName = "Actor";
        timelines.BindingName = "Gate";

        builder.Door.Bindings.Select(static binding => binding.Name).Should().Equal("Actor", "Gate");
        builder.Door.Lanes.Select(static lane => lane.Binding).Should().Equal("Actor", "Actor", "Actor", "Actor", "Actor", "Gate", "Gate");
        builder.HandToHandle.Target.Binding.Should().Be("Gate");
        ((ReachClip)builder.Door.Lanes[3].Clips[0]).Target.Binding.Should().Be("Gate");
        TimelineStances.Get(builder.Door)!.At.Binding.Should().Be("Gate");
        timelines.Bindings.Select(static row => row.Name).Should().Equal("Actor", "Gate");
        timelines.SelectedBinding!.Name.Should().Be("Gate");
        timelines.Rows[6].Title.Should().Be("Gate");
        builder.Edits.Should().Be(2);
    }

    [Fact]
    public void ChangesABindingsSourceAndWhatItAccepts()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.IsShown = true;
        timelines.SelectedBinding = timelines.Bindings[1];

        timelines.BindingAccepts = "Interactable.Door";

        SetupTags.Name(builder.Door.Bindings[1].Accepts).Should().Be("Interactable.Door");
        timelines.Bindings[1].Detail.Should().Be("Interactable.Door");
        timelines.PreviewBindings[1].Choices.Select(static choice => choice.Label).Should().Equal("Cellar Door", "Coaching Inn · storey.0.door.4");

        timelines.BindingSource = TimelineBindingSource.Named;
        timelines.BindingEntity = "Innkeeper";

        builder.Door.Bindings[1].Should().Match<TimelineBinding>(static binding => binding.Source == TimelineBindingSource.Named && binding.Entity == "Innkeeper");
        timelines.Bindings[1].Should().Match<TimelineBindingRow>(static row => row.Source == "Named" && row.Detail == "Innkeeper" && row.Icon == "Entity");
        timelines.IsNamedBinding.Should().BeTrue();
        timelines.PreviewBindings[1].IsFixed.Should().BeTrue();
        timelines.PreviewBindings[1].Chosen.Should().Be(TimelineChoice.Of("Innkeeper"));
    }

    [Fact]
    public void AddsATargetBindingFirstThenNamedOnes()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.Open("Use.Lever");

        timelines.AddBinding();
        timelines.AddBinding();

        TimelineFile lever = builder.Setup.Timelines["Use.Lever"];
        lever.Bindings.Select(static binding => $"{binding.Name} {binding.Source}").Should().Equal("Actor Player", "Binding Target", "Binding 2 Named");
        timelines.SelectedBinding!.Name.Should().Be("Binding 2");
    }

    [Fact]
    public void AddsAStanceFromTheFirstReachAndRemovesIt()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.HasStance.Should().BeFalse();

        timelines.AddStance();

        TimelineStances.Get(builder.Door).Should().NotBeNull();
        TimelineStances.Get(builder.Door)!.At.Should().Match<TimelinePlace>(static at => at.Binding == "Door" && at.Place == TimelinePlace.Reach);
        TimelineStances.Get(builder.Door)!.Limb.Should().Be("Arm.Right");
        timelines.HasStance.Should().BeTrue();
        timelines.StanceAt.Should().Be("Door · Reach");
        timelines.StanceAtChoices.Should().StartWith("Door · Reach").And.Contain("Door");
        timelines.StanceLimb.Should().Be("Arm.Right");

        timelines.StanceLimb = "Arm.Left";
        timelines.StanceDistance = 0.8;
        timelines.StanceAt = "Door";

        TimelineStances.Get(builder.Door)!.Limb.Should().Be("Arm.Left");
        TimelineStances.Get(builder.Door)!.Distance.Should().BeApproximately(0.8f, 1e-6f);
        TimelineStances.Get(builder.Door)!.At.Place.Should().BeEmpty();

        timelines.RemoveStance();

        TimelineStances.Get(builder.Door).Should().BeNull();
        timelines.HasStance.Should().BeFalse();
        builder.Edits.Should().Be(5);
    }

    [Fact]
    public void ShowsWhereTheStanceStandsAndHowShortItFalls()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        builder.Preview.Stance = (0.7f, 0.12f);
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.AddStance();

        timelines.IsShown = true;

        timelines.StanceStands.Should().Be("0.70 m");
        timelines.StanceShort.Should().Be("0.12 m");
    }

    [Fact]
    public void ANewReachTakesTheStancesLimbAndTheTargetsReach()
    {
        SetupTimelinesViewModelTestsBuilder builder = new SetupTimelinesViewModelTestsBuilder().WithLimbIk("Arm.Left");
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.SelectHeader(timelines.Rows[4]);

        timelines.AddClip();

        ReachClip reach = (ReachClip)builder.Door.Lanes[3].Clips[1];
        reach.Limb.Should().Be("Arm.Left", "the setup has a limbIk node for it");
        reach.Target.Should().Match<TimelinePlace>(static at => at.Binding == "Door" && at.Place == TimelinePlace.Reach);

        timelines.AddStance();
        timelines.StanceLimb = "Arm.Right";
        timelines.SelectHeader(timelines.Rows[4]);
        timelines.AddClip();
        timelines.SelectHeader(timelines.Rows[3]);
        timelines.AddClip();

        ((ReachClip)builder.Door.Lanes[3].Clips[2]).Limb.Should().Be("Arm.Right");
        ((LookClip)builder.Door.Lanes[2].Clips[1]).Target.Should().Match<TimelinePlace>(static at => at.Binding == "Door" && at.Place == TimelinePlace.Reach);
    }

    [Fact]
    public void EditsAReachsLimbAndTurn()
    {
        SetupTimelinesViewModelTestsBuilder builder = new SetupTimelinesViewModelTestsBuilder().WithLimbIk("Arm.Right");
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.IsShown = true;
        ReachClip reach = (ReachClip)builder.Door.Lanes[3].Clips[0];
        timelines.Timeline.Select(FindItem(timelines, reach));

        timelines.IsReach.Should().BeTrue();
        timelines.LimbChoices.Should().Equal("Arm.Right", "Arm.Left");

        timelines.ReachLimb = "Arm.Left";
        timelines.Turn = true;

        reach.Limb.Should().Be("Arm.Left");
        reach.Turn.Should().BeTrue();
    }

    [Fact]
    public void AddsOneUseEventOnThePlayersLane()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.Time = 0.45;

        timelines.CanAddUse.Should().BeTrue();
        timelines.AddUse();
        timelines.AddUse();

        builder.Door.Lanes[4].Events.Select(static moment => moment.Name).Should().Equal("Sound.Door.Handle", "Interact.Use", "Use");
        builder.Door.Lanes[4].Events[2].Time.Should().BeApproximately(0.45f, 1e-6f);
        timelines.CanAddUse.Should().BeFalse();
        timelines.SelectedEvent!.Name.Should().Be("Use");

        timelines.Open("Use.Lever");
        timelines.AddUse();

        TimelineFile lever = builder.Setup.Timelines["Use.Lever"];
        lever.Lanes[^1].Should().Match<TimelineLane>(static lane => lane.Binding == "Actor" && lane.Kind == TimelineLaneKind.Events && lane.Events.Count == 1);
    }

    [Fact]
    public void DrawsTheUseEventWithTheHand()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.Time = 0.45;

        timelines.AddUse();

        List<TimelineItem> events = timelines.Timeline.Lanes[5].Items;
        events.Select(static item => item.Icon).Should().Equal(null, null, "Hand");
    }

    [Fact]
    public void OffersItsStanceUseAndSideToTheCommandPalette()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();

        timelines.PaletteChoices.Select(static choice => choice.Name).Should().Equal("Add stance", "Add Use event");
        timelines.PaletteChoices[0].Run();
        timelines.PaletteChoices.Select(static choice => choice.Name).Should().Equal("Remove stance", "Add Use event");
        timelines.PaletteChoices.Should().OnlyContain(static choice => choice.Group == "Timeline");

        builder.Preview.TwoSided = true;
        timelines.IsShown = true;
        timelines.PaletteChoices.Select(static choice => choice.Name).Should().Contain("Other side");
        timelines.PaletteChoices.Single(static choice => choice.Name == "Other side").Run();

        timelines.OtherSide.Should().BeTrue();
        TimelineStances.Get(builder.Door).Should().NotBeNull();
    }

    [Fact]
    public void KeepsEachTimelinesStandInsApart()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.IsShown = true;
        timelines.PreviewBindings[1].Chosen = Choose(timelines, 1, "Cellar Door");
        timelines.Duplicate("Use.Door");
        timelines.PreviewBindings[1].Chosen = Choose(timelines, 1, "Cellar Key");

        timelines.Open("Use.Door");

        timelines.PreviewBindings[1].Chosen.Should().Be(TimelineChoice.Of("Cellar Door"));
        builder.StandIns.Kept[(SetupTimelinesViewModelTestsBuilder.Path, "Use.Door 2", "Door")].Should().Be(TimelineChoice.Of("Cellar Key"));
        SetupTimelinesViewModel again = builder.Build();
        again.IsShown = true;
        again.PreviewBindings[1].Chosen.Should().Be(TimelineChoice.Of("Cellar Door"));
    }

    [Fact]
    public void ListsRolesThenJointsThenNestedPlaces()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.AddStance();
        timelines.IsShown = true;
        timelines.PreviewBindings[1].Chosen = Choose(timelines, 1, "Cellar Door");

        timelines.Timeline.Select(FindItem(timelines, builder.HandToHandle));

        timelines.TargetChoices.Should().Equal("Door · Reach", "Door · Stand", "Door", "Actor", "Actor · hand_r", "Actor · head", "Door · Handle");
    }

    [Fact]
    public void MarksAClipWhosePlaceTheStandInLacks()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();
        timelines.IsShown = true;

        timelines.PreviewBindings[1].Chosen = Choose(timelines, 1, "Ale");

        FindItem(timelines, builder.HandToHandle).Warning.Should().Contain("Ale").And.Contain("Handle");
        FindItem(timelines, builder.Door.Lanes[1].Clips[0]).Warning.Should().BeEmpty();

        timelines.PreviewBindings[1].Chosen = Choose(timelines, 1, "Cellar Door");

        FindItem(timelines, builder.HandToHandle).Warning.Should().BeEmpty();
    }

    [Fact]
    public void MarksALaneWhoseStandInIsNotACharacter()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        TimelineLane looks = new() { Binding = "Door", Kind = TimelineLaneKind.Look };
        looks.Clips.Add(new LookClip { Start = 0, Length = 1, Target = new TimelinePlace { Binding = "Actor" } });
        builder.Door.Lanes.Add(looks);
        SetupTimelinesViewModel timelines = builder.Build();

        timelines.IsShown = true;

        FindItem(timelines, looks.Clips[0]).Warning.Should().Contain("not a character");
        FindItem(timelines, builder.Door.Lanes[1].Clips[0]).Warning.Should().BeEmpty();
    }

    [Fact]
    public void MarksAClipTheSetupReportsAProblemFor()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();

        TimelineItem reach = FindItem(timelines, builder.Door.Lanes[3].Clips[0]);
        reach.Warning.Should().Be("The setup has no limbIk node for Arm.Right.");
        FindItem(timelines, builder.Door.Lanes[2].Clips[0]).Warning.Should().Be("The setup has no look node.");

        builder.WithLimbIk("Arm.Right");
        timelines.Reload();

        FindItem(timelines, builder.Door.Lanes[3].Clips[0]).Warning.Should().BeEmpty();
    }

    [Fact]
    public void NamesANewTimelinesPlayerAfterTheSetup()
    {
        SetupTimelinesViewModelTestsBuilder builder = new();
        SetupTimelinesViewModel timelines = builder.Build();

        timelines.AddTimeline();

        TimelineFile added = builder.Setup.Timelines["Timeline"];
        added.Bindings.Should().ContainSingle().Which.Should().Match<TimelineBinding>(static binding => binding.Name == "Humanoid" && binding.Source == TimelineBindingSource.Player);
        added.Lanes.Should().ContainSingle().Which.Binding.Should().Be("Humanoid");
    }

    private static TimelineChoice Choose(SetupTimelinesViewModel timelines, int binding, string label) =>
        timelines.PreviewBindings[binding].Choices.First(choice => choice.Label == label);

    private static TimelineItem FindItem(SetupTimelinesViewModel timelines, object source)
    {
        IEnumerable<TimelineItem> items = timelines.Timeline.Lanes.SelectMany(static lane => lane.Items);
        return items.First(item => item.Source is TimelineClipSource found && (ReferenceEquals(found.Clip, source) || ReferenceEquals(found.Event, source)));
    }
}
