using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Sound;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// Every sound and mix file read so far, by path, through the Engine's Resource Manager, which holds each sound file's clip once. A <c>.wav</c> or <c>.ogg</c> named in place of a <c>.slsound</c> is a sound of its own, heard as it is on the interface bus.
/// What can't be found or read is logged once and kept as nothing; a changed file makes the library forget what was read from
/// files of its kind and moves <see cref="Version"/> on.
/// </summary>
public sealed class AudioLibrary : IDisposable
{
    public const string MixExtension = ".slmix";

    private readonly ResourceManager _resources;
    private readonly TagRegistry _tags;
    private readonly LogCategory _log;
    private readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<string> _problems = new List<string>();
    private readonly Dictionary<string, SoundDefinition?> _sounds = new Dictionary<string, SoundDefinition?>(ResourcePath.Comparer);
    private readonly Dictionary<string, SoundClip?> _clips = new Dictionary<string, SoundClip?>(ResourcePath.Comparer);
    private int _version;

    internal AudioLibrary(ResourceManager resources, TagRegistry tags, LogCategory log)
    {
        _resources = resources;
        _tags = tags;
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

    /// <summary>A sound file's clip, or the first clip of a <c>.slsound</c>, as the music plays them; null, logged once, when there is none.</summary>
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

    /// <summary>Reads the file when it is one of the library's, for a check of all the content; false for any other.</summary>
    public bool Check(string path)
    {
        switch (Path.GetExtension(path))
        {
            case SoundDefinition.Extension:
                FindSound(path);
                return true;
            case MixExtension:
                List<MixState> states = new List<MixState>();
                ReadMix(path, states);
                return true;
            default:
                return false;
        }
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
            _problems.Clear();
            FieldReader fields = FieldReader.ForFile(document.RootElement, path, _problems);
            JsonElement list;
            if (!fields.TryGetList("states"u8, out list))
            {
                WarnProblems();
                Warn(path + " has no states.");
                return false;
            }

            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader stateFields = fields.Over(item, path + "'s state");
                MixState? state = ReadMixState(stateFields, path);
                if (state is not null)
                {
                    into.Add(state);
                }
            }

            fields.TellUnread();
            WarnProblems();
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
            _problems.Clear();
            FieldReader fields = FieldReader.ForFile(document.RootElement, path, _problems);
            SoundDefinition sound = new SoundDefinition();
            sound.Path = path;
            AudioBusType bus;
            if (!AudioReading.TryReadBus(fields, "bus"u8, AudioBusType.Effects, out bus))
            {
                Warn(path + ": its bus is none of music, ambience, effects, dialogue and interface, so it plays on the effects.");
            }

            sound.Bus = bus;
            sound.Volume = fields.Number("volume"u8, 1, 0, 4);
            sound.VolumeSpread = fields.Number("volumeSpread"u8, 0, 0, 1);
            sound.Pitch = fields.Number("pitch"u8, 1, 0.1f, 4);
            sound.PitchSpread = fields.Number("pitchSpread"u8, 0, 0, 0.9f);
            sound.Spatial = fields.Switch("spatial"u8, true);
            sound.Near = fields.Number("near"u8, 1, 0, float.PositiveInfinity);
            float nearest = sound.Near + 0.01f;
            float range = MathF.Max(20, nearest);
            sound.Range = fields.Number("range"u8, range, nearest, float.PositiveInfinity);
            sound.Loops = fields.Switch("loops"u8, false);
            sound.IsOccluded = fields.Switch("occluded"u8, false);
            sound.Throttle = fields.Number("throttle"u8, 0, 0, float.PositiveInfinity);
            List<string> paths = new List<string>();
            fields.Texts("clips"u8, paths);
            fields.Skip("group"u8);
            fields.TellUnread();
            WarnProblems();
            return ReadClips(paths, sound);
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is IOException)
        {
            Warn(path + " can't be read, so nothing plays from it: " + exception.Message);
            return null;
        }
    }

    // A clip that can't be played is told and left out; a sound with no clip left is nothing, told unless a clip was.
    private SoundDefinition? ReadClips(List<string> paths, SoundDefinition sound)
    {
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

    private MixState? ReadMixState(FieldReader fields, string path)
    {
        Tag name = fields.Tag("name"u8, _tags);
        if (name.IsNone)
        {
            fields.TellWhole("has no name, so it is left out.");
            return null;
        }

        List<MixDuck> ducks = new List<MixDuck>();
        JsonElement list;
        if (fields.TryGetList("ducks"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader duck = fields.Over(item, path + "'s duck");
                AudioBusType bus;
                if (!AudioReading.TryReadBus(duck, "bus"u8, AudioBusType.Master, out bus))
                {
                    duck.Tell("bus"u8, "is none of music, ambience, effects, dialogue and interface, so the duck is left out.");
                    continue;
                }

                float gain = duck.Number("gain"u8, 1, 0, 4);
                float cutoff = duck.Number("cutoff"u8, AudioFormat.NoCutoff, 20, AudioFormat.NoCutoff);
                ducks.Add(new MixDuck(bus, gain, cutoff));
            }
        }

        float fade = fields.Number("fade"u8, 0.3f, 0, float.PositiveInfinity);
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
    private void WarnProblems()
    {
        for (int i = 0; i < _problems.Count; i++)
        {
            Warn(_problems[i]);
        }
    }

    private void Warn(string text)
    {
        if (_warned.Add(text))
        {
            _log.Write(LogLevel.Warning, text);
        }
    }

    // A changed sound file makes every sound read again, as they hold its clip; what holds only a path, as an arrangement does,
    // loads the new clip the next time it asks.
    private void HandleChanged(string path)
    {
        bool clip = IsSoundFile(path);
        bool sound = path.EndsWith(SoundDefinition.Extension, StringComparison.OrdinalIgnoreCase);
        bool mix = path.EndsWith(MixExtension, StringComparison.OrdinalIgnoreCase);
        if (!clip && !sound && !mix)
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

        _warned.Clear();
        _version++;
    }
}
