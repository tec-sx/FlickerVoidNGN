using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Presentation.Direction.Moods;

namespace Straylight.Extensions.Presentation.Environment;

/// <summary>
/// Reads each <c>.slenv</c> once through the Engine's resource manager; a file that can't be read is told once and answers null,
/// and a changed one is read again.
/// </summary>
public sealed class EnvironmentLibrary : IDisposable
{
    private readonly ResourceManager _resources;
    private readonly LogCategory _log;
    private readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, EnvironmentFile?> _files = new Dictionary<string, EnvironmentFile?>(ResourcePath.Comparer);
    private readonly List<string> _problems = new List<string>();
    private int _version;

    internal EnvironmentLibrary(ResourceManager resources, LogCategory log)
    {
        _resources = resources;
        _log = log;
        _resources.Changed += HandleChanged;
    }

    /// <summary>Counts the changes to environment files, so what holds one finds it again.</summary>
    public int Version
    {
        get
        {
            return _version;
        }
    }

    public EnvironmentFile? Find(string path)
    {
        EnvironmentFile? file;
        if (!_files.TryGetValue(path, out file))
        {
            file = Read(path);
            _files[path] = file;
        }

        return file;
    }

    public void Dispose()
    {
        _resources.Changed -= HandleChanged;
    }

    private EnvironmentFile? Read(string path)
    {
        if (!_resources.Exists(path))
        {
            Warn(path + " can't be found, so the day has no light of its own.");
            return null;
        }

        try
        {
            using Stream stream = _resources.Open(path);
            using JsonDocument document = MoodCurves.Parse(stream, path);
            _problems.Clear();
            EnvironmentFile file = EnvironmentFile.Read(document.RootElement, path, _problems);
            for (int i = 0; i < _problems.Count; i++)
            {
                Warn(_problems[i]);
            }

            return file;
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is IOException)
        {
            Warn(path + " can't be read, so the day has no light of its own: " + exception.Message);
            return null;
        }
    }

    private void Warn(string text)
    {
        if (_warned.Add(text))
        {
            _log.Write(LogLevel.Warning, text);
        }
    }

    private void HandleChanged(string path)
    {
        if (!path.EndsWith(EnvironmentFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _files.Clear();
        _warned.Clear();
        _version++;
    }
}
