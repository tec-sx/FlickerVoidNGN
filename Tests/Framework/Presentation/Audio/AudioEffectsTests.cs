using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Audio.Tests;

public sealed class AudioEffectsTests : IDisposable
{
    private const float Close = 0.002f;

    private readonly AudioManagerTestsBuilder _builder = new AudioManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void PlaySoundPlaysASoundOnItsTarget()
    {
        string knock = _builder.WithSound("Knock", "", 0.5f);
        _builder.Build();
        Entity door = _builder.AddEntity(new Vector3(3, 0, 0));

        Apply("{ \"type\": \"playSound\", \"sound\": \"" + knock + "\" }", Entity.None, door);

        (float left, float right) = _builder.Hear();
        right.Should().BeGreaterThan(left * 2);
    }

    [Fact]
    public void PlaySoundPlaysASoundOnTheInstigatorWhenAskedAndAsItIsWithoutOne()
    {
        string knock = _builder.WithSound("Knock", "", 0.5f);
        _builder.Build();
        Entity walker = _builder.AddEntity(new Vector3(-3, 0, 0));

        Apply("{ \"type\": \"playSound\", \"sound\": \"" + knock + "\", \"on\": \"instigator\" }", walker, Entity.None);
        (float left, float right) = _builder.Hear();
        _builder.Run(1.1f);
        Apply("{ \"type\": \"playSound\", \"sound\": \"" + knock + "\" }", Entity.None, Entity.None);
        (float flatLeft, float flatRight) = _builder.Hear();

        left.Should().BeGreaterThan(right * 2);
        flatLeft.Should().BeApproximately(0.5f, Close);
        flatRight.Should().BeApproximately(0.5f, Close);
    }

    [Fact]
    public void TheMusicEffectsPlayAskReleaseAndTriggerShots()
    {
        _builder.WithBars("Bass", 0.1f);
        _builder.WithBars("Sting", 0.5f);
        string cues = "\"tempo\": 480, \"cues\": [ { \"name\": \"Music.Street\", \"bar\": 1, \"bars\": 1 }, { \"name\": \"Music.Street.Inn\", \"bar\": 2, \"bars\": 1 } ], \"shots\": [ { \"name\": \"Music.Shot.Key\", \"sound\": \"Sting.wav\", \"blocks\": [ 2 ] } ]";
        _builder.WithFile("Street.slmusic", "{ " + cues + ", \"layers\": [ " + MusicPlayerTestsBuilder.Layer("Bass", "Bass.wav", bars: 2) + " ] }");
        _builder.Build();
        Tag inn = _builder.Game.Tags.Declare("Music.Street.Inn");

        Apply("{ \"type\": \"playMusic\", \"music\": \"Street.slmusic\" }", Entity.None, Entity.None);
        Apply("{ \"type\": \"askMusic\", \"tag\": \"Music.Street.Inn\" }", Entity.None, Entity.None);
        _builder.Run(1);
        bool asked = _builder.Music.IsAsked(inn);
        Tag cue = _builder.Music.GetCue(AudioBusType.Music);
        Apply("{ \"type\": \"playMusicShot\", \"shot\": \"Music.Shot.Key\" }", Entity.None, Entity.None);
        _builder.Run();
        bool queued = false;
        ReadOnlySpan<Music.MusicEvent> events = _builder.Music.Events;
        for (int i = 0; i < events.Length; i++)
        {
            queued |= events[i].Type == Music.MusicEventType.ShotQueued;
        }

        Apply("{ \"type\": \"releaseMusic\", \"tag\": \"Music.Street.Inn\" }", Entity.None, Entity.None);

        _builder.Music.GetCurrent(AudioBusType.Music)!.Path.Should().Be("Street.slmusic");
        asked.Should().BeTrue();
        cue.Should().Be(inn);
        queued.Should().BeTrue();
        _builder.Music.IsAsked(inn).Should().BeFalse();
    }

    [Fact]
    public void AGameWithoutSoundReadsTheEffectsAndDoesNothing()
    {
        _builder.WithoutSound();
        Game game = _builder.Build();

        Effect effect = Read(game, "{ \"type\": \"playSound\", \"sound\": \"Sounds/Knock.slsound\" }");
        RuleContext context = new RuleContext(Entity.None, Entity.None, game.Facts, game.EntityTags, game.Entities);
        effect.Apply(in context);
        Read(game, "{ \"type\": \"askMusic\", \"tag\": \"Music.Street.Inn\" }").Apply(in context);

        game.Audio.Should().BeNull();
        _builder.CountWarnings().Should().Be(0);
    }

    [Fact]
    public void AnEffectWithoutWhatItPlaysIsAProblemOfItsFile()
    {
        Game game = _builder.Build();

        Action reading = () => Read(game, "{ \"type\": \"playSound\" }");

        reading.Should().Throw<Exception>().WithMessage("*sound*");
    }

    private void Apply(string json, Entity instigator, Entity target)
    {
        Game game = _builder.Game;
        Effect effect = Read(game, json);
        RuleContext context = new RuleContext(instigator, target, game.Facts, game.EntityTags, game.Entities);
        effect.Apply(in context);
    }

    private static Effect Read(Game game, string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return game.Rules.ReadEffect(document.RootElement.Clone());
    }
}
