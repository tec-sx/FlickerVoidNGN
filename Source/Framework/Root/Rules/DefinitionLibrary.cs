using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Straylight.Engine.Services.Resources;

namespace Straylight.Framework.Rules;

/// <summary>
/// Every definition, by kind and by its tag. A kit declares its kinds of definition with the name files give in <c>"type"</c>;
/// <see cref="LoadFolder"/> reads every <c>.sldata</c> file under a folder and keeps those of declared kinds. Pattern: Registry.
/// </summary>
public sealed class DefinitionLibrary
{
    public const string Extension = ".sldata";

    private readonly ResourceManager? _resources;
    private readonly Dictionary<string, Kind> _byName = new Dictionary<string, Kind>(StringComparer.Ordinal);
    private readonly Dictionary<Type, Kind> _byType = new Dictionary<Type, Kind>();
    private readonly Dictionary<Tag, Definition> _byId = new Dictionary<Tag, Definition>();

    public DefinitionLibrary(ResourceManager? resources)
    {
        _resources = resources;
    }

    public int Count
    {
        get
        {
            return _byId.Count;
        }
    }

    public void RegisterKind<T>(string type, JsonTypeInfo<T> json) where T : Definition
    {
        Kind<T> kind = new Kind<T>(json);
        if (!_byName.TryAdd(type, kind))
        {
            throw new InvalidOperationException("The definition kind '" + type + "' was declared twice.");
        }

        _byType.Add(typeof(T), kind);
    }

    /// <summary>Every <c>.sldata</c> file under the folder whose <c>"type"</c> is a declared kind; returns how many were kept.</summary>
    public int LoadFolder(string path)
    {
        if (_resources == null)
        {
            throw new InvalidOperationException("This library was made without a resource manager.");
        }

        string[] files = _resources.List(path, "*" + Extension);
        int kept = 0;
        for (int i = 0; i < files.Length; i++)
        {
            string json = _resources.ReadText(files[i]);
            if (Read(json) != null)
            {
                kept++;
            }
        }

        return kept;
    }

    /// <summary>One definition from its file's text; null when its kind was not declared, as when a kit is absent.</summary>
    public Definition? Read(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (!root.TryGetProperty("type", out JsonElement type))
        {
            return null;
        }

        string? name = type.GetString();
        if (name == null || !_byName.TryGetValue(name, out Kind? kind))
        {
            return null;
        }

        Definition definition = kind.Read(root);
        if (definition.Id.IsNone)
        {
            throw new JsonException("A definition of kind '" + name + "' has no id.");
        }

        if (!_byId.TryAdd(definition.Id, definition))
        {
            throw new InvalidOperationException("Two definitions share one id.");
        }

        kind.Add(definition);
        return definition;
    }

    /// <summary>Throws when there is no definition of that kind with that tag.</summary>
    public T Get<T>(Tag id) where T : Definition
    {
        if (!TryGet(id, out T? definition))
        {
            throw new KeyNotFoundException("No definition of that kind has that id.");
        }

        return definition!;
    }

    public bool TryGet<T>(Tag id, out T? definition) where T : Definition
    {
        if (_byId.TryGetValue(id, out Definition? found) && found is T typed)
        {
            definition = typed;
            return true;
        }

        definition = null;
        return false;
    }

    /// <summary>How files of the declared kind are read and written, as tools edit them; null when the kind was not declared.</summary>
    public JsonTypeInfo? GetJson(string type)
    {
        if (_byName.TryGetValue(type, out Kind? kind))
        {
            return kind.Json;
        }

        return null;
    }

    /// <summary>Every definition of the kind, in the order they were read.</summary>
    public ReadOnlySpan<T> All<T>() where T : Definition
    {
        if (_byType.TryGetValue(typeof(T), out Kind? kind))
        {
            Kind<T> typed = (Kind<T>)kind;
            return typed.Items;
        }

        return ReadOnlySpan<T>.Empty;
    }

    private abstract class Kind
    {
        public abstract JsonTypeInfo Json { get; }

        public abstract Definition Read(JsonElement data);

        public abstract void Add(Definition definition);
    }

    private sealed class Kind<T> : Kind where T : Definition
    {
        private readonly JsonTypeInfo<T> _json;
        private T[] _items = new T[16];
        private int _count;

        public Kind(JsonTypeInfo<T> json)
        {
            _json = json;
        }

        public override JsonTypeInfo Json
        {
            get
            {
                return _json;
            }
        }

        public ReadOnlySpan<T> Items
        {
            get
            {
                return new ReadOnlySpan<T>(_items, 0, _count);
            }
        }

        public override Definition Read(JsonElement data)
        {
            T? definition = data.Deserialize(_json);
            if (definition == null)
            {
                throw new JsonException("A definition was written as null.");
            }

            return definition;
        }

        public override void Add(Definition definition)
        {
            if (_count == _items.Length)
            {
                Array.Resize(ref _items, _count * 2);
            }

            _items[_count] = (T)definition;
            _count++;
        }
    }
}
