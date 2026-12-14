using System.Numerics;
using System.Text.Json.Nodes;

using Arch.Core;

using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Saves;

namespace FlickerVoid.EngineLegacy.Audio.Tests.Music;

public sealed class MusicSystemTests : IDisposable
{
    private const float Close = 0.002f;
    private const int Bar = MusicSystemTestsBuilder.BarFrames;

    private const string TwoCues = "\"tempo\": 480, \"cues\": [ { \"name\": \"Street\", \"bar\": 1, \"bars\": 2 }, { \"name\": \"Inn\", \"bar\": 3, \"bars\": 2, \"triggers\": [ \"Music.Inn\" ] } ]";

    private static readonly string Bass = MusicSystemTestsBuilder.Layer("Bass", "Bass.wav");
    private static readonly string LongBass = MusicSystemTestsBuilder.Layer("Bass", "Bass.wav", bars: 4);
    private static readonly string InnDrums = MusicSystemTestsBuilder.Layer("Drums", "Drums.wav", 3, 2, """ "fills": [ { "cue": "Inn", "kind": "In", "sound": "FillIn.wav" }, { "cue": "Inn", "kind": "Out", "sound": "FillOut.wav" } ] """);

    private readonly MusicSystemTestsBuilder _builder = new();
    private long _first;

    public MusicSystemTests()
    {
        _builder.WithClip("Bass", 0.1f);
        _builder.WithClip("Drums", 0.2f);
        _builder.WithClip("FillIn", 0.4f);
        _builder.WithClip("FillOut", 0.05f);
        _builder.WithClip("TwoBars", 0.2f, 0.3f);
    }

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void PlaysALayersClipFromTheFirstBarAndLoopsIt()
    {
        string music = _builder.WithArrangement("Street", Bass);

        Start(music);
        PlayTo(2.6);

        _builder.HeardAt(_first - 1).Should().Be(0);
        _builder.HeardAt(_first).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 2.5).Should().BeApproximately(0.1f, Close);
        _builder.Music.GetCurrent().Should().Be(music);
    }

    [Fact]
    public void ChangesToTheCueAskedForWithTheFillInOfTheLayerComingIn()
    {
        string music = _builder.WithArrangement("Street", LongBass + ", " + InnDrums, TwoCues);
        List<MusicCueEvent> cues = [];
        _builder.Game.Events.Handle((in MusicCueEvent cue) => cues.Add(cue));
        Start(music);
        PlayTo(1.5);

        _builder.Music.Ask(new Tag("Music.Inn"));
        PlayTo(3.6);

        _builder.HeardAtBar(_first, 1.9).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 2.5).Should().BeApproximately(0.5f, Close, "the drums' fill-in plays over the street's last bar");
        _builder.HeardAtBar(_first, 3.5).Should().BeApproximately(0.3f, Close);
        _builder.Music.GetCue().Should().Be("Inn");
        _builder.Music.IsLayerOn("Drums").Should().BeTrue();
        cues.Should().Equal(
            new MusicCueEvent(music, "Street", MusicCueEventKind.Started),
            new MusicCueEvent(music, "Inn", MusicCueEventKind.Queued),
            new MusicCueEvent(music, "Inn", MusicCueEventKind.Started));
    }

    [Fact]
    public void PlaysTheCuePickedByAnEditorOverTheAsksAndSaysHowManyBarsAreLeftBeforeIt()
    {
        string music = _builder.WithArrangement("Street", LongBass + ", " + InnDrums, TwoCues);
        Start(music);
        PlayTo(1.2);

        _builder.Music.PickCue("Inn");
        PlayTo(1.3);
        double before = _builder.Music.GetBarsToChange();
        PlayTo(3.6);

        before.Should().BeApproximately(1.7, 0.05, "the change waits for the bar line its fill-in can lead into");
        _builder.Music.GetCue().Should().Be("Inn");
        double.IsNaN(_builder.Music.GetBarsToChange()).Should().BeTrue("nothing is queued once the cue plays");
        _builder.Music.Ask(new Tag("Music.Other"));
        PlayTo(5.5);
        _builder.Music.GetCue().Should().Be("Inn", "an ask for nothing in the arrangement leaves the picked cue alone");

        _builder.Music.PickCue(null);
        PlayTo(7.6);

        _builder.Music.GetCue().Should().Be("Street", "with no pick, the asks choose again and none asks for the inn");
    }

    [Fact]
    public void CancelsAPickedChangeWhenThePlayingCueIsPickedAgain()
    {
        string music = _builder.WithArrangement("Street", LongBass + ", " + InnDrums, TwoCues);
        Start(music);
        PlayTo(1.1);

        _builder.Music.PickCue("Inn");
        PlayTo(1.2);
        string? queued = _builder.Music.GetQueuedCue();
        _builder.Music.PickCue("Street");
        PlayTo(3.6);

        queued.Should().Be("Inn");
        _builder.Music.GetQueuedCue().Should().BeNull();
        _builder.Music.GetCue().Should().Be("Street");
    }

    [Fact]
    public void LeavesTheCueWithTheFillOutOfTheLayerGoingOutWhenTheAskIsReleased()
    {
        string music = _builder.WithArrangement("Street", LongBass + ", " + InnDrums, TwoCues);
        _builder.Music.Ask(new Tag("Music.Inn"));
        Start(music);
        PlayTo(1.5);

        _builder.Music.Release(new Tag("Music.Inn"));
        PlayTo(3);

        _builder.HeardAtBar(_first, 1.4).Should().BeApproximately(0.3f, Close);
        _builder.HeardAtBar(_first, 2.5).Should().BeApproximately(0.15f, Close, "the fill-out plays over the street's first bar");
        _builder.Music.GetCue().Should().Be("Street");
    }

    [Fact]
    public void AsksForACueWithATagBelowItsTrigger()
    {
        string music = _builder.WithArrangement("Street", LongBass, TwoCues);
        Start(music);
        PlayTo(1.5);

        _builder.Music.Ask(new Tag("Music.Inn.Bar"));
        PlayTo(3);

        _builder.Music.GetCue().Should().Be("Inn");
    }

    [Fact]
    public void PlaysTheCueAskedForMostRecentlyAndTheOneBeforeOnceItIsReleased()
    {
        string cues = "\"tempo\": 480, \"cues\": [ { \"name\": \"Street\", \"bar\": 1, \"bars\": 1 }, { \"name\": \"Inn\", \"bar\": 2, \"bars\": 1, \"triggers\": [ \"Music.Inn\" ] }, { \"name\": \"Cellar\", \"bar\": 3, \"bars\": 1, \"triggers\": [ \"Music.Cellar\" ] } ]";
        string music = _builder.WithArrangement("Street", MusicSystemTestsBuilder.Layer("Bass", "Bass.wav", bars: 3), cues);
        Start(music);

        _builder.Music.Ask(new Tag("Music.Inn"));
        PlayTo(3);
        string? first = _builder.Music.GetCue();
        _builder.Music.Ask(new Tag("Music.Cellar"));
        PlayTo(5);
        string? second = _builder.Music.GetCue();
        _builder.Music.Release(new Tag("Music.Cellar"));
        PlayTo(7);
        string? third = _builder.Music.GetCue();
        _builder.Music.Release(new Tag("Music.Inn"));
        PlayTo(9);

        new[] { first, second, third, _builder.Music.GetCue() }.Should().Equal("Inn", "Cellar", "Inn", "Street");
    }

    [Fact]
    public void KeepsALayerWithATriggerOutUntilATagBelowItIsAsked()
    {
        string drums = MusicSystemTestsBuilder.Layer("Drums", "Drums.wav", more: """ "triggers": [ "Music.Drums" ] """);
        string music = _builder.WithArrangement("Street", Bass + ", " + drums);
        Start(music);
        PlayTo(1.5);

        _builder.Music.Ask(new Tag("Music.Other"));
        PlayTo(2.5);
        bool before = _builder.Music.IsLayerOn("Drums");
        _builder.Music.Ask(new Tag("Music.Drums.Inn"));
        PlayTo(4);

        before.Should().BeFalse();
        _builder.Music.IsLayerOn("Drums").Should().BeTrue();
        _builder.HeardAtBar(_first, 3.5).Should().BeApproximately(0.3f, Close, "the bass plus the drums");
    }

    [Fact]
    public void PlaysALayerWhileItsConditionsHold()
    {
        string pad = MusicSystemTestsBuilder.Layer("Pad", "Drums.wav", more: """ "when": { "conditions": [ { "$type": "fact", "fact": "Time.Dusk" } ] } """);
        string music = _builder.WithArrangement("Street", Bass + ", " + pad);
        Start(music);
        PlayTo(1.5);

        _builder.Game.Facts.SetFact(new Tag("Time.Dusk"), 1);
        PlayTo(3);

        _builder.HeardAtBar(_first, 1.5).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 2.5).Should().BeApproximately(0.3f, Close);
    }

    [Fact]
    public void PlaysTheCueAMusicAreaAsksForWhileSomeoneStandsInIt()
    {
        string music = _builder.WithArrangement("Street", LongBass + ", " + InnDrums, TwoCues);
        _builder.Spawn("""{ "name": "Inn Room Music", "components": { "transform": {}, "triggerArea": { "size": [4, 4, 4] }, "musicArea": { "asks": [ "Music.Inn" ] } } }""");
        Entity fox = _builder.Spawn("""{ "name": "Fox", "components": { "transform": { "position": [10, 0, 0] }, "triggerActivator": {} } }""");
        Start(music);
        PlayTo(1.2);

        Move(fox, 0);
        PlayTo(3.5);
        string? inside = _builder.Music.GetCue();
        Move(fox, 10);
        PlayTo(5.5);

        inside.Should().Be("Inn");
        _builder.Music.GetCue().Should().Be("Street");
    }

    [Fact]
    public void TakesTheArrangementsPlaceOnItsNextBar()
    {
        string street = _builder.WithArrangement("Street", Bass);
        string cellar = _builder.WithArrangement("Cellar", MusicSystemTestsBuilder.Layer("Lead", "TwoBars.wav", bars: 2));
        Start(street);
        PlayTo(1.5);

        _builder.Music.Play(cellar);
        _builder.PlayFor(Bar * 2);

        _builder.HeardAtBar(_first, 1.9).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 2.5).Should().BeApproximately(0.2f, Close);
        _builder.HeardAtBar(_first, 3.5).Should().BeApproximately(0.3f, Close);
        _builder.Music.GetCurrent().Should().Be(cellar);
    }

    [Fact]
    public void HoldsTheArrangementBelowAPushedOneAndContinuesItWhereItStopped()
    {
        string street = _builder.WithArrangement("Street", MusicSystemTestsBuilder.Layer("Lead", "TwoBars.wav", bars: 2));
        string hub = WithHub("\"tempo\": 480");
        Start(street);
        PlayTo(2.5);

        _builder.Music.Push(hub);
        _builder.PlayFor(Bar * 3);
        string? onTop = _builder.Music.GetCurrent();
        _builder.Music.Pop();
        _builder.PlayFor(Bar * 4);

        onTop.Should().Be(hub);
        _builder.HeardAtBar(_first, 3.5).Should().BeApproximately(0.6f, Close, "the fill-in plays over the street's third bar");
        _builder.HeardAtBar(_first, 4.5).Should().BeApproximately(0.6f, Close, "the song plays alone");
        _builder.HeardAtBar(_first, 5.5).Should().BeApproximately(0.6f, Close);
        _builder.HeardAtBar(_first, 6.5).Should().BeApproximately(0.35f, Close, "the street continues with its second bar under the fill-out");
        _builder.HeardAtBar(_first, 7.5).Should().BeApproximately(0.2f, Close);
        _builder.Music.GetCurrent().Should().Be(street);
    }

    [Fact]
    public void KeepsTheTempoOfTheArrangementBelowForAPushedOneThatAsksForIt()
    {
        string street = _builder.WithArrangement("Street", MusicSystemTestsBuilder.Layer("Lead", "TwoBars.wav", bars: 2));
        string hub = WithHub("\"tempo\": 120, \"tempoFromBelow\": true");
        Start(street);
        PlayTo(2.5);

        _builder.Music.Push(hub);
        _builder.PlayFor(Bar * 3);
        _builder.Music.Pop();
        _builder.PlayFor(Bar * 4);

        _builder.HeardAtBar(_first, 4.5).Should().BeApproximately(0.6f, Close, "the song plays on the street's grid");
        _builder.HeardAtBar(_first, 6.5).Should().BeApproximately(0.35f, Close);
    }

    [Fact]
    public void DescribesTheStackFromTheTopDownWithWhatHoldsBelow()
    {
        string street = _builder.WithArrangement("Street", MusicSystemTestsBuilder.Layer("Lead", "TwoBars.wav", bars: 2));
        string hub = _builder.WithArrangement("Hub", MusicSystemTestsBuilder.Layer("Song", "TwoBars.wav", bars: 2));
        Start(street);
        PlayTo(2.5);
        _builder.Music.Push(hub);
        _builder.PlayFor(Bar * 3);

        IReadOnlyList<MusicStackEntry> stack = _builder.Music.GetStack(AudioBusType.Music);

        stack.Select(entry => entry.Arrangement).Should().Equal(hub, street);
        stack.Select(entry => entry.IsHeld).Should().Equal(false, true);
        stack[1].Bar.Should().BeApproximately(1, 0.01, "it was held as it went round to its first bar");
        stack[1].Layers.Should().Be(1, "the street's lead sounded when it was held");
    }

    [Fact]
    public void StopsOnTheNextBar()
    {
        string music = _builder.WithArrangement("Street", Bass);
        Start(music);
        PlayTo(1.5);

        _builder.Music.Stop();
        _builder.PlayFor(Bar * 2);

        _builder.HeardAtBar(_first, 1.99).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 2.5).Should().Be(0);
        _builder.Music.GetCurrent().Should().BeNull();
    }

    [Fact]
    public void StartsAnArrangementAsFarAheadAsItsLookaheadSays()
    {
        string music = _builder.WithArrangement("Ambience", Bass, "\"tempo\": 0, \"bus\": \"Ambience\"");
        _builder.Music.Lookahead = 9600;

        _builder.Music.Play(music);
        _builder.PlayFor(20000);

        _builder.HeardAt(9000).Should().Be(0);
        _builder.HeardAt(12000).Should().BeGreaterThan(0);
    }

    [Fact]
    public void FadesTheLayersOfAnArrangementWithoutATempoInAtOnce()
    {
        string music = _builder.WithArrangement("Ambience", MusicSystemTestsBuilder.Layer("Bed", "Bass.wav", more: "\"fadeIn\": 0.5"), "\"tempo\": 0, \"bus\": \"Ambience\"");

        _builder.Music.Play(music);
        _builder.PlayFor(40000);

        long start = MusicSystem.LookaheadFrames;
        _builder.HeardAt(start + 12000).Should().BeApproximately(0.05f, 0.005f);
        _builder.HeardAt(start + 30000).Should().BeApproximately(0.1f, Close);
        _builder.Music.GetCurrent(AudioBusType.Ambience).Should().Be(music);
    }

    [Fact]
    public void ThrowsAScatterLayersSoundsAroundTheListener()
    {
        _builder.Audio.SpawnListener();
        string bark = _builder.Audio.WithSound("Bark", "\"bus\": \"Ambience\", \"maxDistance\": 100", 0.5f);
        string music = _builder.WithArrangement("Ambience", $$"""{ "name": "Dogs", "scatters": true, "scatterSounds": [ "{{bark}}" ], "scatterSeed": 3, "everyMin": 0.5, "everyMax": 0.5, "nearDistance": 2, "farDistance": 4, "clips": [ { "bar": 1, "bars": 24 } ] }""", "\"tempo\": 0, \"bus\": \"Ambience\"");

        _builder.Music.Play(music);
        _builder.PlayFor(48000);

        _builder.HeardAt(12000).Should().Be(0);
        MathF.Abs(_builder.HeardAt(40000)).Should().BeGreaterThan(0);
    }

    [Theory]
    [InlineData(12, false)]
    [InlineData(20, true)]
    [InlineData(1, true)]
    public void ThrowsAScatterLayersSoundsOnlyInTheHoursOfItsRegionsWithoutATempo(double hour, bool heard)
    {
        _builder.Audio.SpawnListener();
        _builder.Game.Clock.Set(0, hour);
        string bark = _builder.Audio.WithSound("Bark", "\"bus\": \"Ambience\", \"maxDistance\": 100", 0.5f);
        string music = _builder.WithArrangement("Ambience", $$"""{ "name": "Dogs", "scatters": true, "scatterSounds": [ "{{bark}}" ], "everyMin": 0.5, "everyMax": 0.5, "clips": [ { "bar": 19, "bars": 4 }, { "bar": 24, "bars": 3 } ] }""", "\"tempo\": 0, \"bus\": \"Ambience\"");

        _builder.Music.Play(music);
        _builder.PlayFor(48000);

        bool sounded = _builder.HeardAt(40000) != 0;
        sounded.Should().Be(heard, "the regions run 18:00 to 22:00 and 23:00 past midnight to 02:00");
    }

    [Fact]
    public void ThrowsAScatterLayersSoundsOnlyInTheBarsOfItsRegions()
    {
        _builder.Audio.SpawnListener();
        string bark = _builder.Audio.WithSound("Bark", "\"bus\": \"Ambience\", \"maxDistance\": 100", 0.05f);
        string layers = $$"""{ "name": "Dogs", "scatters": true, "scatterSounds": [ "{{bark}}" ], "everyMin": 0.05, "everyMax": 0.05, "clips": [ { "bar": 4, "bars": 1 } ] }""";
        string music = _builder.WithArrangement("Street", layers);

        _builder.Music.Play(music);
        _builder.PlayFor(120000);

        long start = MusicSystem.LookaheadFrames;
        long bar = 24000;
        _builder.HeardAt(start + (bar * 2) + 6000).Should().Be(0, "bars 1 to 3 lie before the region");
        MathF.Abs(_builder.HeardAt(start + (bar * 3) + 12000)).Should().BeGreaterThan(0);
    }

    [Fact]
    public void NeverPlaysTheSoundOfAScatterLayersRegion()
    {
        _builder.WithClip("Bass", 0.5f);
        string music = _builder.WithArrangement("Street", """{ "name": "Dogs", "scatters": true, "clips": [ { "sound": "Bass.wav", "bar": 1, "bars": 4 } ] }""");

        _builder.Music.Play(music);
        _builder.PlayFor(48000);

        _builder.HeardAt(MusicSystem.LookaheadFrames + 12000).Should().Be(0);
    }

    [Fact]
    public void KeepsAScatterLayerQuietWhileItsScatterIsOff()
    {
        _builder.Audio.SpawnListener();
        string bark = _builder.Audio.WithSound("Bark", "\"bus\": \"Ambience\", \"maxDistance\": 100", 0.5f);
        string music = _builder.WithArrangement("Ambience", $$"""{ "name": "Dogs", "scatters": false, "scatterSounds": [ "{{bark}}" ], "everyMin": 0.5, "everyMax": 0.5 }""", "\"tempo\": 0, \"bus\": \"Ambience\"");

        _builder.Music.Play(music);
        _builder.PlayFor(48000);

        _builder.HeardAt(40000).Should().Be(0);
    }

    [Fact]
    public void PlaysAShotOnItsNextBlock()
    {
        _builder.WithClip("Sting", 0.5f);
        string music = _builder.WithArrangement("Street", Bass, "\"tempo\": 480, \"shots\": [ { \"name\": \"Key\", \"sound\": \"Sting.wav\", \"blocks\": [ { \"bar\": 1.25 } ] } ]");
        List<MusicShotEvent> shots = [];
        _builder.Game.Events.Handle((in MusicShotEvent shot) => shots.Add(shot));
        Start(music);
        PlayTo(1.1);

        _builder.Music.PlayShot("Key");
        PlayTo(2.5);

        _builder.HeardAtBar(_first, 1.24).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 1.26).Should().BeApproximately(0.6f, Close);
        shots.Select(shot => shot.Kind).Should().Equal(MusicShotEventKind.Queued, MusicShotEventKind.Started, MusicShotEventKind.Ended);
    }

    [Fact]
    public void FiresAShotWhenATagItCarriesIsAsked()
    {
        _builder.WithClip("Sting", 0.5f);
        string music = _builder.WithArrangement("Street", Bass, "\"tempo\": 480, \"shots\": [ { \"name\": \"Key\", \"sound\": \"Sting.wav\", \"blocks\": [ { \"bar\": 1 } ], \"triggers\": [ \"Music.Key\" ] } ]");
        Start(music);
        PlayTo(1.1);

        _builder.Music.Ask(new Tag("Music.Key"));
        PlayTo(2.5);

        _builder.HeardAtBar(_first, 1.9).Should().BeApproximately(0.1f, Close);
        _builder.HeardAtBar(_first, 2.1).Should().BeApproximately(0.6f, Close);
    }

    [Fact]
    public void PlaysAShotOnTheHoursWhenTheClockReachesItsBlock()
    {
        _builder.Game.Clock.Set(0, 17.5);
        _builder.WithClip("Sting", 0.5f);
        string music = _builder.WithArrangement("Ambience", Bass, "\"tempo\": 0, \"bus\": \"Ambience\", \"shots\": [ { \"name\": \"Bell\", \"sound\": \"Sting.wav\", \"blocks\": [ { \"bar\": 19 } ] } ]");
        List<MusicShotEvent> shots = [];
        _builder.Game.Events.Handle((in MusicShotEvent shot) => shots.Add(shot));
        _builder.Music.Play(music);
        _builder.PlayFor(4800);

        _builder.Music.PlayShot("Bell");
        _builder.PlayFor(4800);
        shots.Select(shot => shot.Kind).Should().Equal(MusicShotEventKind.Queued);

        _builder.Game.Clock.Set(0, 18.1);
        _builder.PlayFor(4800);

        shots.Select(shot => shot.Kind).Should().StartWith([MusicShotEventKind.Queued, MusicShotEventKind.Started]);
    }

    [Fact]
    public void MetersAShotLayersLevel()
    {
        _builder.WithClip("Sting", 0.5f);
        string music = _builder.WithArrangement("Street", Bass, "\"tempo\": 480, \"shots\": [ { \"name\": \"Key\", \"sound\": \"Sting.wav\", \"blocks\": [ { \"bar\": 1.25 } ] } ]");
        Start(music);
        PlayTo(1.1);
        _builder.Music.PlayShot("Key");

        PlayTo(1.4);

        _builder.Music.TakeShotLevel("Key").Should().BeApproximately(0.5f, Close);
        _builder.Music.TakeShotLevel("Missing").Should().Be(0);
    }

    [Fact]
    public void SendsTheBeatsItReaches()
    {
        string music = _builder.WithArrangement("Street", LongBass);
        List<MusicBeatEvent> beats = [];
        _builder.Game.Events.Handle((in MusicBeatEvent beat) => beats.Add(beat));
        Start(music);

        PlayTo(2.1);
        _builder.PlayFor(1000);

        beats.Should().StartWith([new MusicBeatEvent(music, 1, 1), new MusicBeatEvent(music, 1, 2), new MusicBeatEvent(music, 1, 3), new MusicBeatEvent(music, 1, 4), new MusicBeatEvent(music, 2, 1)]);
        _builder.Music.GetPosition().Bar.Should().Be(2);
    }

    [Fact]
    public void SendsAMarkerEachPassOfTheCueItIsIn()
    {
        string music = _builder.WithArrangement("Street", MusicSystemTestsBuilder.Layer("Bass", "Bass.wav", bars: 2), "\"tempo\": 480, \"markers\": [ { \"name\": \"Snare\", \"bar\": 2.5 } ]");
        List<MusicMarkerEvent> markers = [];
        _builder.Game.Events.Handle((in MusicMarkerEvent marker) => markers.Add(marker));
        Start(music);

        PlayTo(5.6);

        markers.Should().Equal(new MusicMarkerEvent(music, "Snare", 2), new MusicMarkerEvent(music, "Snare", 2));
    }

    [Fact]
    public void ContinuesASavedArrangementFromTheBarItHadReached()
    {
        string music = _builder.WithArrangement("Street", MusicSystemTestsBuilder.Layer("Lead", "TwoBars.wav", bars: 2));
        Start(music);
        PlayTo(2.5);
        GlobalSaveState saved = _builder.Game.SaveStates.Globals.Single(state => state.Key == "music");
        JsonNode? node = saved.Write();
        _builder.Music.Stop();
        _builder.PlayFor(Bar * 2);

        saved.Read(node);
        long restored = _builder.Position + MusicSystem.LookaheadFrames;
        _builder.PlayFor(Bar * 2);

        _builder.Music.GetCurrent().Should().Be(music);
        _builder.HeardAt(restored + 12000).Should().BeApproximately(0.3f, Close, "it had played one whole bar, so it continues with its second");
        _builder.HeardAt(restored + 36000).Should().BeApproximately(0.2f, Close);
    }

    [Fact]
    public void SavesTheAsksOfScripts()
    {
        string music = _builder.WithArrangement("Street", LongBass, TwoCues);
        _builder.Music.Ask(new Tag("Music.Inn"));
        Start(music);
        PlayTo(1.5);
        GlobalSaveState saved = _builder.Game.SaveStates.Globals.Single(state => state.Key == "music");
        JsonNode? node = saved.Write();
        _builder.Music.Release(new Tag("Music.Inn"));
        _builder.Music.StopNow();

        saved.Read(node);
        _builder.PlayFor(Bar);

        _builder.Music.GetCue().Should().Be("Inn");
    }

    [Fact]
    public void PlaysASceneMusicsArrangementsWhenItsEntityIsSpawned()
    {
        string music = _builder.WithArrangement("Street", Bass);
        string ambience = _builder.WithArrangement("StreetAmbience", MusicSystemTestsBuilder.Layer("Bed", "Drums.wav"), "\"tempo\": 0, \"bus\": \"Ambience\"");

        _builder.Spawn($$"""{ "name": "Street Music", "components": { "sceneMusic": { "music": "{{music}}", "ambience": "{{ambience}}" } } }""");
        _builder.PlayFor(4800);

        _builder.Music.GetCurrent().Should().Be(music);
        _builder.Music.GetCurrent(AudioBusType.Ambience).Should().Be(ambience);
        _builder.HeardAt(4000).Should().BeApproximately(0.3f, Close);
    }

    [Fact]
    public void StretchesALayersFilesFromItsOwnTempoToTheArrangementsWithoutChangingTheirLength()
    {
        _builder.WithClip("Slow", 0.2f, 0.4f);
        string music = _builder.WithArrangement("Street", MusicSystemTestsBuilder.Layer("Slow", "Slow.wav", more: "\"tempo\": 240"));

        Start(music);
        PlayTo(3);

        _builder.HeardAtBar(_first, 1.25).Should().BeApproximately(0.2f, Close);
        _builder.HeardAtBar(_first, 1.75).Should().BeApproximately(0.4f, Close);
        _builder.HeardAtBar(_first, 2.25).Should().BeApproximately(0.2f, Close);
        _builder.HeardAtBar(_first, 2.75).Should().BeApproximately(0.4f, Close);
    }

    [Fact]
    public void SeeksToABarAndPlaysTheClipFromItsPlaceThere()
    {
        string music = _builder.WithArrangement("Street", MusicSystemTestsBuilder.Layer("Lead", "TwoBars.wav", bars: 2));
        Start(music);
        PlayTo(1.5);

        _builder.Music.Seek(2);
        _builder.PlayFor(Bar / 2);

        _builder.Music.GetPosition().Bar.Should().Be(2);
        _builder.HeardAt(_builder.Position - 1).Should().BeApproximately(0.3f, Close);
    }

    [Fact]
    public void MutesAndSolosLayersWithoutTakingThemOut()
    {
        string music = _builder.WithArrangement("Street", Bass + ", " + MusicSystemTestsBuilder.Layer("Drums", "Drums.wav"));
        Start(music);
        PlayTo(1.5);
        _builder.HeardAtBar(_first, 1.4).Should().BeApproximately(0.3f, Close);

        _builder.Music.SetLayerMuted("Drums", true);
        PlayTo(2.5);
        _builder.HeardAtBar(_first, 2.4).Should().BeApproximately(0.1f, Close);
        _builder.Music.IsLayerOn("Drums").Should().BeTrue();

        _builder.Music.SetLayerMuted("Drums", false);
        _builder.Music.SetLayerSoloed("Drums", true);
        PlayTo(3.5);
        _builder.HeardAtBar(_first, 3.4).Should().BeApproximately(0.2f, Close);
    }

    [Fact]
    public void ScalesALayersGainAndMetersItsLevel()
    {
        string music = _builder.WithArrangement("Street", Bass);
        Start(music);
        _builder.Music.SetLayerGain("Bass", 0.5f);
        PlayTo(1.5);
        _builder.Music.TakeLayerLevel("Bass");
        PlayTo(2.5);

        float level = _builder.Music.TakeLayerLevel("Bass");

        level.Should().BeApproximately(0.05f, Close);
        _builder.Music.TakeLayerLevel("Missing").Should().Be(0);
    }

    [Fact]
    public void PlaysALayerOnItsOwnBus()
    {
        string music = _builder.WithArrangement("Street", MusicSystemTestsBuilder.Layer("Bass", "Bass.wav", more: "\"bus\": \"Ambience\""));
        Start(music);
        PlayTo(1.5);
        _builder.Audio.Audio.Mixer.TakeBusPeak(AudioBusType.Ambience);
        _builder.Audio.Audio.Mixer.TakeBusPeak(AudioBusType.Music);

        PlayTo(2.5);

        _builder.Audio.Audio.Mixer.TakeBusPeak(AudioBusType.Ambience).Should().BeGreaterThan(0.05f);
        _builder.Audio.Audio.Mixer.TakeBusPeak(AudioBusType.Music).Should().Be(0);
    }

    [Fact]
    public void StopsNowWithoutWaitingForTheNextBar()
    {
        string music = _builder.WithArrangement("Street", Bass);
        Start(music);
        PlayTo(1.5);

        _builder.Music.StopNow();
        _builder.PlayFor(Bar / 4);

        _builder.Music.GetCurrent().Should().BeNull();
        _builder.HeardAt(_builder.Position - 1).Should().Be(0);
    }

    [Fact]
    public void PreviewsAnArrangementHeldInMemoryFromABar()
    {
        MusicClip clip = new() { Sound = "TwoBars.wav", Bar = 1, Bars = 2 };
        MusicArrangement arrangement = new() { Tempo = 480, Layers = [new MusicLayer { Name = "Lead", Clips = [clip] }] };

        _builder.Music.Preview("Held", arrangement, 2);
        _builder.PlayFor(Bar / 2);

        _builder.Music.GetCurrent().Should().Be("Held");
        _builder.HeardAt(_builder.Position - 1).Should().BeApproximately(0.3f, Close);
    }

    private string WithHub(string settings)
    {
        _builder.WithClip("Song", 0.6f);
        string fills = """ "fills": [ { "cue": "Hub", "kind": "In", "sound": "FillIn.wav" }, { "cue": "Hub", "kind": "Out", "sound": "FillOut.wav" } ] """;
        string song = MusicSystemTestsBuilder.Layer("Song", "Song.wav", more: fills);
        return _builder.WithArrangement("Hub", song, settings + ", \"cues\": [ { \"name\": \"Hub\", \"bar\": 1, \"bars\": 1 } ]");
    }

    /// <summary>Plays an arrangement through its first frame and keeps the frame it begins on.</summary>
    private void Start(string music)
    {
        _first = _builder.Position + MusicSystem.LookaheadFrames;
        _builder.Music.Play(music);
        _builder.PlayFor(1);
    }

    /// <summary>Plays up to a bar of the time since the start, counted from 1 with fractions.</summary>
    private void PlayTo(double bar)
    {
        double frames = (bar - 1) * Bar;
        _builder.PlayUntil(_first + (long)frames);
    }

    private void Move(Entity entity, float x)
    {
        Transform transform = _builder.Game.World.Get<Transform>(entity);
        transform.Position = new Vector3(x, 0, 0);
        _builder.Game.World.Set(entity, transform);
    }
}
