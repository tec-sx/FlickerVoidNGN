using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EngineLegacy.Audio.Tests.Music;

public sealed class MusicSequencerTests
{
    private const int Bar = MusicSequencerTestsBuilder.BarFrames;
    private const int Declick = MusicSequencerTestsBuilder.Declick;

    private readonly MusicSequencerTestsBuilder _builder = new();

    public MusicSequencerTests()
    {
        _builder.WithSound("Bass", 4).WithSound("Drums", 1).WithSound("FillIn", 1).WithSound("FillOut", 1);
        _builder.WithSound("LongFill", 2).WithSound("Long", 6).WithSound("Intro", 2).WithSound("Hit", 2);
    }

    [Fact]
    public void LoopsACueWithEachClipOnItsPattern()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithLayer("Bass", Clip("Bass", 1, 4));
        _builder.Build();

        _builder.PlayUntilBar(9);

        MusicVoiceStart bass = _builder.StartsOf("Bass").Should().ContainSingle().Subject;
        bass.Frame.Should().Be(_builder.First);
        bass.Pattern.Should().Be(new ClipPattern(4 * Bar, 0, 4 * Bar, 4 * Bar));
        _builder.Cues.Should().Equal(new MusicCueEvent("Song.fvmusic", "Street", MusicCueEventKind.Started));
    }

    [Fact]
    public void KeepsTheLayersItStartedWithWhileTheEditorAddsOne()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithLayer("Bass", Clip("Bass", 1, 4));
        _builder.Build();
        _builder.PlayUntilBar(2);

        _builder.WithLayer("Drums", Clip("Drums", 1, 1));
        _builder.PlayUntilBar(9);

        _builder.Sequencer.Layers.Should().ContainSingle();
        _builder.Sequencer.IsLayerOn(1).Should().BeFalse();
        _builder.StartsOf("Drums").Should().BeEmpty();
    }

    [Fact]
    public void PlaysTheBarsBeforeTheFirstCueOnceAndThenLoopsTheCue()
    {
        _builder.WithCue("Street", 3, 4);
        _builder.WithLayer("Intro", Clip("Intro", 1, 2));
        _builder.WithLayer("Bass", Clip("Bass", 3, 4));
        _builder.Build();

        _builder.PlayUntilBar(12);

        MusicVoiceStart intro = _builder.StartsOf("Intro").Should().ContainSingle().Subject;
        intro.Pattern!.Value.Length.Should().Be(0, "the bars before a cue don't loop");
        _builder.StopsOf(intro).Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(3));
        _builder.StartsOf("Bass").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(3));
        _builder.Cues.Should().ContainSingle().Which.Cue.Should().Be("Street");
    }

    [Fact]
    public void TriggeringTheCueThatPlaysCancelsTheQueuedChange()
    {
        WithTwoCues();
        _builder.Build();
        _builder.PlayUntilBar(1.5);

        _builder.Want("Inn");
        _builder.PlayUntilBar(1.55);
        _builder.Want("Street");
        _builder.PlayUntilBar(4);

        _builder.StartsOf("Bass").Should().ContainSingle();
        _builder.Cues.Select(cue => cue.Kind).Should().Equal(MusicCueEventKind.Started, MusicCueEventKind.Queued);
        _builder.Sequencer.GetQueuedCue().Should().BeNull();
    }

    [Fact]
    public void ANewerCueReplacesOneQueued()
    {
        WithThreeCues();
        _builder.Build();
        _builder.PlayUntilBar(1.5);

        _builder.Want("Inn");
        _builder.PlayUntilBar(1.55);
        _builder.Want("Cellar");
        _builder.PlayUntilBar(3);

        _builder.StartsOf("Bass")[1].Frame.Should().Be(_builder.Frame(2));
        _builder.Cues.Where(cue => cue.Kind == MusicCueEventKind.Started).Select(cue => cue.Cue).Should().Equal("Street", "Cellar");
    }

    [Fact]
    public void ANewerCueQueuesBehindAChangeWhoseFillHasStarted()
    {
        WithThreeCues();
        _builder.WithLayer("Drums", Clip("Drums", 5, 4)).Fills.Add(Fill("Inn", MusicFillKind.In, "FillIn"));
        _builder.Build();
        _builder.PlayUntilBar(1.2);

        _builder.Want("Inn");
        _builder.PlayUntilBar(2.1);
        _builder.Want("Cellar");
        _builder.PlayUntilBar(5);

        _builder.StartsOfSound("FillIn").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(2));
        MusicVoiceStart drums = _builder.StartsOf("Drums").Should().ContainSingle().Subject;
        drums.Frame.Should().Be(_builder.Frame(3));
        _builder.StopsOf(drums).Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(4));
        _builder.Cues.Where(cue => cue.Kind == MusicCueEventKind.Started).Select(cue => cue.Cue).Should().Equal("Street", "Inn", "Cellar");
    }

    [Fact]
    public void LeavingAtTheEndWaitsForTheEndOfThePass()
    {
        WithTwoCues().Leave = MusicCueLeave.End;
        _builder.Build();
        _builder.PlayUntilBar(1.5);

        _builder.Want("Inn");
        _builder.PlayUntilBar(6);

        _builder.StartsOf("Bass")[1].Frame.Should().Be(_builder.Frame(5));
    }

    [Fact]
    public void AFillInLongerThanTheBarsLeftMakesTheChangeWaitForTheNextExit()
    {
        _builder.Arrangement.PhraseBars = 2;
        WithTwoCues().Leave = MusicCueLeave.Phrase;
        _builder.WithLayer("Drums", Clip("Drums", 5, 4)).Fills.Add(Fill("Inn", MusicFillKind.In, "LongFill"));
        _builder.Build();
        _builder.PlayUntilBar(1.5);

        _builder.Want("Inn");
        _builder.PlayUntilBar(6);

        _builder.StartsOfSound("LongFill").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(3));
        _builder.StartsOf("Drums").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(5), "the phrase line at bar 3 left no room for the fill");
    }

    [Fact]
    public void ALayerPlayingInBothCuesContinuesWithoutAFill()
    {
        WithTwoCues();
        _builder.Arrangement.Layers[0].Fills.Add(Fill("Inn", MusicFillKind.In, "FillIn"));
        _builder.Arrangement.Layers[0].Fills.Add(Fill("Street", MusicFillKind.Out, "FillOut"));
        _builder.Build();
        _builder.PlayUntilBar(1.5);

        _builder.Want("Inn");
        _builder.PlayUntilBar(3);

        List<MusicVoiceStart> bass = _builder.StartsOf("Bass");
        bass[1].Frame.Should().Be(_builder.Frame(2));
        bass[1].FadeIn.Should().Be(Declick, "it takes over from its own clip of the cue left");
        _builder.StopsOf(bass[0]).Should().ContainSingle().Which.Should().Be(new MusicVoiceStop(bass[0].Id, _builder.Frame(2), Declick));
        _builder.StartsOfSound("FillIn").Should().BeEmpty();
        _builder.StartsOfSound("FillOut").Should().BeEmpty();
    }

    [Fact]
    public void ALayerStartingInTheNewCuePlaysItsFillInOverTheOldCuesLastBar()
    {
        WithTwoCues();
        _builder.WithLayer("Drums", Clip("Drums", 5, 4)).Fills.Add(Fill("Inn", MusicFillKind.In, "FillIn"));
        _builder.Build();
        _builder.PlayUntilBar(1.5);

        _builder.Want("Inn");
        _builder.PlayUntilBar(4);

        MusicVoiceStart fill = _builder.StartsOfSound("FillIn").Should().ContainSingle().Subject;
        fill.Frame.Should().Be(_builder.Frame(2));
        fill.Pattern.Should().BeNull("a fill plays once");
        _builder.StartsOf("Drums").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(3));
    }

    [Fact]
    public void ALayerStoppingInTheNewCuePlaysItsFillOutFromTheExit()
    {
        WithTwoCues();
        _builder.WithLayer("Drums", Clip("Drums", 1, 4)).Fills.Add(Fill("Street", MusicFillKind.Out, "FillOut"));
        _builder.Build();
        _builder.PlayUntilBar(1.5);

        _builder.Want("Inn");
        _builder.PlayUntilBar(4);

        MusicVoiceStart drums = _builder.StartsOf("Drums").Should().ContainSingle().Subject;
        _builder.StopsOf(drums).Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(2));
        _builder.StartsOfSound("FillOut").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(2));
    }

    [Fact]
    public void EnteringAtTheSamePositionTakesItModuloTheNewCuesLength()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithCue("Inn", 5, 2).Enter = MusicCueEnter.SamePosition;
        _builder.WithLayer("Bass", Clip("Bass", 1, 6));
        _builder.Build();
        _builder.PlayUntilBar(3.5);

        _builder.Want("Inn");
        _builder.PlayUntilBar(5);

        MusicVoiceStart inn = _builder.StartsOf("Bass")[1];
        inn.Frame.Should().Be(_builder.Frame(4));
        inn.Pattern!.Value.Length.Should().Be(2 * Bar);
        inn.Pattern!.Value.Start.Should().Be(1 * Bar, "it left the street three bars in, one past the inn's two");
    }

    [Fact]
    public void AClipLongerThanItsCueIsCutAtTheWrap()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithLayer("Lead", Clip("Long", 1, 6));
        _builder.Build();

        _builder.PlayUntilBar(2);

        _builder.StartsOf("Lead").Single().Pattern.Should().Be(new ClipPattern(4 * Bar, 0, 4 * Bar, 6 * Bar));
    }

    [Fact]
    public void ATriggerDuringBarsThatPlayOnceWaitsForTheirEnd()
    {
        _builder.WithCue("Street", 3, 4);
        _builder.WithCue("Inn", 7, 4);
        _builder.WithLayer("Intro", Clip("Intro", 1, 2));
        _builder.WithLayer("Bass", Clip("Bass", 3, 8));
        _builder.Build();
        _builder.PlayUntilBar(1.2);

        _builder.Want("Inn");
        _builder.PlayUntilBar(5);

        _builder.Cues.Where(cue => cue.Kind == MusicCueEventKind.Started).Select(cue => cue.Cue).Should().Equal("Inn");
        _builder.StartsOf("Bass").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(3));
    }

    [Fact]
    public void ALayerWantedWhereItHasNoClipStaysSilentUntilACueWithOne()
    {
        WithTwoCues();
        _builder.WithLayer("Drums", Clip("Drums", 5, 4));
        _builder.Build();
        _builder.PlayUntilBar(1.5);

        _builder.Sequencer.IsLayerOn(1).Should().BeFalse();
        _builder.Want("Inn");
        _builder.PlayUntilBar(3);

        _builder.StartsOf("Drums").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(2));
        _builder.Sequencer.IsLayerOn(1).Should().BeTrue();
    }

    [Fact]
    public void BringsALayerInWithinACueOnTheBarItsFillInEndsOn()
    {
        _builder.WithCue("Street", 1, 4);
        MusicLayer drums = _builder.WithLayer("Drums", Clip("Drums", 1, 4));
        drums.Fills.Add(Fill("Street", MusicFillKind.In, "FillIn"));
        drums.Fills.Add(Fill("Street", MusicFillKind.Out, "FillOut"));
        _builder.Build("Drums");
        _builder.PlayUntilBar(1.5);

        _builder.SetWanted("Drums", true);
        _builder.PlayUntilBar(3.5);
        _builder.SetWanted("Drums", false);
        _builder.PlayUntilBar(5);

        _builder.StartsOfSound("FillIn").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(2));
        MusicVoiceStart start = _builder.StartsOf("Drums").Should().ContainSingle().Subject;
        start.Frame.Should().Be(_builder.Frame(3));
        start.Pattern!.Value.Start.Should().Be(2 * Bar);
        _builder.StopsOf(start).Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(4));
        _builder.StartsOfSound("FillOut").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(4));
    }

    [Fact]
    public void NeverStartsALayerNoLongerWantedOnceItsFillInPlayed()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithLayer("Drums", Clip("Drums", 1, 4)).Fills.Add(Fill("Street", MusicFillKind.In, "FillIn"));
        _builder.Build("Drums");
        _builder.PlayUntilBar(1.5);

        _builder.SetWanted("Drums", true);
        _builder.PlayUntilBar(2.5);
        _builder.SetWanted("Drums", false);
        _builder.PlayUntilBar(4);

        _builder.StartsOfSound("FillIn").Should().ContainSingle();
        _builder.StartsOf("Drums").Should().BeEmpty();
    }

    [Fact]
    public void SendsAMarkerOnALoopsFirstBarOncePerPass()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithLayer("Bass", Clip("Bass", 1, 4));
        _builder.WithMarker("Top", 1).WithMarker("Snare", 2.5);
        _builder.Build();

        _builder.PlayUntilBar(12.5);

        _builder.Markers.Count(marker => marker.Name == "Top").Should().Be(3);
        _builder.Markers.Where(marker => marker.Name == "Snare").Should().HaveCount(3).And.AllSatisfy(marker => marker.Bar.Should().Be(2));
    }

    [Fact]
    public void SendsALayersMarkerOnlyWhileTheLayerSounds()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithLayer("Bass", Clip("Bass", 1, 4));
        _builder.WithMarker("Snare", 2.5, "Bass");
        _builder.Build("Bass");

        _builder.PlayUntilBar(5);

        _builder.Markers.Should().BeEmpty();
    }

    [Fact]
    public void QueuesTheShotsNextBlockAfterThePlayhead()
    {
        _builder.WithSound("Hit", 0.5);
        _builder.WithCue("Street", 1, 4);
        _builder.WithShot("Key", "Hit", 2, 4);
        _builder.Build();
        _builder.PlayUntilBar(2.3);

        _builder.FireShot("Key");
        _builder.PlayUntilBar(5);

        MusicVoiceStart shot = _builder.StartsOfSound("Hit").Should().ContainSingle().Subject;
        shot.Frame.Should().Be(_builder.Frame(4));
        shot.Shot.Should().Be(0);
        _builder.Shots.Select(each => each.Kind).Should().Equal(MusicShotEventKind.Queued, MusicShotEventKind.Started, MusicShotEventKind.Ended);
    }

    [Fact]
    public void AQueuedBlockWaitsForTheNextPassOfTheLoop()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithShot("Key", "Hit", 2);
        _builder.Build();
        _builder.PlayUntilBar(2.5);

        _builder.FireShot("Key");
        _builder.PlayUntilBar(7);

        _builder.StartsOfSound("Hit").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(6));
    }

    [Fact]
    public void IgnoresATriggerWhileABlockIsQueued()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithShot("Key", "Hit", 2, 3);
        _builder.Build();
        _builder.PlayUntilBar(1.5);
        _builder.FireShot("Key");
        _builder.PlayUntilBar(1.8);

        _builder.FireShot("Key");
        _builder.PlayUntilBar(4);

        _builder.StartsOfSound("Hit").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(2));
        _builder.Shots.Count(each => each.Kind == MusicShotEventKind.Queued).Should().Be(1);
    }

    [Fact]
    public void DropsAQueuedBlockOnACueChange()
    {
        WithTwoCues();
        _builder.WithShot("Key", "Hit", 3);
        _builder.Build();
        _builder.PlayUntilBar(1.5);
        _builder.FireShot("Key");

        _builder.Want("Inn");
        _builder.PlayUntilBar(5);

        _builder.StartsOfSound("Hit").Should().BeEmpty();
        _builder.Shots.Select(each => each.Kind).Should().Equal(MusicShotEventKind.Queued, MusicShotEventKind.Dropped);
        _builder.Sequencer.GetQueuedBlock(0).Should().Be(-1);
    }

    [Fact]
    public void QueuesOnlyBlocksInTheCueHeard()
    {
        WithTwoCues();
        _builder.WithShot("Key", "Hit", 6);
        _builder.Build();
        _builder.PlayUntilBar(1.5);

        _builder.FireShot("Key");
        _builder.PlayUntilBar(9);

        _builder.StartsOfSound("Hit").Should().BeEmpty();
        _builder.Shots.Should().BeEmpty();
    }

    [Fact]
    public void TellsWhichBlockIsQueued()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithShot("Key", "Hit", 2, 3);
        _builder.Build();
        _builder.PlayUntilBar(2.5);

        _builder.FireShot("Key");

        _builder.Sequencer.GetQueuedBlock(0).Should().Be(1);
        _builder.PlayUntilBar(3.1);
        _builder.Sequencer.GetQueuedBlock(0).Should().Be(-1);
    }

    [Fact]
    public void ABlockOnTheHoursWaitsForTheClock()
    {
        _builder.WithoutTempo();
        _builder.WithLayer("Bed", Clip("Bass", 1, 1));
        _builder.WithShot("Bell", "Hit", 19);
        _builder.Build();
        _builder.Sequencer.Hour = 17.5;
        _builder.PlayUntilBar(2);

        _builder.FireShot("Bell");
        _builder.Sequencer.Hour = 17.9;
        _builder.PlayUntilBar(3);
        _builder.StartsOfSound("Hit").Should().BeEmpty();
        _builder.Sequencer.GetQueuedBlock(0).Should().Be(0);

        _builder.Sequencer.Hour = 18.1;
        _builder.PlayUntilBar(4);

        _builder.StartsOfSound("Hit").Should().ContainSingle();
        _builder.Shots.Select(each => each.Kind).Should().StartWith([MusicShotEventKind.Queued, MusicShotEventKind.Started]);
    }

    [Fact]
    public void ABlockOnTheHoursWaitsPastMidnight()
    {
        _builder.WithoutTempo();
        _builder.WithLayer("Bed", Clip("Bass", 1, 1));
        _builder.WithShot("Bell", "Hit", 2);
        _builder.Build();
        _builder.Sequencer.Hour = 23;
        _builder.PlayUntilBar(2);

        _builder.FireShot("Bell");
        _builder.Sequencer.Hour = 0.5;
        _builder.PlayUntilBar(3);
        _builder.StartsOfSound("Hit").Should().BeEmpty();

        _builder.Sequencer.Hour = 1.2;
        _builder.PlayUntilBar(4);

        _builder.StartsOfSound("Hit").Should().ContainSingle();
    }

    [Fact]
    public void TellsAQueuedShotsWaitAndEachShotsLengthInBars()
    {
        _builder.WithSound("Hit", 1.5);
        _builder.WithCue("Street", 1, 4);
        _builder.WithShot("Key", "Hit", 2);
        _builder.Build();
        _builder.PlayUntilBar(1.3);
        long fired = _builder.Heard;

        _builder.FireShot("Key");
        _builder.PlayUntilBar(2.1);

        double wait = (_builder.Frame(2) - fired) / (double)MusicSequencerTestsBuilder.BarFrames;
        MusicShotEvent queued = _builder.Shots[0];
        queued.Kind.Should().Be(MusicShotEventKind.Queued);
        queued.Wait.Should().BeApproximately(wait, 1e-9);
        queued.Length.Should().Be(1.5);
        MusicShotEvent started = _builder.Shots[1];
        started.Kind.Should().Be(MusicShotEventKind.Started);
        started.Wait.Should().Be(0);
        started.Length.Should().Be(1.5);
    }

    [Fact]
    public void ABlockReachedWhileTheLastStillPlaysStartsItOverWithAShortFade()
    {
        _builder.WithSound("Hit", 1);
        _builder.WithCue("Street", 1, 4);
        _builder.WithShot("Key", "Hit", 1.25, 1.5);
        _builder.Build();
        _builder.FireShot("Key");
        _builder.PlayUntilBar(1.3);

        _builder.FireShot("Key");
        _builder.PlayUntilBar(2);

        List<MusicVoiceStart> shots = _builder.StartsOfSound("Hit");
        shots.Should().HaveCount(2);
        _builder.StopsOf(shots[0]).Should().ContainSingle().Which.Should().Be(new MusicVoiceStop(shots[0].Id, shots[1].Frame, Declick));
    }

    [Fact]
    public void DropsAQueuedShotWhenTheArrangementStops()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithShot("Key", "Hit", 3);
        _builder.Build();
        _builder.PlayUntilBar(1.1);
        _builder.FireShot("Key");

        _builder.Stop(_builder.Heard + MusicSequencerTestsBuilder.Lookahead);
        _builder.PlayUntilBar(3);

        _builder.StartsOfSound("Hit").Should().BeEmpty();
        _builder.Sequencer.IsPlaying.Should().BeFalse();
    }

    [Fact]
    public void ContinuesAQueuedChangeWhenStartedAgainWhereItStopped()
    {
        WithTwoCues();
        _builder.Build();
        _builder.PlayUntilBar(1.5);
        _builder.Want("Inn");

        double held = _builder.Sequencer.Stop(_builder.Frame(1.6), new MusicSequence());
        _builder.PlayUntilBar(2.5);
        _builder.Start(_builder.Frame(3), held);
        _builder.PlayUntilBar(4);

        held.Should().BeApproximately(1.6, 0.001);
        List<MusicVoiceStart> bass = _builder.StartsOf("Bass");
        bass[1].Frame.Should().Be(_builder.Frame(3));
        bass[1].Pattern!.Value.Start.Should().BeApproximately(0.6 * Bar, 1);
        bass[2].Frame.Should().Be(_builder.Frame(3.4), "the queued change waited for the next bar of the street");
        _builder.Sequencer.GetCue(_builder.Heard).Should().Be("Inn");
    }

    [Fact]
    public void SavesTheCueBeingEnteredAtItsFirstBar()
    {
        WithTwoCues();
        _builder.WithLayer("Drums", Clip("Drums", 5, 4)).Fills.Add(Fill("Inn", MusicFillKind.In, "FillIn"));
        _builder.Build();
        _builder.PlayUntilBar(1.5);
        _builder.Want("Inn");

        _builder.PlayUntilBar(2.5);

        _builder.Sequencer.GetSaveBar(_builder.Heard).Should().Be(5);
    }

    [Fact]
    public void WithoutATempoChangesCueAtOnceOverTheLayersFadesAndWithoutFills()
    {
        _builder.WithoutTempo();
        _builder.WithCue("Day", 1, 1);
        _builder.WithCue("Rain", 2, 1);
        _builder.WithLayer("Bed", Clip("Bass", 1, 1)).FadeOut = 1;
        MusicLayer rain = _builder.WithLayer("Rain", Clip("Drums", 2, 1));
        rain.FadeIn = 2;
        rain.Fills.Add(Fill("Rain", MusicFillKind.In, "FillIn"));
        _builder.Build();
        _builder.PlayUntilBar(1.1);

        _builder.Want("Rain");
        long asked = _builder.Heard + MusicSequencerTestsBuilder.Lookahead;
        _builder.PlayUntilBar(1.2);

        MusicVoiceStart bed = _builder.StartsOf("Bed").Should().ContainSingle().Subject;
        bed.Pattern!.Value.Period.Should().Be(4 * Bar, "without a grid a clip loops its file");
        _builder.StopsOf(bed).Should().ContainSingle().Which.Fade.Should().Be(AudioFormat.SampleRate);
        MusicVoiceStart start = _builder.StartsOf("Rain").Should().ContainSingle().Subject;
        start.Frame.Should().BeInRange(asked, asked + 480);
        start.FadeIn.Should().Be(2 * AudioFormat.SampleRate);
        _builder.StartsOfSound("FillIn").Should().BeEmpty();
    }

    [Fact]
    public void SendsTheBeatsOfTheArrangementItReaches()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithLayer("Bass", Clip("Bass", 1, 4));
        _builder.Build();

        _builder.PlayUntilBar(2.3);
        MusicBeatEvent second = _builder.Beats[^1];
        _builder.PlayUntilBar(5.3);

        second.Should().Be(new MusicBeatEvent("Song.fvmusic", 2, 2));
        _builder.Beats[^1].Should().Be(new MusicBeatEvent("Song.fvmusic", 1, 2), "the cue went round");
        _builder.Sequencer.GetPosition(_builder.Heard).Bar.Should().Be(1);
    }

    private static MusicClip Clip(string sound, double bar, double bars) => MusicSequencerTestsBuilder.Clip(sound, bar, bars);

    private static MusicFill Fill(string cue, MusicFillKind kind, string sound) => MusicSequencerTestsBuilder.Fill(cue, kind, sound);

    private MusicCue WithTwoCues()
    {
        MusicCue street = _builder.WithCue("Street", 1, 4);
        _builder.WithCue("Inn", 5, 4);
        _builder.WithLayer("Bass", Clip("Bass", 1, 8));
        return street;
    }

    private void WithThreeCues()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithCue("Inn", 5, 4);
        _builder.WithCue("Cellar", 9, 4);
        _builder.WithLayer("Bass", Clip("Bass", 1, 12));
    }
}
