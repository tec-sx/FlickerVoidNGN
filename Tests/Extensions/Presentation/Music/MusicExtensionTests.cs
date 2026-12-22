using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Managers.Sound;
using Straylight.Extensions.Presentation.Music.Playing;
using Straylight.Extensions.Presentation.Music.Tests.Playing;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Audio;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Tests;

public sealed class MusicExtensionTests : IDisposable
{
    private const string Cues = "\"tempo\": 480, \"cues\": [ { \"name\": \"Music.Street\", \"bar\": 1, \"bars\": 1 }, { \"name\": \"Music.Street.Inn\", \"bar\": 2, \"bars\": 1 } ], \"shots\": [ { \"name\": \"Music.Shot.Key\", \"sound\": \"Sting.wav\", \"blocks\": [ 2 ] } ]";

    private readonly MusicExtensionTestsBuilder _builder = new MusicExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AGameWithoutPresentationHasNoPlayerAndReadsSceneMusicQuietly()
    {
        string scene = """{ "entities": [ { "id": "0000000000000001", "sceneMusic": { "music": "Street.slmusic" } } ] }""";
        _builder.WithScene(scene).WithoutPresentation();

        Game game = _builder.Build();
        _builder.Run();

        game.Modules.Get<MusicExtension>().Should().BeSameAs(_builder.Extension);
        _builder.Extension.Player.Should().BeNull();
        _builder.Extension.Library.Should().BeNull();
        _builder.CountWarnings().Should().Be(0);
    }

    [Fact]
    public void AGameWithoutSoundReadsTheEffectsAndDoesNothing()
    {
        _builder.WithoutSound();
        Game game = _builder.Build();

        RuleContext context = new RuleContext(Entity.None, Entity.None, game.Facts, game.EntityTags, game.Entities);
        Read(game, "{ \"type\": \"playMusic\", \"music\": \"Street.slmusic\" }").Apply(in context);
        Read(game, "{ \"type\": \"askMusic\", \"tag\": \"Music.Street.Inn\" }").Apply(in context);
        Read(game, "{ \"type\": \"releaseMusic\", \"tag\": \"Music.Street.Inn\" }").Apply(in context);
        Read(game, "{ \"type\": \"playMusicShot\", \"shot\": \"Music.Shot.Key\" }").Apply(in context);
        _builder.Run();

        _builder.Extension.Player.Should().BeNull();
        _builder.CountWarnings().Should().Be(0);
    }

    [Fact]
    public void ALayersIconAndGroupAreTheEditorsOwnSoNoneIsTold()
    {
        _builder.WithFile("Street.slmusic", "{ \"layers\": [ { \"name\": \"Bass\", \"icon\": \"guitar\", \"group\": \"Sound.Bass\" } ] }");
        _builder.Build();

        _builder.Library.Find("Street.slmusic").Should().NotBeNull();

        _builder.CountWarnings().Should().Be(0);
    }

    [Fact]
    public void AContentCheckReadsMusicNoSceneNames()
    {
        _builder.WithFile("Lost.slmusic", "{ \"nobodyReads\": 1 }");
        _builder.Build();

        long problems = ContentCheck.Run(_builder.Game);

        problems.Should().BeGreaterThan(0);
    }

    [Fact]
    public void TheEffectsPlayAskReleaseAndTriggerShots()
    {
        _builder.WithBars("Bass", 0.1f);
        _builder.WithBars("Sting", 0.5f);
        _builder.WithFile("Street.slmusic", "{ " + Cues + ", \"layers\": [ " + MusicPlayerTestsBuilder.Layer("Bass", "Bass.wav", bars: 2) + " ] }");
        _builder.Build();
        Tag inn = _builder.Game.Tags.Declare("Music.Street.Inn");

        Apply("{ \"type\": \"playMusic\", \"music\": \"Street.slmusic\" }");
        Apply("{ \"type\": \"askMusic\", \"tag\": \"Music.Street.Inn\" }");
        _builder.Run(1);
        bool asked = _builder.Music.IsAsked(inn);
        Tag cue = _builder.Music.GetCue(AudioBusType.Music);
        Apply("{ \"type\": \"playMusicShot\", \"shot\": \"Music.Shot.Key\" }");
        _builder.Run();
        bool queued = false;
        ReadOnlySpan<MusicEvent> events = _builder.Music.Events;
        for (int i = 0; i < events.Length; i++)
        {
            queued |= events[i].Type == MusicEventType.ShotQueued;
        }

        Apply("{ \"type\": \"releaseMusic\", \"tag\": \"Music.Street.Inn\" }");

        _builder.Music.GetCurrent(AudioBusType.Music)!.Path.Should().Be("Street.slmusic");
        asked.Should().BeTrue();
        cue.Should().Be(inn);
        queued.Should().BeTrue();
        _builder.Music.IsAsked(inn).Should().BeFalse();
    }

    [Fact]
    public void AnEffectWithoutWhatItNamesIsAProblemOfItsFile()
    {
        Game game = _builder.Build();

        Action playing = () => Read(game, "{ \"type\": \"playMusic\" }");
        Action asking = () => Read(game, "{ \"type\": \"askMusic\" }");
        Action shooting = () => Read(game, "{ \"type\": \"playMusicShot\" }");

        playing.Should().Throw<Exception>().WithMessage("*music*");
        asking.Should().Throw<Exception>().WithMessage("*tag*");
        shooting.Should().Throw<Exception>().WithMessage("*shot*");
    }

    [Fact]
    public void DecidesTheMusicAfterTheFrameEndAndBeforeAudio()
    {
        Game game = _builder.Build();

        _builder.Run();
        List<string> names = new List<string>();
        for (int i = 0; i < game.Frame.Profile.Count; i++)
        {
            names.Add(game.Frame.Profile.GetName(i));
        }

        names.Should().ContainInOrder("Frame end", "Music", "Audio");
    }

    [Fact]
    public void CountsItsVoicesApartFromAudiosAndLetsThemGoAsTheyEnd()
    {
        _builder.WithBars("Bass", 0.1f);
        _builder.WithFile("Street.slmusic", "{ \"tempo\": 480, \"layers\": [ " + MusicPlayerTestsBuilder.Layer("Bass", "Bass.wav") + " ] }");
        _builder.Build();

        _builder.Music.Play(_builder.FindMusic("Street.slmusic"));
        _builder.Run(0.1f);
        MusicStatistics playing = new MusicStatistics();
        _builder.Music.GetStatistics(ref playing);
        AudioStatistics heard = new AudioStatistics();
        _builder.Audio.GetStatistics(ref heard);
        _builder.Music.StopNow(AudioBusType.Music);
        _builder.Run(0.1f);
        MusicStatistics stopped = new MusicStatistics();
        _builder.Music.GetStatistics(ref stopped);

        playing.Voices.Should().Be(1);
        playing.Arrangements.Should().Be(1);
        heard.Sounds.Should().Be(0, "Audio counts only the sounds it plays");
        stopped.Voices.Should().Be(0);
        stopped.Arrangements.Should().Be(0);
        _builder.Sound.VoicesPlaying.Should().Be(0);
    }

    [Fact]
    public void UnloadingStopsEveryVoiceAtOnce()
    {
        _builder.WithBars("Bass", 0.1f);
        _builder.WithFile("Street.slmusic", "{ \"tempo\": 480, \"layers\": [ " + MusicPlayerTestsBuilder.Layer("Bass", "Bass.wav") + " ] }");
        Game game = _builder.Build();
        _builder.Music.Play(_builder.FindMusic("Street.slmusic"));
        _builder.Run(0.1f);
        int before = _builder.Sound.VoicesPlaying;

        _builder.Extension.Unload(game);
        _builder.Run(0.02f);

        before.Should().Be(1);
        _builder.Sound.VoicesPlaying.Should().Be(0);
        _builder.Music.Voices.Should().Be(0);
        _builder.Music.CountArrangements().Should().Be(0);
    }

    private void Apply(string json)
    {
        Game game = _builder.Game;
        Effect effect = Read(game, json);
        RuleContext context = new RuleContext(Entity.None, Entity.None, game.Facts, game.EntityTags, game.Entities);
        effect.Apply(in context);
    }

    private static Effect Read(Game game, string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return game.Rules.ReadEffect(document.RootElement.Clone());
    }

    [Fact]
    public void AnAreaEnteredOrLeftInAFrameThatEndsPausedIsNotMissed()
    {
        _builder.WithBars("Bass", 0.1f);
        _builder.WithFile("Street.slmusic", "{ " + Cues + ", \"layers\": [ " + MusicPlayerTestsBuilder.Layer("Bass", "Bass.wav", bars: 2) + " ] }");
        _builder.WithScene("""
            {
              "entities": [
                { "id": "00000000000000a1", "name": "Inn", "transform": { "position": [0, 1, 0] },
                  "trigger": { "kind": "Music.Street.Inn", "activatedBy": "Role.Walker", "shape": { "box": [2, 1, 2] } } },
                { "id": "00000000000000b1", "name": "Walker", "transform": { "position": [10, 0.9, 0] }, "tags": [ "Role.Walker" ],
                  "rigidBody": { "kind": "kinematic", "layer": "character", "shape": { "capsule": [0.3, 1.8] } } }
              ]
            }
            """).Build();
        Tag inn = _builder.Game.Tags.Get("Music.Street.Inn");
        Entity walker = _builder.Game.Names.Find(EntityId.Parse("00000000000000b1"));
        Apply("{ \"type\": \"playMusic\", \"music\": \"Street.slmusic\" }");
        _builder.Run(1);
        Tag street = _builder.Music.GetCue(AudioBusType.Music);

        _builder.Game.Physics.MoveKinematic(walker, new Vector3(0, 0.9f, 0), Quaternion.Identity);
        _builder.RunPausedFromTheNextStep(5);
        _builder.Run(2);
        Tag inside = _builder.Music.GetCue(AudioBusType.Music);
        _builder.Game.Physics.MoveKinematic(walker, new Vector3(10, 0.9f, 0), Quaternion.Identity);
        _builder.RunPausedFromTheNextStep(5);
        _builder.Run(2);

        inside.Should().Be(inn);
        _builder.Music.GetCue(AudioBusType.Music).Should().Be(street).And.NotBe(inn);
    }
}
