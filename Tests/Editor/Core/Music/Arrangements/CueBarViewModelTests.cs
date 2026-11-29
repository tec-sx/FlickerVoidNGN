using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Editor.Core.Music.Arrangements;
using FlickerVoid.Editor.Core.Timelines;
using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Tests.Music.Arrangements;

public sealed class CueBarViewModelTests
{
    private readonly CueBarViewModelTestsBuilder _builder = new();

    [Fact]
    public void ShowsAnIdleButtonPerCueWithItsKey()
    {
        CueBarViewModel bar = _builder.WithCues("Street", "Inn").Build();

        bar.Cues.Select(cue => (cue.Name, cue.Key, cue.State)).Should().Equal(("Street", "1", RegionState.Idle), ("Inn", "2", RegionState.Idle));
        bar.HasCues.Should().BeTrue();
    }

    [Fact]
    public void ShowsTheCueHeardLoopingAndTheQueuedOneWithTheBarsLeft()
    {
        CueBarViewModel bar = _builder.WithCues("Street", "Inn", "Chase").Build();

        bar.Show(new CuePlayState("Street", "Inn", 2.2));

        bar.Cues.Select(cue => (cue.State, cue.Note)).Should().Equal(
            (RegionState.Live, "looping"),
            (RegionState.Queued, "queued · in 3 bars"),
            (RegionState.Idle, null));
        bar.Show(new CuePlayState("Street", "Inn", 0.6));
        bar.Cues[1].Note.Should().Be("queued · next bar");
    }

    [Fact]
    public void TriggersACueByItsButtonOrItsNumberKey()
    {
        CueBarViewModel bar = _builder.WithCues("Street", "Inn").Build();

        bar.Press(bar.Cues[1]);
        bool first = bar.PressKey(1);
        bool none = bar.PressKey(3);

        _builder.Triggered.Should().Equal("Inn", "Street");
        first.Should().BeTrue();
        none.Should().BeFalse();
    }

    [Fact]
    public void CancelsAQueuedChangeWhenItsButtonIsPressedAgain()
    {
        CueBarViewModel bar = _builder.WithCues("Street", "Inn").Build();
        bar.Show(new CuePlayState("Street", "Inn", 1));

        bar.Press(bar.Cues[1]);

        _builder.Triggered.Should().Equal("Street");
    }

    [Fact]
    public void SaysTheArrangementPlaysThroughOnceWithoutCues()
    {
        CueBarViewModel bar = _builder.Build();

        bar.HasCues.Should().BeFalse();
        bar.EmptyText.Should().Be("No cues: the arrangement plays through once");
    }

    [Fact]
    public void AsksForALayerOnRequestAndLetsItGoAndKeepsItAskedThroughARefresh()
    {
        CueBarViewModel bar = _builder.WithLayer("Bass", onRequest: false).WithLayer("Dusk pad", onRequest: true).Build();
        LayerToggleViewModel pad = bar.Layers.Should().ContainSingle().Subject;

        pad.Note.Should().Be("off · click to ask for it");
        bar.Toggle(pad);
        bar.Refresh();
        bar.Layers[0].IsOn.Should().BeTrue();
        bar.Toggle(bar.Layers[0]);

        _builder.Asked.Should().Equal(("Dusk pad", true), ("Dusk pad", false));
    }

    [Fact]
    public void ShowsAButtonPerShotAfterTheCuesThatFiresIt()
    {
        CueBarViewModel bar = _builder.WithCues("Street").WithShot("Bell").WithShot("KeyFound").Build();

        bar.Shots.Select(shot => (shot.Name, shot.State, shot.Icon)).Should().Equal(("Bell", RegionState.Idle, "Zap"), ("KeyFound", RegionState.Idle, "Zap"));
        bar.HasShots.Should().BeTrue();
        bar.Fire(bar.Shots[1]);

        _builder.Fired.Should().Equal("KeyFound");
    }

    [Fact]
    public void ShowsAShotPlayingOrQueuedWithItsWaitByItsSnap()
    {
        _builder.WithCues("Street").WithShot("Bell").WithShot("Crash").WithShot("Hit", MusicQuantize.Beat).WithShot("Gong", MusicQuantize.Phrase);
        CueBarViewModel bar = _builder.Build();
        ShotLaneViewModel lane = _builder.BuildLane();
        lane.Handle(CueBarViewModelTestsBuilder.Shot("Bell", MusicShotEventKind.Started, 0), 2);
        lane.Handle(CueBarViewModelTestsBuilder.Shot("Crash", MusicShotEventKind.Queued, 0.4), 2);
        lane.Handle(CueBarViewModelTestsBuilder.Shot("Hit", MusicShotEventKind.Queued, 0.1), 2);
        lane.Handle(CueBarViewModelTestsBuilder.Shot("Gong", MusicShotEventKind.Queued, 2.2), 2);

        bar.ShowShots(lane);

        bar.Shots.Select(shot => (shot.State, shot.Note, shot.Icon)).Should().Equal(
            (RegionState.Live, "playing", "Zap"),
            (RegionState.Queued, "queued · next bar", "Hourglass"),
            (RegionState.Queued, "queued · next beat", "Hourglass"),
            (RegionState.Queued, "queued · in 3 bars", "Hourglass"));
    }
}
