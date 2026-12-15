using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Sound;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Presentation.Audio.Music;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// Every sound, music and mix file read so far, by path, through the Engine's Resource Manager, which holds each sound file's clip
/// once. A <c>.wav</c> or <c>.ogg</c> named in place of a <c>.slsound</c> is a sound of its own, heard as it is on the interface bus.
/// What can't be found or read is logged once and kept as nothing; a changed file makes the library forget what was read from
/// files of its kind and moves <see cref="Version"/> on.
/// </summary>
public sealed class AudioLibrary : IDisposable
{
    public const string MixExtension = ".slmix";

    private readonly ResourceManager _resources;
    private readonly TagRegistry _tags;
    private readonly RuleTypes _rules;
    private readonly LogCategory _log;
    private readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, SoundDefinition?> _sounds = new Dictionary<string, SoundDefinition?>(ResourcePath.Comparer);
    private readonly Dictionary<string, MusicArrangement?> _music = new Dictionary<string, MusicArrangement?>(ResourcePath.Comparer);
    private readonly Dictionary<string, SoundClip?> _clips = new Dictionary<string, SoundClip?>(ResourcePath.Comparer);
    private readonly List<string> _problems = new List<string>();
    private int _version;

    internal AudioLibrary(ResourceManager resources, TagRegistry tags, RuleTypes rules, LogCategory log)
    {
        _resources = resources;
        _tags = tags;
        _rules = rules;
        _log = log;
        _resources.Changed += HandleChanged;
    }

    /// <summary>Counts the changed files that made the library forget what it had read.</summary>
    public int Version
    {
        get
        {
            return _version;
        }
    }

    public void Dispose()
    {
        _resources.Changed -= HandleChanged;
    }

    /// <summary>A <c>.slsound</c>, or a sound file as a sound of its own; null, logged once, when it can't be played.</summary>
    public SoundDefinition? FindSound(string path)
    {
        SoundDefinition? sound;
        if (!_sounds.TryGetValue(path, out sound))
        {
            if (IsSoundFile(path))
            {
                sound = MakeFlat(path);
            }
            else
            {
                sound = ReadSound(path);
            }

            _sounds[path] = sound;
        }

        return sound;
    }

    public MusicArrangement? FindMusic(string path)
    {
        MusicArrangement? music;
        if (!_music.TryGetValue(path, out music))
        {
            music = ReadMusic(path);
            _music[path] = music;
        }

        return music;
    }

    /// <summary>A sound file's clip, or the first clip of a <c>.slsound</c>, as music plays them; null, logged once, when there is none.</summary>
    public SoundClip? FindClip(string path)
    {
        if (path.Length == 0)
        {
            return null;
        }

        if (!IsSoundFile(path))
        {
            SoundDefinition? sound = FindSound(path);
            if (sound is null)
            {
                return null;
            }

            return sound.Clips[0];
        }

        SoundClip? clip;
        if (!_clips.TryGetValue(path, out clip))
        {
            string? problem;
            if (!_resources.TryLoad<SoundClip>(path, out clip, out problem))
            {
                Warn(path + " can't be played: " + problem);
                clip = null;
            }

            _clips[path] = clip;
        }

        return clip;
    }

    /// <summary>The states of a <c>.slmix</c> file, added to <paramref name="into"/>; false, logged once, when it can't be read.</summary>
    internal bool ReadMix(string path, List<MixState> into)
    {
        if (!Exists(path))
        {
            return false;
        }

        try
        {
            using Stream file = _resources.Open(path);
            using JsonDocument document = AudioReading.Parse(file, path);
            JsonElement list;
            if (!AudioReading.IsArray(document.RootElement, "states"u8, out list))
            {
                Warn(path + " has no states.");
                return false;
            }

            foreach (JsonElement item in list.EnumerateArray())
            {
                MixState? state = ReadMixState(item, path);
                if (state is not null)
                {
                    into.Add(state);
                }
            }

            return true;
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is IOException)
        {
            Warn(path + " can't be read: " + exception.Message);
            return false;
        }
    }

    internal static bool IsSoundFile(string path)
    {
        return path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase);
    }

    private SoundDefinition? MakeFlat(string path)
    {
        SoundClip? clip = FindClip(path);
        if (clip is null)
        {
            return null;
        }

        SoundDefinition sound = new SoundDefinition();
        sound.Path = path;
        sound.Clips = new SoundClip[] { clip };
        sound.Bus = AudioBusType.Interface;
        sound.Spatial = false;
        return sound;
    }

    private SoundDefinition? ReadSound(string path)
    {
        if (!Exists(path))
        {
            return null;
        }

        try
        {
            using Stream file = _resources.Open(path);
            using JsonDocument document = AudioReading.Parse(file, path);
            JsonElement root = document.RootElement;
            SoundDefinition sound = new SoundDefinition();
            sound.Path = path;
            AudioBusType bus;
            if (!AudioReading.TryReadBus(root, "bus"u8, AudioBusType.Effects, out bus))
            {
                Warn(path + ": its bus is none of music, ambience, effects, dialogue and interface, so it plays on the effects.");
            }

            sound.Bus = bus;
            sound.Volume = Math.Clamp(AudioReading.ReadNumber(root, "volume"u8, 1), 0, 4);
            sound.VolumeSpread = Math.Clamp(AudioReading.ReadNumber(root, "volumeSpread"u8, 0), 0, 1);
            sound.Pitch = Math.Clamp(AudioReading.ReadNumber(root, "pitch"u8, 1), 0.1f, 4);
            sound.PitchSpread = Math.Clamp(AudioReading.ReadNumber(root, "pitchSpread"u8, 0), 0, 0.9f);
            sound.Spatial = AudioReading.ReadSwitch(root, "spatial"u8, true);
            sound.Near = Math.Max(0, AudioReading.ReadNumber(root, "near"u8, 1));
            sound.Range = Math.Max(sound.Near + 0.01f, AudioReading.ReadNumber(root, "range"u8, 20));
            sound.Loops = AudioReading.ReadSwitch(root, "loops"u8, false);
            sound.IsOccluded = AudioReading.ReadSwitch(root, "occluded"u8, false);
            sound.Throttle = Math.Max(0, AudioReading.ReadNumber(root, "throttle"u8, 0));
            return ReadClips(root, sound);
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is IOException)
        {
            Warn(path + " can't be read, so nothing plays from it: " + exception.Message);
            return null;
        }
    }

    // A clip that can't be played is told and left out; a sound with no clip left is nothing, told unless a clip was.
    private SoundDefinition? ReadClips(JsonElement root, SoundDefinition sound)
    {
        List<string> paths = new List<string>();
        AudioReading.ReadTexts(root, "clips"u8, paths);
        List<SoundClip> clips = new List<SoundClip>(paths.Count);
        for (int i = 0; i < paths.Count; i++)
        {
            SoundClip? clip = null;
            if (IsSoundFile(paths[i]))
            {
                clip = FindClip(paths[i]);
            }
            else
            {
                Warn(sound.Path + ": its clip " + paths[i] + " is not a .wav or .ogg file.");
            }

            if (clip is not null)
            {
                clips.Add(clip);
            }
        }

        if (clips.Count == 0)
        {
            if (paths.Count == 0)
            {
                Warn(sound.Path + " has no clips, so nothing plays from it.");
            }

            return null;
        }

        sound.Clips = clips.ToArray();
        return sound;
    }

    private MusicArrangement? ReadMusic(string path)
    {
        if (!Exists(path))
        {
            return null;
        }

        try
        {
            using Stream file = _resources.Open(path);
            using JsonDocument document = AudioReading.Parse(file, path);
            _problems.Clear();
            MusicArrangement music = MusicReading.Read(document.RootElement, path, _tags, _rules, _problems);
            for (int i = 0; i < _problems.Count; i++)
            {
                Warn(_problems[i]);
            }

            return music;
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is IOException)
        {
            Warn(path + " can't be read, so nothing plays from it: " + exception.Message);
            return null;
        }
    }

    private MixState? ReadMixState(JsonElement data, string path)
    {
        Tag name = AudioReading.ReadTag(data, "name"u8, _tags);
        if (name.IsNone)
        {
            Warn(path + ": a state has no name, so it is left out.");
            return null;
        }

        List<MixDuck> ducks = new List<MixDuck>();
        JsonElement list;
        if (AudioReading.IsArray(data, "ducks"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                AudioBusType bus;
                if (!AudioReading.TryReadBus(item, "bus"u8, AudioBusType.Master, out bus))
                {
                    Warn(path + ": a duck's bus is none of music, ambience, effects, dialogue and interface, so it is left out.");
                    continue;
                }

                float gain = Math.Clamp(AudioReading.ReadNumber(item, "gain"u8, 1), 0, 4);
                float cutoff = Math.Clamp(AudioReading.ReadNumber(item, "cutoff"u8, AudioFormat.NoCutoff), 20, AudioFormat.NoCutoff);
                ducks.Add(new MixDuck(bus, gain, cutoff));
            }
        }

        float fade = Math.Max(0, AudioReading.ReadNumber(data, "fade"u8, 0.3f));
        return new MixState(name, ducks.ToArray(), fade);
    }

    private bool Exists(string path)
    {
        if (_resources.Exists(path))
        {
            return true;
        }

        Warn(path + " can't be found, so nothing plays from it.");
        return false;
    }

    /// <summary>Logs the text once for as long as the library keeps what it read.</summary>
    private void Warn(string text)
    {
        if (_warned.Add(text))
        {
            _log.Write(LogLevel.Warning, text);
        }
    }

    // A changed sound file makes every sound read again, as they hold its clip; music holds only paths, so a changed sound file
    // leaves it, and the next arrangement played loads the new clip.
    private void HandleChanged(string path)
    {
        bool clip = IsSoundFile(path);
        bool sound = path.EndsWith(SoundDefinition.Extension, StringComparison.OrdinalIgnoreCase);
        bool music = path.EndsWith(MusicArrangement.Extension, StringComparison.OrdinalIgnoreCase);
        bool mix = path.EndsWith(MixExtension, StringComparison.OrdinalIgnoreCase);
        if (!clip && !sound && !music && !mix)
        {
            return;
        }

        if (clip)
        {
            _clips.Clear();
        }

        if (clip || sound)
        {
            _sounds.Clear();
        }

        if (music)
        {
            _music.Clear();
        }

        _warned.Clear();
        _version++;
    }
}
