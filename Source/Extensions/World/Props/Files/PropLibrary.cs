using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Props.Matter;

namespace Straylight.Extensions.Props.Files;

/// <summary>Reads each <c>.slprop</c> once; what is wrong with one is told once, one that can't be read answers null, and a changed one is read again.</summary>
public sealed class PropLibrary : IDisposable
{
    private readonly ResourceManager _resources;
    private readonly PropMatterTable _matter;
    private readonly LogCategory _log;
    private readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, PropFile?> _files = new Dictionary<string, PropFile?>(ResourcePath.Comparer);
    private readonly List<string> _problems = new List<string>();
    private int _version;

    internal PropLibrary(ResourceManager resources, PropMatterTable matter, LogCategory log)
    {
        _resources = resources;
        _matter = matter;
        _log = log;
        _resources.Changed += HandleChanged;
    }

    /// <summary>Counts the changes to prop files, so what holds one finds it again.</summary>
    public int Version
    {
        get
        {
            return _version;
        }
    }

    public PropFile? Find(string path)
    {
        PropFile? file;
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

    private PropFile? Read(string path)
    {
        if (!_resources.Exists(path))
        {
            Warn(path + " can't be found, so its props are left out.");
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
            PropFile? file = PropFile.Read(document.RootElement, path, _matter, _problems);
            for (int i = 0; i < _problems.Count; i++)
            {
                Warn(_problems[i]);
            }

            return file;
        }
        catch (Exception exception) when (exception is JsonException || exception is IOException)
        {
            Warn(path + " can't be read, so its props are left out: " + exception.Message);
            return null;
        }
    }

    private void HandleChanged(string path)
    {
        if (!path.EndsWith(PropFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _files.Remove(path);
        _warned.Clear();
        _version++;
    }
}
