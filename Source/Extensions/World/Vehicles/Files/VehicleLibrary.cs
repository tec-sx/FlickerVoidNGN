using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;

namespace Straylight.Extensions.Vehicles.Files;

/// <summary>Reads each <c>.slvehicle</c> once; what is wrong with one is told once, one that can't be read answers null, and a changed one is read again.</summary>
public sealed class VehicleLibrary : IDisposable
{
    private readonly ResourceManager _resources;
    private readonly LogCategory _log;
    private readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, VehicleFile?> _files = new Dictionary<string, VehicleFile?>(ResourcePath.Comparer);
    private readonly List<string> _problems = new List<string>();
    private int _version;

    internal VehicleLibrary(ResourceManager resources, LogCategory log)
    {
        _resources = resources;
        _log = log;
        _resources.Changed += HandleChanged;
    }

    /// <summary>Counts the changes to vehicle files, so what holds one finds it again.</summary>
    public int Version
    {
        get
        {
            return _version;
        }
    }

    public VehicleFile? Find(string path)
    {
        VehicleFile? file;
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

    /// <summary>Writes the text as a warning, once.</summary>
    internal void Warn(string text)
    {
        if (_warned.Add(text))
        {
            _log.Write(LogLevel.Warning, text);
        }
    }

    private VehicleFile? Read(string path)
    {
        if (!_resources.Exists(path))
        {
            Warn(path + " can't be found, so its vehicles are left out.");
            return null;
        }

        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        try
        {
            using Stream stream = _resources.Open(path);
            using JsonDocument document = JsonDocument.Parse(stream, options);
            _problems.Clear();
            VehicleFile? file = VehicleFile.Read(document.RootElement, path, _problems);
            for (int i = 0; i < _problems.Count; i++)
            {
                Warn(_problems[i]);
            }

            return file;
        }
        catch (Exception exception) when (exception is JsonException || exception is IOException)
        {
            Warn(path + " can't be read, so its vehicles are left out: " + exception.Message);
            return null;
        }
    }

    private void HandleChanged(string path)
    {
        if (!path.EndsWith(VehicleFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _files.Remove(path);
        _warned.Clear();
        _version++;
    }
}
