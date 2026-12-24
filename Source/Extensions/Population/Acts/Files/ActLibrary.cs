using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Animation;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Acts.Files;

/// <summary>Reads each <c>.slact</c> once; what is wrong with one is told once, one that can't be read answers null, and a changed one is read again.</summary>
public sealed class ActLibrary : IDisposable
{
    private readonly ResourceManager _resources;
    private readonly AnimationLibrary _animations;
    private readonly RuleTypes _rules;
    private readonly LogCategory _log;
    private readonly Dictionary<string, ActFile?> _files = new Dictionary<string, ActFile?>(ResourcePath.Comparer);
    private readonly List<string> _problems = new List<string>();

    internal ActLibrary(ResourceManager resources, AnimationLibrary animations, RuleTypes rules, LogCategory log)
    {
        _resources = resources;
        _animations = animations;
        _rules = rules;
        _log = log;
        _resources.Changed += HandleChanged;
    }

    public ActFile? Find(string path)
    {
        ActFile? file;
        if (!_files.TryGetValue(path, out file))
        {
            file = Read(path);
            _files[path] = file;
        }

        return file;
    }

    /// <summary>An act from the data of a file a tool edits, what is wrong with it added to the problems instead of told; null for one nobody can play.</summary>
    public ActFile? Read(JsonElement data, string path, List<string> problems)
    {
        AnimationReader reader = _animations.CreateReader(path);
        ActFile? file = ActFileReader.Read(data, path, _rules, reader, problems);
        if (file is not null)
        {
            ActCheck.Find(file, problems);
        }

        return file;
    }

    /// <summary>The fields each kind of need takes in a version of the act, by its name, for tools.</summary>
    public Dictionary<string, RuleForm> ReadNeedForms(ActFile file)
    {
        ActNeedReader reader = new ActNeedReader(file, _rules.Tags);
        return reader.ReadForms();
    }

    public void Dispose()
    {
        _resources.Changed -= HandleChanged;
    }

    /// <summary>Tells what is likely a slip in an act that was read, for a check of all the content.</summary>
    internal void Check(string path)
    {
        ActFile? file = Find(path);
        if (file is null)
        {
            return;
        }

        _problems.Clear();
        ActCheck.Find(file, _problems);
        TellProblems();
    }

    private ActFile? Read(string path)
    {
        if (!_resources.Exists(path))
        {
            _log.Write(LogLevel.Warning, path + " can't be found, so nobody plays it.");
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
            AnimationReader reader = _animations.CreateReader(path);
            ActFile? file = ActFileReader.Read(document.RootElement, path, _rules, reader, _problems);
            TellProblems();
            return file;
        }
        catch (Exception exception) when (exception is JsonException || exception is IOException)
        {
            _log.Write(LogLevel.Warning, path + " can't be read, so nobody plays it: " + exception.Message);
            return null;
        }
    }

    private void TellProblems()
    {
        for (int i = 0; i < _problems.Count; i++)
        {
            _log.Write(LogLevel.Warning, _problems[i]);
        }
    }

    private void HandleChanged(string path)
    {
        if (path.EndsWith(ActFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            _files.Remove(path);
        }
    }
}
