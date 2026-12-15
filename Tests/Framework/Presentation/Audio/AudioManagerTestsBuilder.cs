using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Sound;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Presentation.Audio.Music;

namespace Straylight.Framework.Presentation.Audio.Tests;

/// <summary>
/// A playing game with sound and no device, heard by pulling the mixer as a device would: each frame lasts a hundredth of a second
/// and is followed by its 480 frames of sound, whose left samples are kept. Sounds are written as files in memory, one value held
/// throughout; 3D voices are panned, not head-related, so what each ear hears is known. Disposing it fails the test on any error logged.
/// </summary>
public sealed class AudioManagerTestsBuilder : IDisposable
{
    public const int FrameSamples = 480;

    public const float FrameSeconds = 0.01f;

    public const string Tags = """
        { "tags": [ "Pause.Test", "Role.Walker", "Time.Dusk", "Mix.Talking", "Area.Other", "Music.Street.Inn" ] }
        """;

    private readonly List<float> _heard = new List<float>();
    private readonly float[] _frame = new float[FrameSamples * AudioFormat.Channels];
    private string? _scene;
    private bool _presentation = true;
    private bool _sound = true;
    private bool _playing = true;
    private Game? _game;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; } = new MemoryFileSource("saves");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public AudioManager Audio
    {
        get
        {
            return _game!.Audio!;
        }
    }

    public MusicPlayer Music
    {
        get
        {
            return _game!.Audio!.Music;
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

    /// <summary>Writes a mono file at 48 kHz holding each value for a bar of 24,000 frames (a bar at 480 beats a minute) and returns its path.</summary>
    public string WithBars(string name, params float[] bars)
    {
        float[] samples = new float[bars.Length * MusicPlayerTestsBuilder.BarFrames];
        for (int bar = 0; bar < bars.Length; bar++)
        {
            Array.Fill(samples, bars[bar], bar * MusicPlayerTestsBuilder.BarFrames, MusicPlayerTestsBuilder.BarFrames);
        }

        string path = name + ".wav";
        Files.Add(path, WavFile.Pcm16(1, AudioFormat.SampleRate, samples));
        return path;
    }

    public AudioManagerTestsBuilder WithFile(string path, string text)
    {
        Files.Add(path, text);
        return this;
    }

    public AudioManagerTestsBuilder WithFile(string path, byte[] bytes)
    {
        Files.Add(path, bytes);
        return this;
    }

    public AudioManagerTestsBuilder WithScene(string json)
    {
        Files.Add("Start.slscene", json);
        _scene = "Start.slscene";
        return this;
    }

    /// <summary>A game made without presentation, as gameplay tests make it: no Audio.</summary>
    public AudioManagerTestsBuilder WithoutPresentation()
    {
        _presentation = false;
        return this;
    }

    /// <summary>A game whose Engine has no Sound Manager.</summary>
    public AudioManagerTestsBuilder WithoutSound()
    {
        _sound = false;
        return this;
    }

    public AudioManagerTestsBuilder Editing()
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
            options.Engine.Sound = sound;
        }

        options.Presentation = _presentation;
        options.TagsFile = "Tags.sltags";
        options.Saves = SavesFolder;
        options.Seed = 3;
        options.StartScene = _scene;
        options.StartPlaying = _playing;
        _game = Game.Create(options);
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

    /// <summary>The samples heard at the last of the next frames of sound, pulled without a game frame, once gains have settled.</summary>
    public (float Left, float Right) Hear(int frames = AudioFormat.BlockFrames * 2)
    {
        float[] stereo = Render(frames);
        return (stereo[stereo.Length - 2], stereo[stereo.Length - 1]);
    }

    /// <summary>The summed loudness at each ear over the next frames of sound.</summary>
    public (double Left, double Right) HearEnergy(int frames = AudioFormat.BlockFrames * 8)
    {
        float[] stereo = Render(frames);
        double left = 0;
        double right = 0;
        for (int i = 0; i < stereo.Length; i += 2)
        {
            left += Math.Abs(stereo[i]);
            right += Math.Abs(stereo[i + 1]);
        }

        return (left, right);
    }

    public SoundDefinition FindSound(string path)
    {
        SoundDefinition? sound = Audio.Library.FindSound(path);
        sound.Should().NotBeNull("the sound " + path + " is read");
        return sound!;
    }

    public MusicArrangement FindMusic(string path)
    {
        MusicArrangement? music = Audio.Library.FindMusic(path);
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

    /// <summary>A static box of the half size, such as a wall between a sound and the ears.</summary>
    public Entity AddWall(Vector3 position, Vector3 halfSize)
    {
        Entity wall = AddEntity(position);
        ShapeHandle shape = _game!.Physics.Shapes.AddBox(halfSize);
        BodyDescription description = BodyDescription.Of(BodyKindType.Static, shape);
        _game.Physics.AddBody(wall, description);
        return wall;
    }

    public void Move(Entity entity, Vector3 position)
    {
        Transform place = _game!.Transforms.GetLocal(entity);
        place.Position = position;
        _game.Transforms.SetLocal(entity, in place);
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
        _game!.Engine.Time.Advance(TimeSpan.FromSeconds(FrameSeconds));
        _game.RunFrame();
        _game.Engine.Sound!.Render(_frame);
        for (int i = 0; i < _frame.Length; i += AudioFormat.Channels)
        {
            _heard.Add(_frame[i]);
        }
    }

    private float[] Render(int frames)
    {
        float[] stereo = new float[frames * AudioFormat.Channels];
        _game!.Engine.Sound!.Render(stereo);
        return stereo;
    }
}
