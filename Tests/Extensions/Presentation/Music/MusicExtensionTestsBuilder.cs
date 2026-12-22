using System;
using System.Collections.Generic;
using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Sound;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Presentation.Music.Arrangement;
using Straylight.Extensions.Presentation.Music.Playing;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Audio;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Tests;

/// <summary>
/// A playing game with sound and no device that lists the Music extension, heard by pulling the mixer as a device would: each
/// frame lasts a hundredth of a second and is followed by its 480 frames of sound, whose left samples are kept. Sounds are written
/// as files in memory, one value held throughout. Disposing it fails the test on any error logged.
/// </summary>
public sealed class MusicExtensionTestsBuilder : IDisposable
{
    public const int FrameSamples = 480;

    public const float FrameSeconds = 0.01f;

    /// <summary>The frames ahead anything is scheduled in these tests, buffer included: short, so what is asked is heard soon.</summary>
    public const int Lookahead = 1024;

    /// <summary>A bar at 480 beats a minute.</summary>
    public const int BarFrames = 24000;

    public const string Tags = """
        { "tags": [ "Role.Walker", "Time.Dusk", "Area.Other", "Music.Street.Inn" ] }
        """;

    private readonly List<float> _heard = new List<float>();
    private int _frameSamples = FrameSamples;
    private bool _ownLookahead;
    private string? _scene;
    private bool _presentation = true;
    private bool _sound = true;
    private bool _playing = true;
    private Game? _game;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; } = new MemoryFileSource("saves");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public MusicExtension Extension { get; } = new MusicExtension();

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public MusicPlayer Music
    {
        get
        {
            return Extension.Player!;
        }
    }

    public MusicLibrary Library
    {
        get
        {
            return Extension.Library!;
        }
    }

    public AudioManager Audio
    {
        get
        {
            return _game!.Audio!;
        }
    }

    public SoundManager Sound
    {
        get
        {
            return _game!.Engine.Sound!;
        }
    }

    /// <summary>The mixer frames played so far.</summary>
    public long Position
    {
        get
        {
            return _heard.Count;
        }
    }

    /// <summary>
    /// Writes a sound whose clips are mono files at 48 kHz, each holding one of the values for a second, with any more settings as
    /// JSON members (<c>"loops": true</c>), and returns its path.
    /// </summary>
    public string WithSound(string name, string settings, params float[] values)
    {
        string list = "";
        for (int i = 0; i < values.Length; i++)
        {
            string file = "Sounds/" + name + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".wav";
            Files.Add(file, WavFile.Constant(AudioFormat.SampleRate, values[i]));
            if (i > 0)
            {
                list += ", ";
            }

            list += "\"" + file + "\"";
        }

        string more = "";
        if (settings.Length > 0)
        {
            more = ", " + settings;
        }

        string path = "Sounds/" + name + SoundDefinition.Extension;
        Files.Add(path, "{ \"clips\": [ " + list + " ]" + more + " }");
        return path;
    }

    /// <summary>Writes a mono file at 48 kHz holding each value for a bar of <see cref="BarFrames"/> and returns its path.</summary>
    public string WithBars(string name, params float[] bars)
    {
        float[] samples = new float[bars.Length * BarFrames];
        for (int bar = 0; bar < bars.Length; bar++)
        {
            Array.Fill(samples, bars[bar], bar * BarFrames, BarFrames);
        }

        string path = name + ".wav";
        Files.Add(path, WavFile.Pcm16(1, AudioFormat.SampleRate, samples));
        return path;
    }

    public MusicExtensionTestsBuilder WithFile(string path, string text)
    {
        Files.Add(path, text);
        return this;
    }

    public MusicExtensionTestsBuilder WithScene(string json)
    {
        Files.Add("Start.slscene", json);
        _scene = "Start.slscene";
        return this;
    }

    /// <summary>A game made without presentation, as gameplay tests make it: no Audio, so no music.</summary>
    public MusicExtensionTestsBuilder WithoutPresentation()
    {
        _presentation = false;
        return this;
    }

    /// <summary>A game whose Engine has no Sound Manager.</summary>
    public MusicExtensionTestsBuilder WithoutSound()
    {
        _sound = false;
        return this;
    }

    /// <summary>The lookahead a game has, in place of the tests' short one.</summary>
    public MusicExtensionTestsBuilder WithTheGamesLookahead()
    {
        _ownLookahead = true;
        return this;
    }

    /// <summary>How long the frames from now on last, in samples: 1,600 at 30 frames a second.</summary>
    public void SetFrame(int samples)
    {
        _frameSamples = samples;
    }

    public MusicExtensionTestsBuilder Editing()
    {
        _playing = false;
        return this;
    }

    public Game Build()
    {
        Files.Add("Tags.sltags", Tags);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        if (_sound)
        {
            SoundOptions sound = new SoundOptions();
            sound.HeadRelated = false;
            sound.LimiterReadsAhead = false;
            options.Engine.Sound = sound;
        }

        options.Presentation = _presentation;
        options.TagsFile = "Tags.sltags";
        options.Saves = SavesFolder;
        options.Seed = 3;
        options.Modules = new GameModule[] { Extension };
        options.StartScene = _scene;
        options.StartPlaying = _playing;
        _game = Game.Create(options);
        if (Extension.Player is not null && !_ownLookahead)
        {
            Extension.Player.Lookahead = Lookahead - (AudioFormat.BlockFrames * 2);
        }

        return _game;
    }

    /// <summary>Frames of a hundredth of a second for the seconds given, each followed by its sound.</summary>
    public void Run(float seconds = FrameSeconds)
    {
        int frames = (int)MathF.Ceiling((seconds / FrameSeconds) - 0.001f);
        for (int i = 0; i < frames; i++)
        {
            Frame();
        }
    }

    /// <summary>Frames of which the first steps physics and then pauses the game, as a menu opened by what happened in it does; unpaused again after them.</summary>
    public void RunPausedFromTheNextStep(int frames)
    {
        Tag reason = _game!.Tags.Declare("Pause.Test");
        PauseSystem system = new PauseSystem(_game, reason);
        _game.Frame.Add(FramePhaseType.Simulated, system);
        for (int i = 0; i < frames; i++)
        {
            Run();
        }

        _game.Frame.Remove(system);
        _game.Pauses.Set(reason, false);
    }

    /// <summary>Frames, each followed by its sound, until the mixer has played up to a frame.</summary>
    public void PlayUntil(long frame)
    {
        while (_heard.Count < frame)
        {
            Frame();
        }
    }

    public void PlayFor(long frames)
    {
        PlayUntil(_heard.Count + frames);
    }

    /// <summary>The left sample played on a mixer frame.</summary>
    public float HeardAt(long frame)
    {
        return _heard[(int)frame];
    }

    public MusicArrangement FindMusic(string path)
    {
        MusicArrangement? music = Library.Find(path);
        music.Should().NotBeNull("the music " + path + " is read");
        return music!;
    }

    public Entity AddEntity(Vector3 position)
    {
        Entity entity = _game!.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = position;
        _game.Transforms.Add(entity, in place, Entity.None);
        return entity;
    }

    public int CountWarnings()
    {
        int count = 0;
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) == LogLevel.Warning)
            {
                count++;
            }
        }

        return count;
    }

    public void Dispose()
    {
        if (_game is not null)
        {
            _game.Dispose();
        }

        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Error)
            {
                string text = new string(Output.GetText(i));
                Assert.Fail("An error was logged: " + text);
            }
        }
    }

    private void Frame()
    {
        _game!.Engine.Time.Advance(TimeSpan.FromSeconds(_frameSamples / (double)AudioFormat.SampleRate));
        _game.RunFrame();
        SoundManager? sound = _game.Engine.Sound;
        if (sound is null)
        {
            return;
        }

        float[] frame = new float[_frameSamples * AudioFormat.Channels];
        sound.Render(frame);
        for (int i = 0; i < frame.Length; i += AudioFormat.Channels)
        {
            _heard.Add(frame[i]);
        }
    }

    private sealed class PauseSystem : GameSystem
    {
        private readonly Game _game;
        private readonly Tag _reason;

        public PauseSystem(Game game, Tag reason)
            : base("Pause")
        {
            _game = game;
            _reason = reason;
        }

        public override void Update(in FrameTime time)
        {
            _game.Pauses.Set(_reason, true);
        }
    }
}
