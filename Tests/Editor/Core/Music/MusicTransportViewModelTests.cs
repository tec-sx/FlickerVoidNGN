using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Editor.Core.Music.Arrangements;
using FlickerVoid.Editor.Core.Timelines;
using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Editor.Core.Tests.Music;

public sealed class MusicTransportViewModelTests
{
    [Fact]
    public void LoopsTheCueUnderTheCursorAndSaysWhereItIs()
    {
        using MusicTransportViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 2).WithCue("Inn", 3, 2).WithLayer("Bass", 4);
        MusicTransportViewModel transport = builder.Build();
        builder.Timeline.Timeline.Cursor = 2.5;

        transport.TogglePlay();
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.State.Live == "Inn" && transport.Position >= 3.2);

        transport.IsPlaying.Should().BeTrue();
        transport.State.Live.Should().Be("Inn");
        transport.LoopText.Should().StartWith("looping Inn · bar ").And.EndWith(" of 2");
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.Position < 2.5);
        transport.Position.Should().BeInRange(2, 4, "the cue went round instead of playing on into bar 5");
        builder.Shown.Should().Contain(state => state.Live == "Inn");
        transport.Stop();
        transport.IsPlaying.Should().BeFalse();
        builder.Timeline.Timeline.Playhead.Should().Be(double.NaN);
        builder.Shown[^1].Should().Be(CuePlayState.Stopped);
        transport.LoopText.Should().BeEmpty();
    }

    [Fact]
    public void LetsTheAsksPickTheCueWhenATagThatTriggersOneIsAskedForAndGoesBackWhenItIsLetGo()
    {
        using MusicTransportViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 2).WithCue("Inn", 3, 2, "Music.Street.Inn").WithLayer("Bass", 4);
        MusicTransportViewModel transport = builder.Build();
        transport.TogglePlay();
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.State.Live == "Street");

        transport.AskTag(new Tag("Music.Street.Inn"), true);
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.State.Live == "Inn");

        transport.State.Live.Should().Be("Inn", "an area asking for the cue's tag brings it in, as the game would");
        transport.AskTag(new Tag("Music.Street.Inn"), false);
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.State.Live == "Street");
        transport.State.Live.Should().Be("Street");
        transport.Stop();
    }

    [Fact]
    public void QueuesATriggeredCueUntilItsBarAndCancelsItWhenThePlayingOneIsTriggeredAgain()
    {
        using MusicTransportViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 2).WithCue("Inn", 3, 2).WithLayer("Bass", 4);
        MusicTransportViewModel transport = builder.Build();
        MusicCue street = builder.Arrangement.Cues[0];
        MusicCue inn = builder.Arrangement.Cues[1];
        transport.TogglePlay();
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.State.Live == "Street");

        transport.Trigger(inn);
        MusicTransportViewModelTestsBuilder.Pump(transport, 1);

        transport.State.Queued.Should().Be("Inn");
        transport.State.BarsToChange.Should().BeInRange(0, 2, "a cue is left on the next bar not yet planned, which a slow machine may plan a little ahead");
        transport.Trigger(street);
        MusicTransportViewModelTestsBuilder.Pump(transport, 1);
        transport.State.Queued.Should().BeNull("picking the cue heard cancels the change");

        transport.Trigger(inn);
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.State.Live == "Inn");
        transport.State.Live.Should().Be("Inn");
        transport.Stop();
    }

    [Fact]
    public void HearsAnEditMadeWhilePlayingFromTheLoopsNextPass()
    {
        using MusicTransportViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 2).WithLayer("Bass", 4);
        MusicTransportViewModel transport = builder.Build();
        transport.TogglePlay();
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.State.Live == "Street" && transport.Position > 0.2);

        transport.RestartOnNextPass();

        transport.IsEditWaiting.Should().BeTrue();
        transport.LoopText.Should().EndWith("· the edit comes in on the next pass");
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => !transport.IsEditWaiting);
        transport.IsEditWaiting.Should().BeFalse();
        transport.Position.Should().BeLessThan(1, "the edit came in as the loop went round");
        transport.State.Live.Should().Be("Street");
        transport.Stop();
    }

    [Fact]
    public void ForgetsAWaitingEditWhenTheMusicStops()
    {
        using MusicTransportViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 2).WithLayer("Bass", 4);
        MusicTransportViewModel transport = builder.Build();
        transport.RestartOnNextPass();
        transport.IsEditWaiting.Should().BeFalse("nothing plays to come back round");
        transport.TogglePlay();
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.State.Live == "Street");
        transport.RestartOnNextPass();

        transport.Stop();

        transport.IsEditWaiting.Should().BeFalse();
    }

    [Fact]
    public void StartsAtACuesFirstBarWhenItIsTriggeredStopped()
    {
        using MusicTransportViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 2).WithCue("Inn", 3, 2).WithLayer("Bass", 4);
        MusicTransportViewModel transport = builder.Build();

        transport.Trigger(builder.Arrangement.Cues[1]);
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.State.Live is not null);

        transport.IsPlaying.Should().BeTrue();
        transport.State.Live.Should().Be("Inn");
        transport.Position.Should().BeInRange(2, 4);
        transport.Stop();
    }

    [Fact]
    public void JumpsToAClickWhilePlayingAndLoopsTheCueThere()
    {
        using MusicTransportViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 2).WithCue("Inn", 3, 2).WithLayer("Bass", 4);
        MusicTransportViewModel transport = builder.Build();
        transport.TogglePlay();
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.State.Live == "Street");

        builder.Timeline.Timeline.Cursor = 3;
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.State.Live == "Inn");

        transport.State.Live.Should().Be("Inn", "the click is heard at once, without waiting for a bar");
        transport.Position.Should().BeInRange(2, 4);
        transport.Stop();
    }

    [Fact]
    public void PlaysThroughToTheFirstCueFromBarsOutsideAnyCue()
    {
        using MusicTransportViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 2, 2).WithLayer("Bass", 4);
        MusicTransportViewModel transport = builder.Build();

        transport.TogglePlay();
        MusicTransportViewModelTestsBuilder.Pump(transport, 2);

        transport.LoopText.Should().Be("playing through · bar 1");
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.State.Live == "Street");
        transport.State.Live.Should().Be("Street");
        transport.Stop();
    }

    [Fact]
    public void AsksForALayerOnRequestByItsFirstTagAndLetsItGo()
    {
        using MusicTransportViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithLayer("Bass", 4).WithLayer("Pad", 4, "Music.Pad");
        MusicTransportViewModel transport = builder.Build();
        MusicLayer pad = builder.Arrangement.Layers[1];
        transport.Ask(pad, true);

        transport.TogglePlay();
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => builder.Preview.Music.IsLayerOn("Pad"));

        transport.LiveRows.Select(row => row.State).Should().Equal("sounding", "sounding");
        transport.Ask(pad, false);
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => !builder.Preview.Music.IsLayerOn("Pad"));
        builder.Preview.Music.IsLayerOn("Pad").Should().BeFalse();
        transport.Stop();
        transport.LiveRows.Select(row => row.State).Should().Equal("plays in its cues", "waits to be asked for");
    }

    [Fact]
    public void FiresAShotOnItsLineAndShowsItQueuedThenPlayingOnTheShotsLane()
    {
        using MusicTransportViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithLayer("Bass", 4).WithShot("KeyFound", MusicQuantize.Bar);
        MusicTransportViewModel transport = builder.Build();
        ShotLaneViewModel shots = builder.Timeline.Shots;
        transport.TogglePlay();
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.Position > 0.2);

        transport.FireShot(builder.Arrangement.Shots[0]);
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => shots.Lane.Items.Count > 0);

        TimelineItem queued = shots.Lane.Items.Should().ContainSingle().Subject;
        queued.IsQueued.Should().BeTrue();
        queued.Start.Should().Be(Math.Ceiling(queued.Start), "a shot on the bar waits for a bar line");
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => shots.GetPlay("KeyFound").State == RegionState.Live);
        shots.Lane.Items.Should().ContainSingle().Which.Start.Should().Be(queued.Start);

        transport.Stop();
        shots.Lane.Items.Should().BeEmpty();
    }

    [Fact]
    public void AsksForATagAsTheLevelWouldAndLetsItGo()
    {
        using MusicTransportViewModelTestsBuilder builder = new();
        builder.WithCue("Street", 1, 4).WithLayer("Bass", 4).WithLayer("Pad", 4, "Music.Pad");
        MusicTransportViewModel transport = builder.Build();
        transport.AskTag(new Tag("Music.Pad"), true);

        transport.TogglePlay();
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => builder.Preview.Music.IsLayerOn("Pad"));

        builder.Preview.Music.IsLayerOn("Pad").Should().BeTrue();
        transport.AskTag(new Tag("Music.Pad"), false);
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => !builder.Preview.Music.IsLayerOn("Pad"));
        builder.Preview.Music.IsLayerOn("Pad").Should().BeFalse();
        transport.Stop();
    }

    [Fact]
    public void SaysNothingCanBePlayedWithoutAPreview()
    {
        using MusicTransportViewModelTestsBuilder builder = new() { HasPreview = false };
        MusicTransportViewModel transport = builder.Build();

        transport.TogglePlay();

        transport.IsPlaying.Should().BeFalse();
        transport.Status.Should().Be("Nothing can be played here.");
    }

    [Fact]
    public void ShowsThePositionInBarsAndSecondsOrAsTheHourOfTheDay()
    {
        using MusicTransportViewModelTestsBuilder builder = new() { HasPreview = false };
        MusicTransportViewModel transport = builder.Build();

        builder.Timeline.Timeline.Cursor = 11.5;

        transport.PositionText.Should().Be("12.3.1");
        transport.TimeText.Should().Be("0:11.5", "a bar lasts a second at 240 BPM");
        builder.Arrangement.Tempo = 0;
        builder.Timeline.Refresh();
        builder.Timeline.Timeline.Cursor = 18.5;
        transport.PositionText.Should().Be("18:30");
        transport.TimeText.Should().Be("18:30");
    }

    [Fact]
    public void LetsTheDayPassAtThePaceChosenWhileAnAmbiencePlaysAndHoldsIt()
    {
        using MusicTransportViewModelTestsBuilder builder = new();
        builder.Arrangement.Tempo = 0;
        builder.WithLayer("Bed", 24);
        MusicTransportViewModel transport = builder.Build();
        transport.DayPaces.Select(pace => pace.Label).Should().Equal("10 s an hour", "2 s an hour", "Held");
        builder.Timeline.Timeline.Cursor = 18;
        transport.DayPace = transport.DayPaces[1];

        transport.TogglePlay();
        MusicTransportViewModelTestsBuilder.Pump(transport, 100);

        transport.Position.Should().BeApproximately(18.5, 0.001, "a second passed at two seconds an hour");
        transport.PositionText.Should().Be("18:30");
        transport.DayPace = transport.DayPaces[2];
        MusicTransportViewModelTestsBuilder.Pump(transport, 100);
        transport.Position.Should().BeApproximately(18.5, 0.001, "the hour is held");
        transport.IsPlaying.Should().BeTrue();
        transport.Stop();
    }

    [Fact]
    public void ShowsTheStackWhileAnotherArrangementIsPushedOverIt()
    {
        using MusicTransportViewModelTestsBuilder builder = new();
        builder.WithContent("Music/Hub.fvmusic", """{ "type": "music", "tempo": 240, "layers": [ { "name": "Song", "clips": [ { "sound": "Loop.wav", "bars": 1 } ] } ] }""");
        builder.WithCue("Street", 1, 4).WithLayer("Bass", 4);
        MusicTransportViewModel transport = builder.Build();
        transport.TogglePlay();
        MusicTransportViewModelTestsBuilder.Pump(transport, 20);

        transport.PushCommand.Execute("Music/Hub.fvmusic");
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.StackEntries.Count == 2 && transport.StackEntries[1].State.StartsWith("held", StringComparison.Ordinal));

        transport.StackEntries.Select(entry => entry.Name).Should().Equal("Music/Hub.fvmusic", "Music/Street.fvmusic");
        transport.StackEntries[1].State.Should().StartWith("held at bar");
        transport.IsPlaying.Should().BeTrue("the arrangement edited is held under the one pushed, not stopped");
        transport.PopCommand.Execute(null);
        MusicTransportViewModelTestsBuilder.PumpUntil(transport, () => transport.StackEntries.Count == 1);
        transport.StackEntries.Should().ContainSingle();
        transport.Stop();
    }

    [Fact]
    public void OffersTheBufferSizesAndTellsTheEditorWhichOneIsChosen()
    {
        using MusicTransportViewModelTestsBuilder builder = new() { HasPreview = false };
        MusicTransportViewModel transport = builder.Build();

        transport.BufferOptions.Should().Equal(512, 1024, 2048, 4096);
        transport.BufferFrames.Should().Be(MusicPreview.DefaultBufferFrames);
        transport.BufferText.Should().Be("21 ms");
    }
}
