using System;
using System.Collections.Generic;
using System.Runtime;
using Straylight.Extensions.Presentation.Music.Arrangement;
using Straylight.Extensions.Presentation.Music.Playing;

using Straylight.Editor.Music.Files;
using Straylight.Engine.Managers.Sound;
using Straylight.Extensions.Presentation.Music;
using Straylight.Framework;
using Straylight.Framework.Presentation.Audio;
using Straylight.Framework.Rules;

using EditorMixDuck = Straylight.Editor.Music.Files.MixDuck;
using EditorMixState = Straylight.Editor.Music.Files.MixState;
using FrameworkGame = Straylight.Framework.Game;
using GameMixDuck = Straylight.Framework.Presentation.Audio.MixDuck;
using GameMixState = Straylight.Framework.Presentation.Audio.MixState;
using Tag = Straylight.Framework.Rules.Tag;

namespace Straylight.Editor.Core.Music;

/// <summary>
/// A small game of its own with the sound the music editor listens through: the project's content and tags, Engine sound and the
/// Music extension, nothing drawn. It plays to the system's output device, or to SDL's dummy one, or to nowhere, and then
/// <see cref="Tick"/> renders what a device would have pulled. It owns the setup it is given.
/// </summary>
public sealed class MusicPreview : ISoundPreview, IDisposable
{
    /// <summary>The device's buffer unless another is chosen, 21 ms: twice a game's, and the editor's top bar offers longer ones.</summary>
    public const int DefaultBufferFrames = 1024;

    /// <summary>How far ahead the music is scheduled, 250 ms: past the longest buffer and any stall of the editor's window.</summary>
    public const int LookaheadFrames = 12000;

    private static readonly int[] Buffers = new int[] { 512, 1024, 2048, 4096 };

    private readonly GameSetup _setup;
    private readonly string _builtContent;
    private readonly bool _openDevice;
    private readonly GCLatencyMode _latency = GCSettings.LatencyMode;
    private readonly List<MusicShotEvent> _shots = new List<MusicShotEvent>();
    private readonly Dictionary<int, VoiceHandle> _voices = new Dictionary<int, VoiceHandle>();
    private readonly HashSet<string> _mixStates = new HashSet<string>(StringComparer.Ordinal);
    private SoundMeters _held = new SoundMeters();
    private SoundMeters _taken = new SoundMeters();
    private readonly SoundMeters _frame = new SoundMeters();
    private float[] _render = Array.Empty<float>();
    private FrameworkGame _game = null!;
    private MusicPreviewPlayer _music = null!;
    private int _bufferFrames;
    private int _nextVoice = 1;
    private long _callbacks;
    private long _late;
    private TimeSpan _longestGap;
    private TimeSpan _longestRender;
    private double _loadSum;
    private readonly string _problem = string.Empty;

    public MusicPreview(GameSetup setup, string builtContent, int bufferFrames = DefaultBufferFrames, bool openDevice = true)
    {
        _setup = setup;
        _builtContent = builtContent;
        _openDevice = openDevice;
        _bufferFrames = bufferFrames;
        Open();
        SoundManager sound = _game.Engine.Sound!;
        if (_openDevice && !sound.HasDevice)
        {
            _problem = "No sound device.";
            if (sound.IsPulled)
            {
                _problem = "No sound device: the music plays to nowhere.";
            }
        }

        // The audio thread runs the mixer's managed code, which a blocking collection stops: fewer of those while this listens.
        GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
    }

    /// <summary>The buffers the editor offers, in frames: shorter answers sooner, longer rides out a busier editor.</summary>
    public static IReadOnlyList<int> BufferOptions
    {
        get { return Buffers; }
    }

    /// <summary>The frames the open device takes at a time; 0 without one.</summary>
    public int DeviceBufferFrames
    {
        get
        {
            if (_game.Engine.Sound!.IsPulled)
            {
                return _bufferFrames;
            }

            return 0;
        }
    }

    /// <summary>Why nothing can be heard, or empty when the output device is open.</summary>
    public string Problem
    {
        get { return _problem; }
    }

    public MusicPreviewPlayer Music
    {
        get { return _music; }
    }

    /// <summary>The volumes of the buses and the master's limiter.</summary>
    public SoundSettings Settings
    {
        get { return _game.Engine.Sound!.Settings; }
    }

    /// <summary>The preview's game, for tests.</summary>
    public FrameworkGame Game
    {
        get { return _game; }
    }

    /// <summary>Opens the game again with another buffer; the music stops and the mix is set again.</summary>
    public void SetBuffer(int frames)
    {
        if (frames == _bufferFrames || !_game.Engine.Sound!.IsPulled)
        {
            return;
        }

        float[] volumes = new float[SoundManager.BusCount];
        SoundSettings settings = Settings;
        for (int bus = 0; bus < volumes.Length; bus++)
        {
            volumes[bus] = settings.Volumes[bus].Number;
        }

        float input = settings.LimiterInput.Number;
        float ceiling = settings.LimiterCeiling.Number;
        _game.Dispose();
        _voices.Clear();
        _mixStates.Clear();
        _bufferFrames = frames;
        Open();
        settings = Settings;
        for (int bus = 0; bus < volumes.Length; bus++)
        {
            settings.Volumes[bus].Set(volumes[bus]);
        }

        settings.LimiterInput.Set(input);
        settings.LimiterCeiling.Set(ceiling);
    }

    /// <summary>How the device's audio thread kept up since this was last asked; nothing without a device.</summary>
    public AudioTimingReport TakeTiming()
    {
        double load = 0;
        if (_callbacks > 0)
        {
            load = _loadSum / _callbacks;
        }

        AudioTimingReport report = new AudioTimingReport(_callbacks, _late, _longestGap, _longestRender, load);
        _callbacks = 0;
        _late = 0;
        _longestGap = TimeSpan.Zero;
        _longestRender = TimeSpan.Zero;
        _loadSum = 0;
        return report;
    }

    /// <summary>The peaks of the voices and the buses and the limiter's lowest gain since this was last asked.</summary>
    public SoundMeters TakeMeters()
    {
        SoundMeters taken = _held;
        _held = _taken;
        _taken = taken;
        Array.Clear(_held.VoicePeaks);
        Array.Clear(_held.BusPeaks);
        _held.Limit = 1;
        return taken;
    }

    /// <summary>The shots queued, started and ended since this was last asked, oldest first.</summary>
    public IReadOnlyList<MusicShotEvent> TakeShots()
    {
        if (_shots.Count == 0)
        {
            return Array.Empty<MusicShotEvent>();
        }

        MusicShotEvent[] taken = _shots.ToArray();
        _shots.Clear();
        return taken;
    }

    /// <summary>A sound file's clip as the music plays it, for its length and its picture; null when there is none.</summary>
    public SoundClip? FindClip(string path)
    {
        return _game.Audio!.Library.FindClip(path);
    }

    /// <summary>Plays a sound once where it has no place, whatever the sound says about looping.</summary>
    public int PlayOnce(string path)
    {
        return Play(path, false);
    }

    /// <summary>Plays a sound where it has no place, looping as the sound says.</summary>
    public int Play(string path)
    {
        SoundDefinition? sound = _game.Audio!.Library.FindSound(path);
        if (sound is null)
        {
            return 0;
        }

        return Play(path, sound.Loops);
    }

    /// <summary>Plays a sound where it has no place, looping or not; 0 when it can't be played.</summary>
    public int Play(string path, bool loops)
    {
        SoundDefinition? sound = _game.Audio!.Library.FindSound(path);
        if (sound is null || sound.Clips.Length == 0)
        {
            return 0;
        }

        VoiceDescription voice = new VoiceDescription(sound.Bus);
        voice.Left = sound.Volume;
        voice.Right = sound.Volume;
        voice.Pitch = sound.Pitch;
        voice.Loops = loops;
        VoiceHandle handle = _game.Engine.Sound!.Play(sound.Clips[0], in voice);
        if (handle.IsNone)
        {
            return 0;
        }

        int number = _nextVoice;
        _nextVoice++;
        _voices[number] = handle;
        return number;
    }

    public void Stop(int sound)
    {
        VoiceHandle handle;
        if (_voices.Remove(sound, out handle))
        {
            _game.Engine.Sound!.Stop(handle);
        }
    }

    public bool IsPlaying(int sound)
    {
        VoiceHandle handle;
        if (!_voices.TryGetValue(sound, out handle))
        {
            return false;
        }

        return _game.Engine.Sound!.IsPlaying(handle);
    }

    /// <summary>Gives the game the project's mix states as the editor holds them; those already given take the new ducks.</summary>
    public void SetMix(IReadOnlyList<EditorMixState> states)
    {
        MixStates mix = _game.Audio!.Mix;
        for (int i = 0; i < states.Count; i++)
        {
            EditorMixState state = states[i];
            Tag name;
            if (!TryDeclare(state.Name, out name))
            {
                continue;
            }

            GameMixDuck[] ducks = new GameMixDuck[state.Ducks.Count];
            for (int d = 0; d < ducks.Length; d++)
            {
                EditorMixDuck duck = state.Ducks[d];
                ducks[d] = new GameMixDuck(duck.Bus, duck.Gain, duck.Cutoff);
            }

            mix.Add(new GameMixState(name, ducks, state.Fade));
            _mixStates.Add(state.Name);
        }
    }

    /// <summary>Turns a mix state on or off, as the game would.</summary>
    public void SetMixState(string name, bool on)
    {
        Tag tag;
        if (!_mixStates.Contains(name) || !TryDeclare(name, out tag))
        {
            return;
        }

        _game.Audio!.Mix.Set(tag, on);
    }

    /// <summary>Sets the time of day the preview's conditions read, in hours; it does not run on.</summary>
    public void SetHour(double hour)
    {
        int day = _game.Clock.Day;
        _game.Clock.Set(day, (float)hour);
        Tag fact = _game.Tags.Declare("Time.Hour");
        _game.Facts.Set(fact, FactValue.From((int)hour));
    }

    /// <summary>Runs the game's frame for the time passed; where no device pulls the mixer, renders what it would have played.</summary>
    public void Tick(TimeSpan elapsed)
    {
        _game.Engine.Time.Advance(elapsed);
        _game.RunFrame();
        SoundManager sound = _game.Engine.Sound!;
        if (!sound.IsPulled)
        {
            Render(sound, elapsed);
        }

        sound.TakeMeters(_frame);
        Hold(_frame);
        TakeEvents();
    }

    public void Dispose()
    {
        _game.Dispose();
        _setup.Dispose();
        GCSettings.LatencyMode = _latency;
    }

    internal bool TryDeclare(string name, out Tag tag)
    {
        try
        {
            tag = _game.Tags.Declare(name);
            return true;
        }
        catch (ArgumentException)
        {
            tag = Tag.None;
            return false;
        }
    }

    private void Open()
    {
        GameOptions options = new GameOptions();
        _setup.Configure(options, _builtContent);
        options.Engine.ManualTime = true;
        options.Engine.Graphics = null;
        options.Engine.Input = false;
        options.Engine.SettingsFile = null;
        options.Engine.UserSettingsFile = null;
        SoundOptions sound = new SoundOptions();
        sound.OpenDevice = _openDevice;
        sound.BufferFrames = _bufferFrames;
        options.Engine.Sound = sound;
        options.Presentation = true;
        options.Interface = false;
        options.UserBindingsFile = null;
        options.InputMap = null;
        options.StartScene = null;
        options.StartPlaying = false;
        options.SavesFolder = null;
        options.Saves = null;
        MusicExtension extension = new MusicExtension();
        options.Modules = new GameModule[] { extension };
        _game = FrameworkGame.Create(options);
        MusicPlayer player = extension.Player!;
        player.IgnoreConditions = true;
        player.Lookahead = LookaheadFrames;
        _music = new MusicPreviewPlayer(this, _game, extension);
    }

    private void Render(SoundManager sound, TimeSpan elapsed)
    {
        int frames = (int)(elapsed.TotalSeconds * AudioFormat.SampleRate);
        if (frames <= 0)
        {
            return;
        }

        if (_render.Length < frames * 2)
        {
            _render = new float[frames * 2];
        }

        Span<float> stereo = _render.AsSpan(0, frames * 2);
        sound.Render(stereo);
    }

    private void Hold(SoundMeters frame)
    {
        for (int i = 0; i < frame.VoicePeaks.Length; i++)
        {
            _held.VoicePeaks[i] = MathF.Max(_held.VoicePeaks[i], frame.VoicePeaks[i]);
        }

        for (int i = 0; i < frame.BusPeaks.Length; i++)
        {
            _held.BusPeaks[i] = MathF.Max(_held.BusPeaks[i], frame.BusPeaks[i]);
        }

        _held.Limit = MathF.Min(_held.Limit, frame.Limit);
        AudioTimingReport timing = frame.Timing;
        _callbacks += timing.Callbacks;
        _late += timing.Late;
        _loadSum += timing.Load * timing.Callbacks;
        if (timing.LongestGap > _longestGap)
        {
            _longestGap = timing.LongestGap;
        }

        if (timing.LongestRender > _longestRender)
        {
            _longestRender = timing.LongestRender;
        }
    }

    private void TakeEvents()
    {
        ReadOnlySpan<MusicEvent> events = _music.Player.Events;
        for (int i = 0; i < events.Length; i++)
        {
            MusicEvent played = events[i];
            MusicShotEventKind kind;
            if (played.Type == MusicEventType.ShotQueued)
            {
                kind = MusicShotEventKind.Queued;
            }
            else if (played.Type == MusicEventType.ShotStarted)
            {
                kind = MusicShotEventKind.Started;
            }
            else if (played.Type == MusicEventType.ShotEnded)
            {
                kind = MusicShotEventKind.Ended;
            }
            else if (played.Type == MusicEventType.ShotDropped)
            {
                kind = MusicShotEventKind.Dropped;
            }
            else
            {
                continue;
            }

            Straylight.Extensions.Presentation.Music.Arrangement.MusicArrangement? current = _music.Player.GetCurrent(played.Bus);
            string arrangement = string.Empty;
            if (current is not null)
            {
                arrangement = current.Path;
            }

            string shot = _game.Tags.GetName(played.Name);
            _shots.Add(new MusicShotEvent(arrangement, shot, kind, played.Wait, played.Length, played.Block));
        }
    }
}
