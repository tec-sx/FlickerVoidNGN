using System.Numerics;
using Straylight.Engine.Managers.Sound;
using Straylight.Engine.Services.Memory;
using Straylight.Extensions.Presentation.Music.Arrangement;
using Straylight.Extensions.Presentation.Music.Playing;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Extensions.Presentation.Music.Tests.Playing;

public sealed class MusicPlayerTests : IDisposable
{
    private const float Close = 0.002f;
    private const int Bar = MusicPlayerTestsBuilder.BarFrames;

    private const string TwoCues = "\"tempo\": 480, \"cues\": [ { \"name\": \"Music.Street\", \"bar\": 1, \"bars\": 2 }, { \"name\": \"Music.Street.Inn\", \"bar\": 3, \"bars\": 2 } ]";
    private const string Floor = """{ "entities": [ { "id": "0000000000000009", "name": "Floor", "transform": { } } ] }""";

    private static readonly string Bass = MusicPlayerTestsBuilder.Layer("Bass", "Bass.wav");
    private static readonly string LongBass = MusicPlayerTestsBuilder.Layer("Bass", "Bass.wav", bars: 4);
    private static readonly string InnDrums = MusicPlayerTestsBuilder.Layer("Drums", "Drums.wav", 3, 2, """ "fills": [ { "cue": "Music.Street.Inn", "kind": "in", "sound": "FillIn.wav" }, { "cue": "Music.Street.Inn", "kind": "out", "sound": "FillOut.wav" } ] """);

    private readonly MusicPlayerTestsBuilder _builder = new MusicPlayerTestsBuilder();
    private long _first;

    public MusicPlayerTests()
    {
        _builder.WithClip("Bass", 0.1f);
        _builder.WithClip("Drums", 0.2f);
        _builder.WithClip("FillIn", 0.4f);
        _builder.WithClip("FillOut", 0.05f);
        _builder.WithClip("TwoBars", 0.2f, 0.3f);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void PlaysALayersClipFromTheFirstBarAndLoopsIt()
    {
        string music = _builder.WithArrangement("Street", Bass);
        _builder.Build();

        Start(music);
        PlayTo(2.6);

        _builder.HeardAt(_first - 1).Should().Be(0);
        _builder.HeardAt(_first).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 2.5).Should().BeApproximately(0.1f, Close);
        _builder.Music.GetCurrent(AudioBusType.Music)!.Path.Should().Be(music);
    }

    [Fact]
    public void ChangesToTheCueAskedForWithTheFillInOfTheLayerComingIn()
    {
        string music = _builder.WithArrangement("Street", LongBass + ", " + InnDrums, TwoCues);
        _builder.Build();
        Start(music);
        PlayTo(1.5);

        _builder.Music.Ask(_builder.Tag("Music.Street.Inn"));
        PlayTo(3.6);

        _builder.HeardAtBar(_first, 1.9).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 2.5).Should().BeApproximately(0.5f, Close, "the drums' fill-in plays over the street's last bar");
        _builder.HeardAtBar(_first, 3.5).Should().BeApproximately(0.3f, Close);
        _builder.Music.GetCue(AudioBusType.Music).Should().Be(_builder.Tag("Music.Street.Inn"));
        _builder.Music.IsLayerOn("Drums", AudioBusType.Music).Should().BeTrue();
        List<MusicEvent> cues = Cues();
        cues.Count.Should().Be(3);
        Describe(cues[0]).Should().Be("CueStarted Music.Street");
        Describe(cues[1]).Should().Be("CueQueued Music.Street.Inn");
        Describe(cues[2]).Should().Be("CueStarted Music.Street.Inn");
    }

    [Fact]
    public void PlaysTheCueSetOverTheAsksUntilItIsSetToNone()
    {
        string music = _builder.WithArrangement("Street", LongBass + ", " + InnDrums, TwoCues);
        _builder.Build();
        Start(music);
        PlayTo(1.2);

        _builder.Music.SetCue(_builder.Tag("Music.Street.Inn"), AudioBusType.Music);
        PlayTo(3.6);
        Tag chosen = _builder.Music.GetCue(AudioBusType.Music);
        _builder.Music.Ask(_builder.Tag("Music.Other"));
        PlayTo(5.5);
        Tag asked = _builder.Music.GetCue(AudioBusType.Music);
        _builder.Music.SetCue(Tag.None, AudioBusType.Music);
        PlayTo(7.6);

        chosen.Should().Be(_builder.Tag("Music.Street.Inn"));
        asked.Should().Be(_builder.Tag("Music.Street.Inn"), "an ask for nothing in the arrangement leaves the cue set alone");
        _builder.Music.GetCue(AudioBusType.Music).Should().Be(_builder.Tag("Music.Street"), "with none set, the asks choose again and none asks for the inn");
    }

    [Fact]
    public void CancelsAChangeWhenThePlayingCueIsSetAgain()
    {
        string music = _builder.WithArrangement("Street", LongBass + ", " + InnDrums, TwoCues);
        _builder.Build();
        Start(music);
        PlayTo(1.1);

        _builder.Music.SetCue(_builder.Tag("Music.Street.Inn"), AudioBusType.Music);
        PlayTo(1.2);
        Tag queued = _builder.Music.GetQueuedCue(AudioBusType.Music);
        _builder.Music.SetCue(_builder.Tag("Music.Street"), AudioBusType.Music);
        PlayTo(3.6);

        queued.Should().Be(_builder.Tag("Music.Street.Inn"));
        _builder.Music.GetQueuedCue(AudioBusType.Music).IsNone.Should().BeTrue();
        _builder.Music.GetCue(AudioBusType.Music).Should().Be(_builder.Tag("Music.Street"));
    }

    [Fact]
    public void LeavesTheCueWithTheFillOutOfTheLayerGoingOutWhenTheAskIsReleased()
    {
        string music = _builder.WithArrangement("Street", LongBass + ", " + InnDrums, TwoCues);
        _builder.Build();
        Tag inn = _builder.Tag("Music.Street.Inn");
        _builder.Music.Ask(inn);
        Start(music);
        PlayTo(1.5);

        _builder.Music.Release(inn);
        PlayTo(3);

        _builder.HeardAtBar(_first, 1.4).Should().BeApproximately(0.3f, Close);
        _builder.HeardAtBar(_first, 2.5).Should().BeApproximately(0.15f, Close, "the fill-out plays over the street's first bar");
        _builder.Music.GetCue(AudioBusType.Music).Should().Be(_builder.Tag("Music.Street"));
    }

    [Fact]
    public void AsksForACueWithATagBelowItsName()
    {
        string music = _builder.WithArrangement("Street", LongBass, TwoCues);
        _builder.Build();
        Start(music);
        PlayTo(1.5);

        _builder.Music.Ask(_builder.Tag("Music.Street.Inn.Bar"));
        PlayTo(3);

        _builder.Music.GetCue(AudioBusType.Music).Should().Be(_builder.Tag("Music.Street.Inn"), "the cue nearest the tag asked takes it");
    }

    [Fact]
    public void PlaysTheCueAskedForMostRecentlyAndTheOneBeforeOnceItIsReleased()
    {
        string cues = "\"tempo\": 480, \"cues\": [ { \"name\": \"Music.Street\", \"bar\": 1, \"bars\": 1 }, { \"name\": \"Music.Street.Inn\", \"bar\": 2, \"bars\": 1 }, { \"name\": \"Music.Street.Cellar\", \"bar\": 3, \"bars\": 1 } ]";
        string music = _builder.WithArrangement("Street", MusicPlayerTestsBuilder.Layer("Bass", "Bass.wav", bars: 3), cues);
        _builder.Build();
        Tag inn = _builder.Tag("Music.Street.Inn");
        Tag cellar = _builder.Tag("Music.Street.Cellar");
        Start(music);

        _builder.Music.Ask(inn);
        PlayTo(3);
        Tag first = _builder.Music.GetCue(AudioBusType.Music);
        _builder.Music.Ask(cellar);
        PlayTo(5);
        Tag second = _builder.Music.GetCue(AudioBusType.Music);
        _builder.Music.Release(cellar);
        PlayTo(7);
        Tag third = _builder.Music.GetCue(AudioBusType.Music);
        _builder.Music.Release(inn);
        PlayTo(9);

        first.Should().Be(inn);
        second.Should().Be(cellar);
        third.Should().Be(inn);
        _builder.Music.GetCue(AudioBusType.Music).Should().Be(_builder.Tag("Music.Street"));
    }

    [Fact]
    public void KeepsALayerWithATriggerOutUntilATagBelowItIsAsked()
    {
        string drums = MusicPlayerTestsBuilder.Layer("Drums", "Drums.wav", more: """ "triggers": [ "Music.Drums" ] """);
        string music = _builder.WithArrangement("Street", Bass + ", " + drums);
        _builder.Build();
        Start(music);
        PlayTo(1.5);

        _builder.Music.Ask(_builder.Tag("Music.Other"));
        PlayTo(2.5);
        bool before = _builder.Music.IsLayerOn("Drums", AudioBusType.Music);
        _builder.Music.Ask(_builder.Tag("Music.Drums.Inn"));
        PlayTo(4);

        before.Should().BeFalse();
        _builder.Music.IsLayerOn("Drums", AudioBusType.Music).Should().BeTrue();
        _builder.HeardAtBar(_first, 3.5).Should().BeApproximately(0.3f, Close, "the bass plus the drums");
    }

    [Fact]
    public void PlaysALayerWhileItsConditionsHold()
    {
        string pad = MusicPlayerTestsBuilder.Layer("Pad", "Drums.wav", more: """ "when": [ { "type": "fact", "fact": "Time.Dusk" } ] """);
        string music = _builder.WithArrangement("Street", Bass + ", " + pad);
        _builder.Build();
        Start(music);
        PlayTo(1.5);

        _builder.Game.Facts.Set(_builder.Tag("Time.Dusk"), FactValue.From(true));
        PlayTo(3);

        _builder.HeardAtBar(_first, 1.5).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 2.5).Should().BeApproximately(0.3f, Close);
    }

    [Fact]
    public void PlaysTheCueAMusicAreaAsksForWhileSomeoneStandsInIt()
    {
        string scene = """
            { "entities": [
              { "id": "0000000000000001", "name": "Inn Room Music", "transform": { "position": [0, 1, 0] }, "trigger": { "kind": "Music.Street.Inn", "activatedBy": "Role.Walker", "shape": { "box": [2, 1, 2] } } },
              { "id": "0000000000000002", "name": "Walker", "transform": { "position": [10, 0.9, 0] }, "tags": [ "Role.Walker" ], "rigidBody": { "kind": "kinematic", "layer": "character", "shape": { "capsule": [0.3, 1.8] } } }
            ] }
            """;
        string music = _builder.WithArrangement("Street", LongBass + ", " + InnDrums, TwoCues);
        _builder.Audio.WithScene(scene);
        _builder.Build();
        Entity walker = _builder.Game.Names.Find(new EntityId(2));
        Start(music);
        PlayTo(1.2);

        _builder.Game.Physics.MoveKinematic(walker, new Vector3(0, 0.9f, 0), Quaternion.Identity);
        PlayTo(3.5);
        Tag inside = _builder.Music.GetCue(AudioBusType.Music);
        _builder.Game.Physics.MoveKinematic(walker, new Vector3(10, 0.9f, 0), Quaternion.Identity);
        PlayTo(5.5);

        inside.Should().Be(_builder.Tag("Music.Street.Inn"));
        _builder.Music.GetCue(AudioBusType.Music).Should().Be(_builder.Tag("Music.Street"));
    }

    [Fact]
    public void TakesTheArrangementsPlaceOnItsNextBar()
    {
        string street = _builder.WithArrangement("Street", Bass);
        string cellar = _builder.WithArrangement("Cellar", MusicPlayerTestsBuilder.Layer("Lead", "TwoBars.wav", bars: 2));
        _builder.Build();
        Start(street);
        PlayTo(1.5);

        _builder.Music.Play(_builder.Find(cellar));
        _builder.PlayFor(Bar * 2);

        _builder.HeardAtBar(_first, 1.9).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 2.5).Should().BeApproximately(0.2f, Close);
        _builder.HeardAtBar(_first, 3.5).Should().BeApproximately(0.3f, Close);
        _builder.Music.GetCurrent(AudioBusType.Music)!.Path.Should().Be(cellar);
    }

    [Fact]
    public void HoldsTheArrangementBelowAPushedOneAndContinuesItWhereItStopped()
    {
        string street = _builder.WithArrangement("Street", MusicPlayerTestsBuilder.Layer("Lead", "TwoBars.wav", bars: 2));
        string hub = WithHub("\"tempo\": 480");
        _builder.Build();
        Start(street);
        PlayTo(2.5);

        _builder.Music.Push(_builder.Find(hub));
        _builder.PlayFor(Bar * 3);
        string onTop = _builder.Music.GetCurrent(AudioBusType.Music)!.Path;
        _builder.Music.Pop(AudioBusType.Music);
        _builder.PlayFor(Bar * 4);

        onTop.Should().Be(hub);
        _builder.HeardAtBar(_first, 3.5).Should().BeApproximately(0.6f, Close, "the fill-in plays over the street's third bar");
        _builder.HeardAtBar(_first, 4.5).Should().BeApproximately(0.6f, Close, "the song plays alone");
        _builder.HeardAtBar(_first, 5.5).Should().BeApproximately(0.6f, Close);
        _builder.HeardAtBar(_first, 6.5).Should().BeApproximately(0.35f, Close, "the street continues with its second bar under the fill-out");
        _builder.HeardAtBar(_first, 7.5).Should().BeApproximately(0.2f, Close);
        _builder.Music.GetCurrent(AudioBusType.Music)!.Path.Should().Be(street);
    }

    [Fact]
    public void KeepsTheTempoOfTheArrangementBelowForAPushedOneThatAsksForIt()
    {
        string street = _builder.WithArrangement("Street", MusicPlayerTestsBuilder.Layer("Lead", "TwoBars.wav", bars: 2));
        string hub = WithHub("\"tempo\": 120, \"tempoFromBelow\": true");
        _builder.Build();
        Start(street);
        PlayTo(2.5);

        _builder.Music.Push(_builder.Find(hub));
        _builder.PlayFor(Bar * 3);
        _builder.Music.Pop(AudioBusType.Music);
        _builder.PlayFor(Bar * 4);

        _builder.HeardAtBar(_first, 4.5).Should().BeApproximately(0.6f, Close, "the song plays on the street's grid");
        _builder.HeardAtBar(_first, 6.5).Should().BeApproximately(0.35f, Close);
    }

    [Fact]
    public void DescribesTheStackFromTheTopDownWithWhatHoldsBelow()
    {
        string street = _builder.WithArrangement("Street", MusicPlayerTestsBuilder.Layer("Lead", "TwoBars.wav", bars: 2));
        string hub = _builder.WithArrangement("Hub", MusicPlayerTestsBuilder.Layer("Song", "TwoBars.wav", bars: 2));
        _builder.Build();
        Start(street);
        PlayTo(2.5);
        _builder.Music.Push(_builder.Find(hub));
        _builder.PlayFor(Bar * 3);

        MusicStackEntry[] stack = new MusicStackEntry[4];
        int count = _builder.Music.GetStack(AudioBusType.Music, stack);

        count.Should().Be(2);
        stack[0].Arrangement.Path.Should().Be(hub);
        stack[0].IsHeld.Should().BeFalse();
        stack[1].Arrangement.Path.Should().Be(street);
        stack[1].IsHeld.Should().BeTrue();
        stack[1].Bar.Should().BeApproximately(1, 0.01, "it was held as it went round to its first bar");
        stack[1].Layers.Should().Be(1, "the street's lead sounded when it was held");
    }

    [Fact]
    public void StopsOnTheNextBar()
    {
        string music = _builder.WithArrangement("Street", Bass);
        _builder.Build();
        Start(music);
        PlayTo(1.5);

        _builder.Music.Stop(AudioBusType.Music);
        _builder.PlayFor(Bar * 2);

        _builder.HeardAtBar(_first, 1.99).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 2.5).Should().Be(0);
        _builder.Music.GetCurrent(AudioBusType.Music).Should().BeNull();
    }

    [Fact]
    public void StopsNowWithoutWaitingForTheNextBar()
    {
        string music = _builder.WithArrangement("Street", Bass);
        _builder.Build();
        Start(music);
        PlayTo(1.5);

        _builder.Music.StopNow(AudioBusType.Music);
        _builder.PlayFor(Bar / 4);

        _builder.Music.GetCurrent(AudioBusType.Music).Should().BeNull();
        _builder.HeardAt(_builder.Position - 1).Should().Be(0);
    }

    [Fact]
    public void StartsAnArrangementAsFarAheadAsItsLookaheadSays()
    {
        string music = _builder.WithArrangement("Ambience", Bass, "\"tempo\": 0, \"bus\": \"ambience\"");
        _builder.Build();
        _builder.Music.Lookahead = 9600 - (AudioFormat.BlockFrames * 2);

        _builder.Music.Play(_builder.Find(music));
        _builder.PlayFor(20000);

        _builder.HeardAt(9000).Should().Be(0);
        _builder.HeardAt(12000).Should().BeGreaterThan(0);
    }

    [Fact]
    public void FadesTheLayersOfAnArrangementWithoutATempoInAtOnce()
    {
        string bed = MusicPlayerTestsBuilder.Layer("Bed", "Bass.wav", more: "\"fadeIn\": 0.5");
        string music = _builder.WithArrangement("Ambience", bed, "\"tempo\": 0, \"bus\": \"ambience\"");
        _builder.Build();

        _builder.Music.Play(_builder.Find(music));
        _builder.PlayFor(40000);

        long start = MusicExtensionTestsBuilder.Lookahead;
        _builder.HeardAt(start + 12000).Should().BeApproximately(0.05f, 0.005f);
        _builder.HeardAt(start + 30000).Should().BeApproximately(0.1f, Close);
        _builder.Music.GetCurrent(AudioBusType.Ambience)!.Path.Should().Be(music);
    }

    [Fact]
    public void ThrowsAScatterLayersSoundsAroundTheListener()
    {
        string bark = _builder.Audio.WithSound("Bark", "\"bus\": \"ambience\", \"range\": 100", 0.5f);
        string dogs = "{ \"name\": \"Dogs\", \"scatter\": { \"sounds\": [ \"" + bark + "\" ], \"seed\": 3, \"everyMin\": 0.5, \"everyMax\": 0.5, \"near\": 2, \"far\": 4 }, \"clips\": [ { \"bar\": 1, \"bars\": 24 } ] }";
        string music = _builder.WithArrangement("Ambience", dogs, "\"tempo\": 0, \"bus\": \"ambience\"");
        _builder.Build();

        _builder.Music.Play(_builder.Find(music));
        _builder.PlayFor(48000);

        _builder.HeardAt(12000).Should().Be(0);
        MathF.Abs(_builder.HeardAt(40000)).Should().BeGreaterThan(0);
    }

    [Theory]
    [InlineData(12, false)]
    [InlineData(20, true)]
    [InlineData(1, true)]
    public void ThrowsAScatterLayersSoundsOnlyInTheHoursOfItsRegionsWithoutATempo(float hour, bool heard)
    {
        string bark = _builder.Audio.WithSound("Bark", "\"bus\": \"ambience\", \"range\": 100", 0.5f);
        string dogs = "{ \"name\": \"Dogs\", \"scatter\": { \"sounds\": [ \"" + bark + "\" ], \"everyMin\": 0.5, \"everyMax\": 0.5 }, \"clips\": [ { \"bar\": 19, \"bars\": 4 }, { \"bar\": 24, \"bars\": 3 } ] }";
        string music = _builder.WithArrangement("Ambience", dogs, "\"tempo\": 0, \"bus\": \"ambience\"");
        _builder.Build();
        _builder.Game.Clock.Set(0, hour);

        _builder.Music.Play(_builder.Find(music));
        _builder.PlayFor(48000);

        bool sounded = _builder.HeardAt(40000) != 0;
        sounded.Should().Be(heard, "the regions run 18:00 to 22:00 and 23:00 past midnight to 02:00");
    }

    [Fact]
    public void ThrowsAScatterLayersSoundsOnlyInTheBarsOfItsRegions()
    {
        string bark = _builder.Audio.WithSound("Bark", "\"bus\": \"ambience\", \"range\": 100", 0.05f);
        string dogs = "{ \"name\": \"Dogs\", \"scatter\": { \"sounds\": [ \"" + bark + "\" ], \"everyMin\": 0.05, \"everyMax\": 0.05 }, \"clips\": [ { \"bar\": 4, \"bars\": 1 } ] }";
        string music = _builder.WithArrangement("Street", dogs);
        _builder.Build();

        _builder.Music.Play(_builder.Find(music));
        _builder.PlayFor(120000);

        long start = MusicExtensionTestsBuilder.Lookahead;
        _builder.HeardAt(start + (Bar * 2) + 6000).Should().Be(0, "bars 1 to 3 lie before the region");
        MathF.Abs(_builder.HeardAt(start + (Bar * 3) + 12000)).Should().BeGreaterThan(0);
    }

    [Fact]
    public void NeverPlaysTheSoundOfAScatterLayersRegion()
    {
        string bark = _builder.Audio.WithSound("Bark", "\"bus\": \"ambience\"", 0.5f);
        string dogs = "{ \"name\": \"Dogs\", \"scatter\": { \"sounds\": [ \"" + bark + "\" ], \"everyMin\": 100, \"everyMax\": 100 }, \"clips\": [ { \"sound\": \"Bass.wav\", \"bar\": 1, \"bars\": 4 } ] }";
        string music = _builder.WithArrangement("Street", dogs);
        _builder.Build();

        _builder.Music.Play(_builder.Find(music));
        _builder.PlayFor(48000);

        _builder.HeardAt(MusicExtensionTestsBuilder.Lookahead + 12000).Should().Be(0);
    }

    [Fact]
    public void PlaysAShotOnItsNextBlock()
    {
        _builder.WithClip("Sting", 0.5f);
        string music = _builder.WithArrangement("Street", Bass, "\"tempo\": 480, \"shots\": [ { \"name\": \"Music.Shot.Key\", \"sound\": \"Sting.wav\", \"blocks\": [ 1.25 ] } ]");
        _builder.Build();
        Start(music);
        PlayTo(1.1);

        _builder.Music.Trigger(_builder.Tag("Music.Shot.Key"));
        PlayTo(2.5);

        _builder.HeardAtBar(_first, 1.24).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 1.26).Should().BeApproximately(0.6f, Close);
        List<MusicEvent> shots = Shots();
        shots.Count.Should().Be(3);
        shots[0].Type.Should().Be(MusicEventType.ShotQueued);
        shots[1].Type.Should().Be(MusicEventType.ShotStarted);
        shots[2].Type.Should().Be(MusicEventType.ShotEnded);
    }

    [Fact]
    public void FiresAShotWhenATagBelowItsNameIsAsked()
    {
        _builder.WithClip("Sting", 0.5f);
        string music = _builder.WithArrangement("Street", Bass, "\"tempo\": 480, \"shots\": [ { \"name\": \"Music.Shot.Key\", \"sound\": \"Sting.wav\", \"blocks\": [ 1 ] } ]");
        _builder.Build();
        Start(music);
        PlayTo(1.1);

        _builder.Music.Ask(_builder.Tag("Music.Shot.Key.Found"));
        PlayTo(2.5);

        _builder.HeardAtBar(_first, 1.9).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 2.1).Should().BeApproximately(0.6f, Close);
    }

    [Fact]
    public void PlaysAShotOnTheHoursWhenTheClockReachesItsBlock()
    {
        _builder.WithClip("Sting", 0.5f);
        string music = _builder.WithArrangement("Ambience", Bass, "\"tempo\": 0, \"bus\": \"ambience\", \"shots\": [ { \"name\": \"Music.Shot.Bell\", \"sound\": \"Sting.wav\", \"blocks\": [ 19 ] } ]");
        _builder.Build();
        _builder.Game.Clock.Set(0, 17.5f);
        _builder.Music.Play(_builder.Find(music));
        _builder.PlayFor(4800);

        _builder.Music.Trigger(_builder.Tag("Music.Shot.Bell"));
        _builder.PlayFor(4800);
        int queued = Shots().Count;

        _builder.Game.Clock.Set(0, 18.1f);
        _builder.PlayFor(4800);

        queued.Should().Be(1);
        Shots()[0].Type.Should().Be(MusicEventType.ShotQueued);
        Shots()[1].Type.Should().Be(MusicEventType.ShotStarted);
    }

    [Fact]
    public void SendsTheBeatsItReaches()
    {
        string music = _builder.WithArrangement("Street", LongBass);
        _builder.Build();
        Start(music);

        PlayTo(2.1);
        _builder.PlayFor(1000);

        List<MusicEvent> beats = _builder.EventsOf(MusicEventType.Beat);
        int[] bars = new int[] { 1, 1, 1, 1, 2 };
        int[] counted = new int[] { 1, 2, 3, 4, 1 };
        for (int i = 0; i < bars.Length; i++)
        {
            beats[i].Bar.Should().Be(bars[i]);
            beats[i].Beat.Should().Be(counted[i]);
        }

        _builder.Music.GetPosition(AudioBusType.Music).Bar.Should().Be(2);
    }

    [Fact]
    public void SendsAMarkerEachPassOfTheCueItIsIn()
    {
        string music = _builder.WithArrangement("Street", MusicPlayerTestsBuilder.Layer("Bass", "Bass.wav", bars: 2), "\"tempo\": 480, \"markers\": [ { \"name\": \"Music.Marker.Snare\", \"bar\": 2.5 } ]");
        _builder.Build();
        Start(music);

        PlayTo(5.6);

        List<MusicEvent> markers = _builder.EventsOf(MusicEventType.Marker);
        markers.Count.Should().Be(2);
        markers[0].Name.Should().Be(_builder.Tag("Music.Marker.Snare"));
        markers[0].Bar.Should().Be(2);
        markers[1].Bar.Should().Be(2);
    }

    [Fact]
    public void ContinuesASavedArrangementFromTheBarItHadReached()
    {
        string music = _builder.WithArrangement("Street", MusicPlayerTestsBuilder.Layer("Lead", "TwoBars.wav", bars: 2));
        _builder.Audio.WithScene(Floor);
        _builder.Build();
        Start(music);
        PlayTo(2.4);
        _builder.Game.Saves.Write("Quick", SaveKindType.Quick);
        _builder.PlayFor(1);
        _builder.Music.StopNow(AudioBusType.Music);
        _builder.PlayFor(Bar * 2);

        _builder.Game.Saves.Load("Quick", out string problem).Should().BeTrue(problem);
        long restored = _builder.Position + MusicExtensionTestsBuilder.Lookahead;
        _builder.PlayFor(Bar * 2);

        _builder.Music.GetCurrent(AudioBusType.Music)!.Path.Should().Be(music);
        _builder.HeardAt(restored + 12000).Should().BeApproximately(0.3f, Close, "it had played one whole bar, so it continues with its second");
        _builder.HeardAt(restored + 36000).Should().BeApproximately(0.2f, Close);
    }

    [Fact]
    public void SavesTheAsksOfScriptsButNotOfAreas()
    {
        string music = _builder.WithArrangement("Street", LongBass, TwoCues);
        _builder.Audio.WithScene(Floor);
        _builder.Build();
        Tag inn = _builder.Tag("Music.Street.Inn");
        _builder.Music.Ask(inn);
        Start(music);
        PlayTo(1.5);
        _builder.Game.Saves.Write("Quick", SaveKindType.Quick);
        _builder.PlayFor(1);
        _builder.Music.Release(inn);
        _builder.Music.StopNow(AudioBusType.Music);

        _builder.Game.Saves.Load("Quick", out string problem).Should().BeTrue(problem);
        _builder.PlayFor(Bar);

        _builder.Music.GetCue(AudioBusType.Music).Should().Be(inn);
        _builder.Music.IsAsked(inn).Should().BeTrue();
    }

    [Fact]
    public void SavesTheCueSetOverTheAsks()
    {
        string music = _builder.WithArrangement("Street", LongBass, TwoCues);
        _builder.Audio.WithScene(Floor);
        _builder.Build();
        Tag inn = _builder.Tag("Music.Street.Inn");
        Start(music);
        PlayTo(1.2);
        _builder.Music.SetCue(inn, AudioBusType.Music);
        PlayTo(1.5);
        _builder.Game.Saves.Write("Quick", SaveKindType.Quick);
        _builder.PlayFor(1);
        _builder.Music.StopNow(AudioBusType.Music);

        _builder.Game.Saves.Load("Quick", out string problem).Should().BeTrue(problem);
        _builder.PlayFor(Bar);

        _builder.Music.GetCue(AudioBusType.Music).Should().Be(inn);
    }

    [Fact]
    public void PlaysASceneMusicsArrangementsAsPlayBeginsAndStopsThemWhenNoneIsLeft()
    {
        string music = _builder.WithArrangement("Street", Bass);
        string ambience = _builder.WithArrangement("StreetAmbience", MusicPlayerTestsBuilder.Layer("Bed", "Drums.wav"), "\"tempo\": 0, \"bus\": \"ambience\"");
        _builder.Audio.WithScene("{ \"entities\": [ { \"id\": \"0000000000000001\", \"name\": \"Street Music\", \"sceneMusic\": { \"music\": \"" + music + "\", \"ambience\": \"" + ambience + "\" } } ] }");
        _builder.Build();

        _builder.PlayFor(9600);
        string? playing = _builder.Music.GetCurrent(AudioBusType.Music)?.Path;
        string? bed = _builder.Music.GetCurrent(AudioBusType.Ambience)?.Path;
        float heard = _builder.HeardAt(9000);
        _builder.Game.Entities.Destroy(_builder.Game.Names.Find(new EntityId(1)));
        _builder.PlayFor(Bar * 2);

        playing.Should().Be(music);
        bed.Should().Be(ambience);
        heard.Should().BeApproximately(0.3f, Close);
        _builder.Music.GetCurrent(AudioBusType.Music).Should().BeNull();
        _builder.Music.GetCurrent(AudioBusType.Ambience).Should().BeNull();
        _builder.HeardAt(_builder.Position - 1).Should().Be(0);
    }

    [Fact]
    public void StretchesALayersFilesFromItsOwnTempoToTheArrangementsWithoutChangingTheirLength()
    {
        _builder.WithClip("Slow", 0.2f, 0.4f);
        string music = _builder.WithArrangement("Street", MusicPlayerTestsBuilder.Layer("Slow", "Slow.wav", more: "\"tempo\": 240"));
        _builder.Build();

        Start(music);
        PlayTo(3);

        _builder.HeardAtBar(_first, 1.25).Should().BeApproximately(0.2f, Close);
        _builder.HeardAtBar(_first, 1.75).Should().BeApproximately(0.4f, Close);
        _builder.HeardAtBar(_first, 2.25).Should().BeApproximately(0.2f, Close);
        _builder.HeardAtBar(_first, 2.75).Should().BeApproximately(0.4f, Close);
    }

    [Fact]
    public void PlaysALayerOnItsOwnBus()
    {
        string music = _builder.WithArrangement("Street", MusicPlayerTestsBuilder.Layer("Bass", "Bass.wav", more: "\"bus\": \"ambience\""));
        _builder.Build();
        SoundMeters meters = new SoundMeters();
        Start(music);
        PlayTo(1.5);
        _builder.Audio.Sound.TakeMeters(meters);

        PlayTo(2.5);

        _builder.Audio.Sound.TakeMeters(meters);
        meters.BusPeaks[(int)AudioBusType.Ambience].Should().BeGreaterThan(0.05f);
        meters.BusPeaks[(int)AudioBusType.Music].Should().Be(0);
    }

    [Fact]
    public void ScalesTheLayersByTheirGainAndTheArrangements()
    {
        string music = _builder.WithArrangement("Street", MusicPlayerTestsBuilder.Layer("Bass", "Bass.wav", more: "\"gain\": 0.5"), "\"tempo\": 480, \"gain\": 0.5");
        _builder.Build();

        Start(music);
        PlayTo(1.5);

        _builder.HeardAtBar(_first, 1.4).Should().BeApproximately(0.025f, Close);
    }

    [Fact]
    public void TellsOnceOfMusicItCannotRead()
    {
        _builder.Audio.WithFile("Broken.slmusic", "{ \"tempo\": ");
        _builder.Build();

        _builder.Audio.Library.Find("Broken.slmusic").Should().BeNull();
        _builder.Audio.Library.Find("Nowhere.slmusic").Should().BeNull();
        _builder.Audio.Library.Find("Broken.slmusic").Should().BeNull();

        _builder.Audio.CountWarnings().Should().Be(2);
    }

    [Fact]
    public void SeeksToABarAndPlaysTheClipFromItsPlaceThere()
    {
        string music = _builder.WithArrangement("Street", MusicPlayerTestsBuilder.Layer("Lead", "TwoBars.wav", bars: 2));
        _builder.Build();
        Start(music);
        PlayTo(1.5);

        _builder.Music.Seek(2, AudioBusType.Music);
        _builder.PlayFor(Bar / 2);

        _builder.Music.GetPosition(AudioBusType.Music).Bar.Should().Be(2);
        _builder.HeardAt(_builder.Position - 1).Should().BeApproximately(0.3f, Close);
    }

    [Fact]
    public void PreviewsAnArrangementHeldInMemoryFromABar()
    {
        _builder.Build();
        MusicArrangement arrangement = new MusicArrangement();
        arrangement.Path = "Held.slmusic";
        arrangement.BeatsPerMinute = 480;
        MusicLayer lead = new MusicLayer("Lead");
        lead.Clips.Add(new MusicClip("TwoBars.wav", 1, 2));
        arrangement.Layers.Add(lead);

        _builder.Music.Preview(arrangement, 2);
        _builder.PlayFor(Bar / 2);

        _builder.Music.GetCurrent(AudioBusType.Music).Should().BeSameAs(arrangement);
        _builder.HeardAt(_builder.Position - 1).Should().BeApproximately(0.3f, Close);
    }

    [Fact]
    public void PlaysEveryLayerWhateverItsConditionsWhileToldToIgnoreThem()
    {
        string pad = MusicPlayerTestsBuilder.Layer("Pad", "Drums.wav", more: """ "when": [ { "type": "fact", "fact": "Time.Dusk" } ] """);
        string music = _builder.WithArrangement("Street", Bass + ", " + pad);
        _builder.Build();
        _builder.Music.IgnoreConditions = true;
        Start(music);

        PlayTo(1.5);

        _builder.HeardAtBar(_first, 1.4).Should().BeApproximately(0.3f, Close);
    }

    [Fact]
    public void TellsTheBarsLeftBeforeAChangeAlreadyScheduled()
    {
        string music = _builder.WithArrangement("Street", LongBass + ", " + InnDrums, TwoCues);
        _builder.Build();
        Start(music);
        PlayTo(1.25);
        _builder.Music.GetBarsToChange(AudioBusType.Music).Should().Be(double.NaN);

        _builder.Music.Ask(_builder.Tag("Music.Street.Inn"));
        PlayTo(1.5);

        _builder.Music.GetBarsToChange(AudioBusType.Music).Should().BeApproximately(1.5, 0.05);
        long frame = _builder.Music.GetFrameOfBar(2, AudioBusType.Music);
        frame.Should().Be(_first + Bar);
    }

    [Fact]
    public void MutesAndSolosLayersWithoutTakingThemOut()
    {
        string music = _builder.WithArrangement("Street", Bass + ", " + MusicPlayerTestsBuilder.Layer("Drums", "Drums.wav"));
        _builder.Build();
        Start(music);
        PlayTo(1.5);
        _builder.HeardAtBar(_first, 1.4).Should().BeApproximately(0.3f, Close);

        _builder.Music.SetLayerMuted("Drums", true);
        PlayTo(2.5);
        _builder.HeardAtBar(_first, 2.4).Should().BeApproximately(0.1f, Close);
        _builder.Music.IsLayerOn("Drums", AudioBusType.Music).Should().BeTrue();

        _builder.Music.SetLayerMuted("Drums", false);
        _builder.Music.SetLayerSoloed("Drums", true);
        PlayTo(3.5);
        _builder.HeardAtBar(_first, 3.4).Should().BeApproximately(0.2f, Close);
    }

    [Fact]
    public void ScalesALayersGainAndMetersItsLevel()
    {
        string music = _builder.WithArrangement("Street", Bass);
        _builder.Build();
        SoundMeters meters = new SoundMeters();
        Start(music);
        _builder.Music.SetLayerGain("Bass", 0.5f);
        PlayTo(1.5);
        _builder.Audio.Sound.TakeMeters(meters);
        PlayTo(2.5);

        _builder.Audio.Sound.TakeMeters(meters);

        _builder.Music.GetLayerLevel("Bass", AudioBusType.Music, meters).Should().BeApproximately(0.05f, Close);
        _builder.Music.GetLayerLevel("Missing", AudioBusType.Music, meters).Should().Be(0);
    }

    [Fact]
    public void MetersAShotLayersLevel()
    {
        _builder.WithClip("Sting", 0.5f);
        string music = _builder.WithArrangement("Street", Bass, "\"tempo\": 480, \"shots\": [ { \"name\": \"Music.Shot.Key\", \"sound\": \"Sting.wav\", \"blocks\": [ 1.25 ] } ]");
        _builder.Build();
        SoundMeters meters = new SoundMeters();
        Start(music);
        PlayTo(1.1);
        _builder.Music.Trigger(_builder.Tag("Music.Shot.Key"));
        _builder.Audio.Sound.TakeMeters(meters);

        PlayTo(1.4);
        _builder.Audio.Sound.TakeMeters(meters);

        _builder.Music.GetShotLevel(_builder.Tag("Music.Shot.Key"), AudioBusType.Music, meters).Should().BeApproximately(0.5f, Close);
        _builder.Music.GetShotLevel(_builder.Tag("Music.Shot.Missing"), AudioBusType.Music, meters).Should().Be(0);
    }

    [Theory]
    [InlineData(480)]
    [InlineData(1600)]
    [InlineData(2400)]
    public void ChangesTheCueWithItsFillOnTheBarHoweverLongTheFramesAre(int frame)
    {
        _builder.Audio.WithTheGamesLookahead().SetFrame(frame);
        string shots = ", \"shots\": [ { \"name\": \"Music.Shot.Key\", \"sound\": \"FillIn.wav\", \"blocks\": [ 1.5 ] } ]";
        string music = _builder.WithArrangement("Street", LongBass + ", " + InnDrums, TwoCues + shots);
        _builder.Build();
        _first = _builder.Position + 4800 + (AudioFormat.BlockFrames * 2);
        _builder.Music.Play(_builder.Find(music));
        PlayTo(1.2);
        _builder.Music.Ask(_builder.Tag("Music.Street.Inn"));

        // One frame of 100 ms just before the fill comes in and one before the bar line.
        PlayTo(1.95);
        Hitch(frame);
        PlayTo(2.95);
        Hitch(frame);
        PlayTo(3.6);

        _builder.HeardAtBar(_first, 1.999).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 2.02).Should().BeApproximately(0.5f, Close);
        _builder.HeardAtBar(_first, 2.98).Should().BeApproximately(0.5f, Close);
        _builder.HeardAtBar(_first, 3.02).Should().BeApproximately(0.3f, Close);
        _builder.Audio.Sound.LateStarts.Should().Be(0);
    }

    [Fact]
    public void FollowsAGameWhoseFramesAreLongerThanItsLookaheadAndCountsWhatCameLate()
    {
        _builder.Audio.WithTheGamesLookahead();
        string music = _builder.WithArrangement("Street", LongBass + ", " + InnDrums, TwoCues);
        _builder.Build();
        MusicStatistics statistics = new MusicStatistics();
        _builder.Music.GetStatistics(ref statistics);
        int shortest = statistics.Lookahead;
        _builder.Music.Play(_builder.Find(music));

        _builder.Audio.SetFrame(12000);
        _builder.PlayFor(24000);
        _builder.Music.GetStatistics(ref statistics);
        int longest = statistics.Lookahead;
        long late = _builder.Audio.Sound.LateStarts;
        _builder.Music.Ask(_builder.Tag("Music.Street.Inn"));
        _builder.PlayFor(96000);
        long lateAfter = _builder.Audio.Sound.LateStarts;
        _builder.Audio.SetFrame(480);
        _builder.PlayFor(480000);
        _builder.Music.GetStatistics(ref statistics);

        shortest.Should().Be(4800 + 512);
        longest.Should().Be(12000 + 512);
        lateAfter.Should().Be(late, "the frames before told how long they are");
        statistics.Lookahead.Should().Be(shortest, "long frames are forgotten in seconds");
    }

    [Fact]
    public void ALayerRefusedAVoiceJoinsInStepWhenOneIsFree()
    {
        _builder.WithClip("Steps", 0.1f, 0.2f, 0.3f, 0.4f);
        string music = _builder.WithArrangement("Street", MusicPlayerTestsBuilder.Layer("Steps", "Steps.wav", bars: 4));
        _builder.Build();
        SoundManager sound = _builder.Audio.Sound;
        SoundClip taken = _builder.Audio.Audio.Library.FindClip("Bass.wav")!;
        VoiceDescription silent = new VoiceDescription(AudioBusType.Effects);
        silent.Left = 0;
        silent.Right = 0;
        silent.Loops = true;
        VoiceHandle[] voices = new VoiceHandle[SoundManager.MaxVoices];
        for (int i = 0; i < voices.Length; i++)
        {
            voices[i] = sound.Play(taken, in silent);
        }

        Start(music);
        PlayTo(2.5);
        float refused = _builder.HeardAtBar(_first, 2.4);
        sound.Stop(voices[0], 0);
        PlayTo(3.5);

        refused.Should().Be(0);
        _builder.HeardAtBar(_first, 2.9).Should().BeApproximately(0.2f, Close, "it plays the bar it would be at");
        _builder.HeardAtBar(_first, 3.4).Should().BeApproximately(0.3f, Close);
        _builder.Audio.CountWarnings().Should().Be(2, "the Engine tells of the voices and the music of its layer, once");
    }

    [Fact]
    public void ALayerWhoseTempoIsTooFarFromTheMusicsPlaysAsItIsAndIsTold()
    {
        string music = _builder.WithArrangement("Street", MusicPlayerTestsBuilder.Layer("Bass", "Bass.wav", more: "\"tempo\": 40"));
        _builder.Build();

        Start(music);
        PlayTo(1.5);

        _builder.Music.StretchedClips.Should().Be(0);
        _builder.HeardAtBar(_first, 1.3).Should().BeApproximately(0.1f, Close);
        _builder.Audio.CountWarnings().Should().Be(1);
    }

    [Fact]
    public void AChangedSoundIsHeardFromItsNextStartAndTheOldOneIsLetGo()
    {
        _builder.WithClip("Song", 0.6f);
        string music = _builder.WithArrangement("Street", MusicPlayerTestsBuilder.Layer("Song", "Song.wav", bars: 4), TwoCues);
        _builder.Build();
        SoundClip old = _builder.Audio.Audio.Library.FindClip("Song.wav")!;
        Start(music);
        PlayTo(1.5);

        _builder.WithClip("Song", 0.3f);
        _builder.Game.Engine.Resources.NotifyChanged("Song.wav");
        _builder.Game.Engine.Resources.DeliverChanges();
        PlayTo(1.8);
        bool keptWhilePlaying = !old.Samples.IsEmpty;
        _builder.Music.Ask(_builder.Tag("Music.Street.Inn"));
        PlayTo(5.8);

        keptWhilePlaying.Should().BeTrue();
        _builder.HeardAtBar(_first, 1.7).Should().BeApproximately(0.6f, Close, "what plays is heard to its end");
        _builder.HeardAtBar(_first, 5.5).Should().BeApproximately(0.3f, Close);
        old.Samples.IsEmpty.Should().BeTrue();
        _builder.Audio.CountWarnings().Should().Be(0);
    }

    [Fact]
    public void AChangedSoundsStretchIsMadeAgainAndTheOldOneIsLetGo()
    {
        _builder.WithClip("Song", 0.6f);
        string music = _builder.WithArrangement("Street", MusicPlayerTestsBuilder.Layer("Song", "Song.wav", bars: 4, more: "\"tempo\": 240"), TwoCues);
        _builder.Build();
        MemoryStatistics statistics = new MemoryStatistics();
        Start(music);
        PlayTo(2);
        _builder.Game.Engine.Memory.GetStatistics(ref statistics);
        long before = statistics.GetNativeBytes(MemoryTagType.Sound);

        _builder.WithClip("Song", 0.3f);
        _builder.Game.Engine.Resources.NotifyChanged("Song.wav");
        _builder.Game.Engine.Resources.DeliverChanges();
        _builder.Music.Ask(_builder.Tag("Music.Street.Inn"));
        PlayTo(5.8);
        _builder.Game.Engine.Memory.GetStatistics(ref statistics);

        _builder.HeardAtBar(_first, 5.25).Should().BeApproximately(0.3f, Close);
        _builder.Music.StretchedClips.Should().Be(1);
        statistics.GetNativeBytes(MemoryTagType.Sound).Should().Be(before, "the old sound and its stretch gave their memory back");
    }

    private void Hitch(int frame)
    {
        _builder.Audio.SetFrame(4800);
        _builder.PlayFor(1);
        _builder.Audio.SetFrame(frame);
    }

    private string WithHub(string settings)
    {
        _builder.WithClip("Song", 0.6f);
        string fills = """ "fills": [ { "cue": "Music.Hub", "kind": "in", "sound": "FillIn.wav" }, { "cue": "Music.Hub", "kind": "out", "sound": "FillOut.wav" } ] """;
        string song = MusicPlayerTestsBuilder.Layer("Song", "Song.wav", more: fills);
        return _builder.WithArrangement("Hub", song, settings + ", \"cues\": [ { \"name\": \"Music.Hub\", \"bar\": 1, \"bars\": 1 } ]");
    }

    /// <summary>Plays an arrangement through its first frame and keeps the frame it begins on.</summary>
    private void Start(string music)
    {
        _first = _builder.Position + MusicExtensionTestsBuilder.Lookahead;
        _builder.Music.Play(_builder.Find(music));
        _builder.PlayFor(1);
    }

    /// <summary>Plays up to a bar of the time since the start, counted from 1 with fractions.</summary>
    private void PlayTo(double bar)
    {
        double frames = (bar - 1) * Bar;
        _builder.PlayUntil(_first + (long)frames);
    }

    private List<MusicEvent> Cues()
    {
        List<MusicEvent> cues = new List<MusicEvent>();
        IReadOnlyList<MusicEvent> all = _builder.Events;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Type == MusicEventType.CueStarted || all[i].Type == MusicEventType.CueQueued)
            {
                cues.Add(all[i]);
            }
        }

        return cues;
    }

    private List<MusicEvent> Shots()
    {
        List<MusicEvent> shots = new List<MusicEvent>();
        IReadOnlyList<MusicEvent> all = _builder.Events;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Type == MusicEventType.ShotQueued || all[i].Type == MusicEventType.ShotStarted || all[i].Type == MusicEventType.ShotEnded)
            {
                shots.Add(all[i]);
            }
        }

        return shots;
    }

    private string Describe(MusicEvent music)
    {
        return music.Type.ToString() + " " + _builder.Game.Tags.GetName(music.Name);
    }
}
