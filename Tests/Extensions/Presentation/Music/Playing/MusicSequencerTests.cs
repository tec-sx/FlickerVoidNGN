using System.Collections.Generic;
using AwesomeAssertions;
using Straylight.Engine.Managers.Sound;
using Straylight.Extensions.Presentation.Music.Arrangement;
using Straylight.Extensions.Presentation.Music.Cues;
using Straylight.Extensions.Presentation.Music.Playing;
using Straylight.Framework.Presentation.Audio.Tempo;
using Xunit;

namespace Straylight.Extensions.Presentation.Music.Tests.Playing;

public sealed class MusicSequencerTests
{
    private const int Bar = MusicSequencerTestsBuilder.BarFrames;
    private const int Declick = MusicSequencerTestsBuilder.Declick;

    private readonly MusicSequencerTestsBuilder _builder = new MusicSequencerTestsBuilder();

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
        bass.Pattern.Should().Be(new ClipPattern(4 * Bar, 0, 4 * Bar, 4 * Bar, 0, 0));
        _builder.StartedCues().Should().Equal("Street");
        _builder.Events.Should().ContainSingle();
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
        intro.Pattern.Length.Should().Be(0, "the bars before a cue don't loop");
        _builder.StopsOf(intro).Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(3));
        _builder.StartsOf("Bass").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(3));
        _builder.StartedCues().Should().Equal("Street");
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
        _builder.EventTypes(MusicEventType.CueQueued, MusicEventType.CueStarted).Should().Equal(MusicEventType.CueStarted, MusicEventType.CueQueued);
        _builder.Sequencer.GetQueuedCue().IsNone.Should().BeTrue();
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
        _builder.StartedCues().Should().Equal("Street", "Cellar");
    }

    [Fact]
    public void ANewerCueQueuesBehindAChangeWhoseFillHasStarted()
    {
        WithThreeCues();
        _builder.WithLayer("Drums", Clip("Drums", 5, 4)).Fills.Add(_builder.Fill("Inn", MusicFillKindType.In, "FillIn"));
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
        _builder.StartedCues().Should().Equal("Street", "Inn", "Cellar");
    }

    [Fact]
    public void LeavingAtTheEndWaitsForTheEndOfThePass()
    {
        WithTwoCues().Leave = MusicCueLeaveType.End;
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
        WithTwoCues().Leave = MusicCueLeaveType.Phrase;
        _builder.WithLayer("Drums", Clip("Drums", 5, 4)).Fills.Add(_builder.Fill("Inn", MusicFillKindType.In, "LongFill"));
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
        _builder.Arrangement.Layers[0].Fills.Add(_builder.Fill("Inn", MusicFillKindType.In, "FillIn"));
        _builder.Arrangement.Layers[0].Fills.Add(_builder.Fill("Street", MusicFillKindType.Out, "FillOut"));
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
        _builder.WithLayer("Drums", Clip("Drums", 5, 4)).Fills.Add(_builder.Fill("Inn", MusicFillKindType.In, "FillIn"));
        _builder.Build();
        _builder.PlayUntilBar(1.5);
        _builder.Want("Inn");
        _builder.PlayUntilBar(4);

        MusicVoiceStart fill = _builder.StartsOfSound("FillIn").Should().ContainSingle().Subject;
        fill.Frame.Should().Be(_builder.Frame(2));
        fill.HasPattern.Should().BeFalse("a fill plays once");
        _builder.StartsOf("Drums").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(3));
    }

    [Fact]
    public void ALayerStoppingInTheNewCuePlaysItsFillOutFromTheExit()
    {
        WithTwoCues();
        _builder.WithLayer("Drums", Clip("Drums", 1, 4)).Fills.Add(_builder.Fill("Street", MusicFillKindType.Out, "FillOut"));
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
        _builder.WithCue("Inn", 5, 2).Enter = MusicCueEnterType.SamePosition;
        _builder.WithLayer("Bass", Clip("Bass", 1, 6));
        _builder.Build();
        _builder.PlayUntilBar(3.5);
        _builder.Want("Inn");
        _builder.PlayUntilBar(5);

        MusicVoiceStart inn = _builder.StartsOf("Bass")[1];
        inn.Frame.Should().Be(_builder.Frame(4));
        inn.Pattern.Length.Should().Be(2 * Bar);
        inn.Pattern.Start.Should().Be(1 * Bar, "it left the street three bars in, one past the inn's two");
    }

    [Fact]
    public void AClipLongerThanItsCueIsCutAtTheWrap()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithLayer("Lead", Clip("Long", 1, 6));
        _builder.Build();
        _builder.PlayUntilBar(2);

        _builder.StartsOf("Lead").Should().ContainSingle().Which.Pattern.Should().Be(new ClipPattern(4 * Bar, 0, 4 * Bar, 6 * Bar, 0, 0));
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

        _builder.StartedCues().Should().Equal("Inn");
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
        drums.Fills.Add(_builder.Fill("Street", MusicFillKindType.In, "FillIn"));
        drums.Fills.Add(_builder.Fill("Street", MusicFillKindType.Out, "FillOut"));
        _builder.Build("Drums");
        _builder.PlayUntilBar(1.5);
        _builder.SetWanted("Drums", true);
        _builder.PlayUntilBar(3.5);
        _builder.SetWanted("Drums", false);
        _builder.PlayUntilBar(5);

        _builder.StartsOfSound("FillIn").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(2));
        MusicVoiceStart start = _builder.StartsOf("Drums").Should().ContainSingle().Subject;
        start.Frame.Should().Be(_builder.Frame(3));
        start.Pattern.Start.Should().Be(2 * Bar);
        _builder.StopsOf(start).Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(4));
        _builder.StartsOfSound("FillOut").Should().ContainSingle().Which.Frame.Should().Be(_builder.Frame(4));
    }

    [Fact]
    public void NeverStartsALayerNoLongerWantedOnceItsFillInPlayed()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithLayer("Drums", Clip("Drums", 1, 4)).Fills.Add(_builder.Fill("Street", MusicFillKindType.In, "FillIn"));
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
        _builder.WithMarker("Top", 1, "").WithMarker("Snare", 2.5, "");
        _builder.Build();
        _builder.PlayUntilBar(12.5);

        int tops = 0;
        int snares = 0;
        List<MusicEvent> markers = _builder.EventsOf(MusicEventType.Marker);
        for (int i = 0; i < markers.Count; i++)
        {
            if (markers[i].Name == _builder.Name("Top"))
            {
                tops++;
            }
            else
            {
                markers[i].Name.Should().Be(_builder.Name("Snare"));
                markers[i].Bar.Should().Be(2);
                snares++;
            }
        }

        tops.Should().Be(3);
        snares.Should().Be(3);
    }

    [Fact]
    public void SendsALayersMarkerOnlyWhileTheLayerSounds()
    {
        _builder.WithCue("Street", 1, 4);
        _builder.WithLayer("Bass", Clip("Bass", 1, 4));
        _builder.WithMarker("Snare", 2.5, "Bass");
        _builder.Build("Bass");
        _builder.PlayUntilBar(5);

        _builder.EventsOf(MusicEventType.Marker).Should().BeEmpty();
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
        _builder.EventTypes(MusicEventType.ShotQueued, MusicEventType.ShotDropped).Should().Equal(MusicEventType.ShotQueued, MusicEventType.ShotStarted, MusicEventType.ShotEnded);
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
        _builder.EventsOf(MusicEventType.ShotQueued).Should().ContainSingle();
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
        _builder.EventTypes(MusicEventType.ShotQueued, MusicEventType.ShotDropped).Should().Equal(MusicEventType.ShotQueued, MusicEventType.ShotDropped);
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
        _builder.EventTypes(MusicEventType.ShotQueued, MusicEventType.ShotDropped).Should().BeEmpty();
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
        _builder.EventTypes(MusicEventType.ShotQueued, MusicEventType.ShotDropped).Should().StartWith(new MusicEventType[] { MusicEventType.ShotQueued, MusicEventType.ShotStarted });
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
        MusicEvent queued = _builder.EventsOf(MusicEventType.ShotQueued)[0];
        queued.Wait.Should().BeApproximately(wait, 1e-9);
        queued.Length.Should().Be(1.5);
        MusicEvent started = _builder.EventsOf(MusicEventType.ShotStarted)[0];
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
        double held = _builder.Sequencer.Stop(_builder.Frame(1.6), new MusicSequence(), false, false);
        _builder.PlayUntilBar(2.5);
        _builder.Start(_builder.Frame(3), held);
        _builder.PlayUntilBar(4);

        held.Should().BeApproximately(1.6, 0.001);
        List<MusicVoiceStart> bass = _builder.StartsOf("Bass");
        bass[1].Frame.Should().Be(_builder.Frame(3));
        bass[1].Pattern.Start.Should().BeApproximately(0.6 * Bar, 1);
        bass[2].Frame.Should().Be(_builder.Frame(3.4), "the queued change waited for the next bar of the street");
        _builder.Sequencer.GetCue(_builder.Heard).Should().Be(_builder.Name("Inn"));
    }

    [Fact]
    public void SavesTheCueBeingEnteredAtItsFirstBar()
    {
        WithTwoCues();
        _builder.WithLayer("Drums", Clip("Drums", 5, 4)).Fills.Add(_builder.Fill("Inn", MusicFillKindType.In, "FillIn"));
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
        rain.Fills.Add(_builder.Fill("Rain", MusicFillKindType.In, "FillIn"));
        _builder.Build();
        _builder.PlayUntilBar(1.1);
        _builder.Want("Rain");
        long asked = _builder.Heard + MusicSequencerTestsBuilder.Lookahead;
        _builder.PlayUntilBar(1.2);

        MusicVoiceStart bed = _builder.StartsOf("Bed").Should().ContainSingle().Subject;
        bed.Pattern.Period.Should().Be(4 * Bar, "without a grid a clip loops its file");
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
        MusicEvent second = _builder.Beats[_builder.Beats.Count - 1];
        _builder.PlayUntilBar(5.3);

        second.Bar.Should().Be(2);
        second.Beat.Should().Be(2);
        MusicEvent last = _builder.Beats[_builder.Beats.Count - 1];
        last.Bar.Should().Be(1, "the cue went round");
        last.Beat.Should().Be(2);
        _builder.Sequencer.GetPosition(_builder.Heard).Bar.Should().Be(1);
    }

    private static MusicClip Clip(string sound, double bar, double bars)
    {
        return MusicSequencerTestsBuilder.Clip(sound, bar, bars);
    }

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
