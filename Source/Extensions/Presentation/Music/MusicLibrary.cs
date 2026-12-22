using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Presentation.Music.Arrangement;
using Straylight.Framework.Presentation.Audio;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music;

/// <summary>
/// Every arrangement read so far, by path, through the Engine's Resource Manager; the sounds they name come from Audio's library as
/// they are played. What can't be found or read is logged once and kept as nothing; a changed <c>.slmusic</c> file makes the
/// library forget every arrangement, and the next one played is read anew.
/// </summary>
public sealed class MusicLibrary : IDisposable
{
    private readonly ResourceManager _resources;
    private readonly TagRegistry _tags;
    private readonly RuleTypes _rules;
    private readonly LogCategory _log;
    private readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, MusicArrangement?> _music = new Dictionary<string, MusicArrangement?>(ResourcePath.Comparer);
    private readonly List<string> _problems = new List<string>();

    internal MusicLibrary(ResourceManager resources, TagRegistry tags, RuleTypes rules, LogCategory log)
    {
        _resources = resources;
        _tags = tags;
        _rules = rules;
        _log = log;
        _resources.Changed += HandleChanged;
    }

    /// <summary>A <c>.slmusic</c> arrangement; null, logged once, when it can't be read.</summary>
    public MusicArrangement? Find(string path)
    {
        MusicArrangement? music;
        if (!_music.TryGetValue(path, out music))
        {
            music = Read(path);
            _music[path] = music;
        }

        return music;
    }

    public void Dispose()
    {
        _resources.Changed -= HandleChanged;
    }

    private MusicArrangement? Read(string path)
    {
        if (!_resources.Exists(path))
        {
            Warn(path + " can't be found, so nothing plays from it.");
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

    /// <summary>Logs the text once for as long as the library keeps what it read.</summary>
    internal void Warn(string text)
    {
        if (_warned.Add(text))
        {
            _log.Write(LogLevel.Warning, text);
        }
    }

    private void HandleChanged(string path)
    {
        if (!path.EndsWith(MusicArrangement.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _music.Clear();
        _warned.Clear();
    }
}
