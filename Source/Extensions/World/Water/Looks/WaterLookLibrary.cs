using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;

namespace Straylight.Extensions.Water.Looks;

/// <summary>
/// Reads each <c>.slwater</c> once through the Engine's resource manager; one that can't be read is told once and is water with every
/// field at its default, and a changed one is read again.
/// </summary>
public sealed class WaterLookLibrary : IDisposable
{
    private static readonly JsonDocumentOptions Options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private readonly ResourceManager _resources;
    private readonly LogCategory _log;
    private readonly HashSet<string> _told = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, WaterLook> _looks = new Dictionary<string, WaterLook>(ResourcePath.Comparer);
    private readonly List<string> _problems = new List<string>();
    private int _version;

    public WaterLookLibrary(ResourceManager resources, LogCategory log)
    {
        _resources = resources;
        _log = log;
        _resources.Changed += HandleChanged;
    }

    /// <summary>Counts the changes to look files, so what holds one finds it again.</summary>
    public int Version
    {
        get
        {
            return _version;
        }
    }

    public WaterLook Find(string path)
    {
        WaterLook? look;
        if (!_looks.TryGetValue(path, out look))
        {
            look = Read(path);
            _looks[path] = look;
        }

        return look;
    }

    public void Dispose()
    {
        _resources.Changed -= HandleChanged;
    }

    private WaterLook Read(string path)
    {
        if (!_resources.Exists(path))
        {
            Tell(path + " can't be found, so its water has the default look.");
            return WaterLook.MakeDefault(path);
        }

        try
        {
            using Stream stream = _resources.Open(path);
            using JsonDocument document = JsonDocument.Parse(stream, Options);
            _problems.Clear();
            WaterLook look = WaterLook.Read(document.RootElement, path, _problems);
            for (int i = 0; i < _problems.Count; i++)
            {
                Tell(_problems[i]);
            }

            return look;
        }
        catch (Exception exception) when (exception is JsonException || exception is IOException)
        {
            Tell(path + " can't be read, so its water has the default look: " + exception.Message);
            return WaterLook.MakeDefault(path);
        }
    }

    private void Tell(string text)
    {
        if (_told.Add(text))
        {
            _log.Write(LogLevel.Warning, text);
        }
    }

    private void HandleChanged(string path)
    {
        if (!path.EndsWith(WaterLook.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _looks.Clear();
        _told.Clear();
        _version++;
    }
}
