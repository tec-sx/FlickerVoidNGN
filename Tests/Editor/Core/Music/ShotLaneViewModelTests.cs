using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Editor.Core.Timelines;
using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Tests.Music;

public sealed class ShotLaneViewModelTests
{
    private readonly ShotLaneViewModelTestsBuilder _builder = new();

    [Fact]
    public void IsALaneOutsideTheLoopInTheShotsColour()
    {
        TimelineLane lane = _builder.Build().Lane;

        lane.Name.Should().Be("Shots");
        lane.Detail.Should().Be("live, outside the loop");
        lane.Icon.Should().Be("Zap");
        lane.Tint.Should().Be(ShotLaneViewModel.Tint);
        lane.Height.Should().Be(ShotLaneViewModel.Height);
        lane.IsRaised.Should().BeTrue();
        lane.Items.Should().BeEmpty("nothing is stored on the lane");
    }

    [Fact]
    public void PulsesAQueuedShotAtTheLineItWaitsFor()
    {
        _builder.WithShots("Crash");
        ShotLaneViewModel shots = _builder.Build();

        shots.Handle(ShotLaneViewModelTestsBuilder.Queued("Crash", 0.6, 1.4), 5.4);

        TimelineItem item = shots.Lane.Items.Should().ContainSingle().Subject;
        (item.Start, item.Length, item.Label, item.Icon).Should().Be((6.0, 1.4, "Crash · bar 7", "Hourglass"));
        item.Kind.Should().Be(TimelineKinds.Shot);
        item.IsQueued.Should().BeTrue();
        item.CanMove.Should().BeFalse();
        item.Source.Should().Be(_builder.Arrangement.Shots[0]);
        shots.GetPlay("Crash").Should().Be(new ShotPlay(RegionState.Queued, 0.6));
    }

    [Fact]
    public void DrawsAPlayingShotFromItsBarFillingAsItPlaysThenLetsItGo()
    {
        _builder.WithShots("Bell");
        ShotLaneViewModel shots = _builder.Build();
        shots.Handle(ShotLaneViewModelTestsBuilder.Queued("Bell", 0.4, 1.9), 3.6);

        shots.Handle(ShotLaneViewModelTestsBuilder.Started("Bell", 1.9), 4.02);

        TimelineItem item = shots.Lane.Items.Should().ContainSingle().Subject;
        (item.Start, item.Length, item.Label, item.Icon, item.IsQueued).Should().Be((4.0, 1.9, "Bell · from bar 5", null, false));
        item.Progress.Should().Be(0);
        shots.GetPlay("Bell").State.Should().Be(RegionState.Live);

        shots.Tick(5.3, 1.3);

        item.Progress.Should().BeApproximately(1.3 / 1.9, 1e-9);

        shots.Handle(ShotLaneViewModelTestsBuilder.Ended("Bell"), 5.9);

        shots.Lane.Items.Should().BeEmpty();
        shots.GetPlay("Bell").State.Should().Be(RegionState.Idle);
    }

    [Fact]
    public void DrawsAShotOfAnArrangementOnTheHoursAtItsTimeForItsSoundsLengthWideEnoughToRead()
    {
        _builder.Arrangement.Tempo = 0;
        _builder.Arrangement.Cues.Clear();
        _builder.WithShots("Bell");
        _builder.Lengths["Music/Bell.ogg"] = 3.0 / 3600;
        ShotLaneViewModel shots = _builder.Build();

        shots.Handle(ShotLaneViewModelTestsBuilder.Queued("Bell", 0, 0), 18.5);
        shots.Handle(ShotLaneViewModelTestsBuilder.Started("Bell", 0), 18.5);

        TimelineItem item = shots.Lane.Items.Should().ContainSingle().Subject;
        (item.Start, item.Label).Should().Be((18.5, "Bell · from 18:30"));
        item.Length.Should().BeApproximately(3.0 / 3600, 1e-12);
        item.MinWidth.Should().Be(ShotLaneViewModel.MinWidth);
    }

    [Fact]
    public void ShowsAShotFiredAgainWhilePlayingAsOneItemRestarted()
    {
        _builder.WithShots("Bell");
        ShotLaneViewModel shots = _builder.Build();
        shots.Handle(ShotLaneViewModelTestsBuilder.Started("Bell", 2), 4);
        shots.Tick(4.5, 0.5);

        shots.Handle(ShotLaneViewModelTestsBuilder.Queued("Bell", 0.5, 2), 4.5);
        shots.Lane.Items.Should().HaveCount(2, "it plays on while it waits to start over");
        shots.Handle(ShotLaneViewModelTestsBuilder.Started("Bell", 2), 5);

        TimelineItem item = shots.Lane.Items.Should().ContainSingle().Subject;
        item.Start.Should().Be(5);
        item.Progress.Should().Be(0);
    }

    [Fact]
    public void DrawsAShotThatOutlastsTheLoopsWrapOnFromTheWrapsStart()
    {
        _builder.WithShots("Bell");
        ShotLaneViewModel shots = _builder.Build();
        shots.Handle(ShotLaneViewModelTestsBuilder.Started("Bell", 2), 7.5);
        shots.Tick(7.9, 0.4);

        shots.Tick(0.3, 0.4);

        TimelineItem item = shots.Lane.Items.Should().ContainSingle().Subject;
        item.Start.Should().Be(0, "the loop of Street starts again at its first bar");
        item.Length.Should().BeApproximately(1.5, 1e-9, "what is left of it, and the part played since the wrap");
        item.Progress.Should().BeApproximately(0.2, 1e-9);
    }

    [Fact]
    public void KeepsAPlayingShotWhereItStartedWhenThePlayheadTrailsItABit()
    {
        _builder.WithShots("Bell");
        ShotLaneViewModel shots = _builder.Build();
        shots.Tick(4.2, 0.01);
        shots.Handle(ShotLaneViewModelTestsBuilder.Started("Bell", 2), 4.25);

        shots.Tick(4.22, 0.02);

        TimelineItem item = shots.Lane.Items.Should().ContainSingle().Subject;
        (item.Start, item.Length).Should().Be((4.25, 2.0), "what is heard runs a little ahead of the playhead, which is no wrap");
        item.Progress.Should().BeApproximately(0.01, 1e-9);
    }

    [Fact]
    public void PutsAQueuedShotOnTheBeatItWaitsForWhenThePlayheadTrailsWhatIsHeard()
    {
        _builder.WithShots("Bell");
        ShotLaneViewModel shots = _builder.Build();

        shots.Handle(ShotLaneViewModelTestsBuilder.Queued("Bell", 0.47, 1.9), 4.54);

        TimelineItem item = shots.Lane.Items.Should().ContainSingle().Subject;
        (item.Start, item.Label).Should().Be((5.0, "Bell · bar 6"));
    }

    [Fact]
    public void PutsAQueuedShotWhoseLineIsPastTheLoopsEndAtItsStart()
    {
        _builder.WithShots("Crash");
        ShotLaneViewModel shots = _builder.Build();

        shots.Handle(ShotLaneViewModelTestsBuilder.Queued("Crash", 0.4, 1), 7.6);

        TimelineItem item = shots.Lane.Items.Should().ContainSingle().Subject;
        item.Start.Should().Be(0);
        item.Label.Should().Be("Crash · bar 1");
    }

    [Fact]
    public void CountsDownAQueuedShotsWaitAsTheMusicPlays()
    {
        _builder.WithShots("Crash");
        ShotLaneViewModel shots = _builder.Build();
        shots.Handle(ShotLaneViewModelTestsBuilder.Queued("Crash", 3.2, 1), 0.8);

        shots.Tick(1.8, 1);

        shots.GetPlay("Crash").Wait.Should().BeApproximately(2.2, 1e-9);
    }

    [Fact]
    public void StacksShotsAtOnceInUpToThreeRowsAndMoreShareTheLast()
    {
        _builder.WithShots("Bell", "Crash", "Clang", "Key");
        ShotLaneViewModel shots = _builder.Build();

        foreach (MusicShot shot in _builder.Arrangement.Shots)
        {
            shots.Handle(ShotLaneViewModelTestsBuilder.Started(shot.Name, 2), 4);
        }

        shots.Lane.Items.Select(item => item.Row).Should().Equal(0, 1, 2, 2);
        shots.Lane.Items.Should().AllSatisfy(item => item.Rows.Should().Be(3));
    }

    [Fact]
    public void KeepsShotsThatDoNotOverlapOnOneRow()
    {
        _builder.WithShots("Bell", "Crash");
        ShotLaneViewModel shots = _builder.Build();

        shots.Handle(ShotLaneViewModelTestsBuilder.Started("Bell", 1), 2);
        shots.Handle(ShotLaneViewModelTestsBuilder.Queued("Crash", 2, 1), 2);

        shots.Lane.Items.Select(item => (item.Row, item.Rows)).Should().Equal((0, 1), (0, 1));
    }

    [Fact]
    public void LetsQueuedAndPlayingShotsGoWhenTheMusicStops()
    {
        _builder.WithShots("Bell", "Crash");
        ShotLaneViewModel shots = _builder.Build();
        shots.Handle(ShotLaneViewModelTestsBuilder.Started("Bell", 2), 4);
        shots.Handle(ShotLaneViewModelTestsBuilder.Queued("Crash", 1, 1), 4);

        shots.Clear();

        shots.Lane.Items.Should().BeEmpty();
        shots.GetPlay("Crash").State.Should().Be(RegionState.Idle);
    }

    [Fact]
    public void PlaysAShotFiredWhileStoppedAtOnceWithoutAPulseUntilItsSoundEnds()
    {
        _builder.WithShots("Bell");
        ShotLaneViewModel shots = _builder.Build();

        shots.Audition(_builder.Arrangement.Shots[0], 2, 1);
        TimelineItem item = shots.Lane.Items.Should().ContainSingle().Subject;
        (item.Start, item.IsQueued, item.Progress).Should().Be((2.0, false, 0.0));

        shots.Tick(2, 0.5);
        item.Progress.Should().Be(0.5);

        shots.Tick(2, 0.6);
        shots.Lane.Items.Should().BeEmpty();
    }

    [Fact]
    public void IgnoresTheShotsOfAnotherArrangementAndOnesItDoesNotHave()
    {
        _builder.WithShots("Bell");
        ShotLaneViewModel shots = _builder.Build();

        shots.Handle(ShotLaneViewModelTestsBuilder.Started("Gong", 2), 4);
        shots.Handle(new MusicShotEvent("Music/Hub.fvmusic", "Bell", MusicShotEventKind.Started, 0, 2), 4);

        shots.Lane.Items.Should().BeEmpty();
    }
}
