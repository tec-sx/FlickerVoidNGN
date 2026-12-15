using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

using Straylight.Engine.Services.Resources;

namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>Reads character files laid over the files they extend, object by object: a list or a value replaces the one beneath.</summary>
public sealed class CharacterFiles
{
    private const string ExtendsProperty = "extends";

    private readonly ResourceManager _resources;

    public CharacterFiles(ResourceManager resources)
    {
        _resources = resources;
    }

    /// <summary>The character at <paramref name="path"/> with everything it extends beneath it, its problems added to the reader's.</summary>
    public CharacterFile Read(string path, AnimationReader reader)
    {
        JsonElement merged = Merge(path);
        CharacterFile file = new CharacterFile();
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
                throw new InvalidDataException("The character file " + next + " extends itself.");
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
            throw new FileNotFoundException("There is no character file " + path + ".", path);
        }

        byte[] bytes = _resources.ReadBytes(path);
        JsonElement own;
        using (JsonDocument document = AnimationJson.Parse(bytes, path))
        {
            own = document.RootElement.Clone();
        }

        if (own.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException(path + " holds no character.");
        }

        int format = AnimationJson.ReadInt(own, CharacterFile.FormatProperty, CharacterFile.CurrentFormat);
        if (format > CharacterFile.CurrentFormat)
        {
            throw new InvalidDataException(path + " is of format " + format + "; the Framework reads up to " + CharacterFile.CurrentFormat + ".");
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
