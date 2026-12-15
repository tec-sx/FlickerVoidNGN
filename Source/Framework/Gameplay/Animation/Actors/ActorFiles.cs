using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Engine.Services.Resources;

namespace Straylight.Framework.Gameplay.Animation.Actors;

/// <summary>Reads actor files laid over the files they extend, object by object: a list or a value replaces the one beneath.</summary>
public sealed class ActorFiles
{
    private const string ExtendsProperty = "extends";

    private readonly ResourceManager _resources;

    public ActorFiles(ResourceManager resources)
    {
        _resources = resources;
    }

    /// <summary>The actor at <paramref name="path"/> with everything it extends beneath it, its problems added to the reader's.</summary>
    public ActorFile Read(string path, AnimationReader reader)
    {
        JsonElement merged = Merge(path);
        ActorFile file = new ActorFile();
        file.Read(merged, reader);
        return file;
    }

    private JsonElement Merge(string path)
    {
        List<JsonElement> chain = new List<JsonElement>();
        HashSet<string> seen = new HashSet<string>(ResourcePath.Comparer);
        string? next = path;
        while (next is not null)
        {
            if (!seen.Add(next))
            {
                throw new InvalidDataException("The actor file " + next + " extends itself.");
            }

            JsonElement own = ReadOwn(next);
            chain.Add(own);
            next = GetExtends(own);
        }

        JsonElement merged = chain[chain.Count - 1];
        for (int index = chain.Count - 2; index >= 0; index--)
        {
            merged = JsonFiles.Merge(merged, chain[index]);
        }

        return merged;
    }

    private JsonElement ReadOwn(string path)
    {
        if (!_resources.Exists(path))
        {
            throw new FileNotFoundException("There is no actor file " + path + ".", path);
        }

        byte[] bytes = _resources.ReadBytes(path);
        JsonElement own;
        using (JsonDocument document = AnimationJson.Parse(bytes, path))
        {
            own = document.RootElement.Clone();
        }

        if (own.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException(path + " holds no actor.");
        }

        int format = AnimationJson.ReadInt(own, ActorFile.FormatProperty, ActorFile.CurrentFormat);
        if (format > ActorFile.CurrentFormat)
        {
            throw new InvalidDataException(path + " is of format " + format + "; the Framework reads up to " + ActorFile.CurrentFormat + ".");
        }

        return own;
    }

    private static string? GetExtends(JsonElement own)
    {
        string? extends = AnimationJson.ReadOptionalString(own, ExtendsProperty);
        if (extends is null || extends.Length == 0)
        {
            return null;
        }

        return extends;
    }
}
