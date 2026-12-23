using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Reading;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Rules;

/// <summary>
/// Every definition, by kind and by its tag. A kit declares its kinds of definition, each a class derived from
/// <see cref="Definition"/> read by its generated JSON, with the name files give in <c>"type"</c> and perhaps an extension of
/// its own (<c>.slitem</c>), whose files need no type. <see cref="LoadFolder"/> reads every <c>.sldata</c> file and every file of
/// a kind's extension under a folder, then finds the <see cref="DefinitionRef{T}"/> they hold and lets each definition work out
/// what it derives (<see cref="Definition.OnLoaded"/>). <see cref="GetSchema"/> gives a kind's JSON schema for editors.
/// Pattern: Registry.
/// </summary>
public sealed class DefinitionLibrary
{
    public const string Extension = ".sldata";

    private readonly ResourceManager? _resources;
    private readonly Dictionary<string, Kind> _byName = new Dictionary<string, Kind>(StringComparer.Ordinal);
    private readonly Dictionary<string, Kind> _byExtension = new Dictionary<string, Kind>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Type, Kind> _byType = new Dictionary<Type, Kind>();
    private readonly Dictionary<Type, Kind> _byReference = new Dictionary<Type, Kind>();
    private readonly Dictionary<Type, JsonConverter> _references = new Dictionary<Type, JsonConverter>();
    private readonly Dictionary<Tag, Definition> _byId = new Dictionary<Tag, Definition>();
    private readonly List<DefinitionReference> _pending = new List<DefinitionReference>();
    private readonly List<Definition> _loaded = new List<Definition>();
    private readonly List<string> _problems = new List<string>();
    private TagRegistry? _tags;
    private bool _resolved;

    /// <summary>The file being read, for what is told of it.</summary>
    private string _file = "a text";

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

    /// <summary>Tells what a definition found wrong in itself once loaded (<see cref="Definition.OnLoaded"/>), with its file.</summary>
    public void Tell(Definition definition, string text)
    {
        _problems.Add(definition.File + ": " + text);
    }

    /// <summary>What the last loads found wrong, such as a reference to no definition; a line each.</summary>
    public IReadOnlyList<string> Problems
    {
        get
        {
            return _problems;
        }
    }

    public void RegisterKind<T>(string type, JsonTypeInfo<T> json) where T : Definition
    {
        RegisterKind(type, json, null);
    }

    /// <summary>Declares a kind; with an extension (<c>.slitem</c>), files of it are of this kind and need no <c>"type"</c>.</summary>
    public void RegisterKind<T>(string type, JsonTypeInfo<T> json, string? extension) where T : Definition
    {
        Kind<T> kind = new Kind<T>(type, json, extension);
        if (!_byName.TryAdd(type, kind))
        {
            throw new InvalidOperationException("The definition kind '" + type + "' was declared twice.");
        }

        if (extension is not null)
        {
            if (!extension.StartsWith('.') || string.Equals(extension, Extension, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("'" + extension + "' is not an extension of a kind's own.", nameof(extension));
            }

            if (!_byExtension.TryAdd(extension, kind))
            {
                throw new InvalidOperationException("The extension '" + extension + "' was given to two kinds.");
            }
        }

        _byType.Add(typeof(T), kind);
        _byReference.Add(typeof(DefinitionRef<T>), kind);
        Declare<T>();
    }

    /// <summary>
    /// Says that definitions of the type will come. A kind declares itself as it is registered; one that refers to its own kind or to
    /// one registered after it needs this first, before its JSON code is asked for.
    /// </summary>
    public void Declare<T>() where T : Definition
    {
        if (!_references.ContainsKey(typeof(DefinitionRef<T>)))
        {
            _references.Add(typeof(DefinitionRef<T>), new DefinitionRefConverter<T>(this));
        }
    }

    /// <summary>The names of the declared kinds, as files give them in <c>"type"</c>.</summary>
    public IReadOnlyCollection<string> KindNames
    {
        get
        {
            return _byName.Keys;
        }
    }

    /// <summary>The kind whose own extension this is; null for <c>.sldata</c> and for one no kind claimed.</summary>
    public string? FindKindByExtension(string extension)
    {
        Kind? kind;
        if (_byExtension.TryGetValue(extension, out kind))
        {
            return kind.Name;
        }

        return null;
    }

    /// <summary>
    /// Every <c>.sldata</c> file under the folder whose <c>"type"</c> is a declared kind and every file of a kind's extension,
    /// then their references found and what they derive worked out; returns how many were kept. A file that can't be read is a problem
    /// told with its name, and is left out.
    /// </summary>
    public int LoadFolder(string path)
    {
        if (_resources == null)
        {
            throw new InvalidOperationException("This library was made without a resource manager.");
        }

        _resolved = false;

        int kept = 0;
        string[] files = _resources.List(path, "*" + Extension);
        for (int i = 0; i < files.Length; i++)
        {
            if (ReadFile(_resources, files[i], null) is not null)
            {
                kept++;
            }
        }

        foreach (KeyValuePair<string, Kind> pair in _byExtension)
        {
            string[] own = _resources.List(path, "*" + pair.Key);
            for (int i = 0; i < own.Length; i++)
            {
                if (ReadFile(_resources, own[i], pair.Value.Name) is not null)
                {
                    kept++;
                }
            }
        }

        Resolve();
        return kept;
    }

    private Definition? ReadFile(ResourceManager resources, string path, string? kindName)
    {
        string json = resources.ReadText(path);
        _file = path;
        try
        {
            return Read(json, kindName);
        }
        catch (Exception exception) when (RuleTypes.IsDataFault(exception))
        {
            _problems.Add(path + " is left out: " + exception.Message);
            return null;
        }
        finally
        {
            _file = "a text";
        }
    }

    /// <summary>One definition from its file's text; null when its kind was not declared, as when a kit is absent.</summary>
    public Definition? Read(string json)
    {
        return Read(json, null);
    }

    /// <summary>One definition of the kind named, or of its <c>"type"</c> when none is; null when that kind was not declared; with neither it throws.</summary>
    public Definition? Read(string json, string? kindName)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        FieldReader fields = FieldReader.ForFile(root, _file, _problems);
        string? name = fields.Text("type"u8, string.Empty);
        if (kindName is not null)
        {
            name = kindName;
        }
        else if (name.Length == 0)
        {
            throw new JsonException("it names no kind in \"type\".");
        }

        Kind? kind;
        if (!_byName.TryGetValue(name, out kind))
        {
            string unknown = "The definition kind '" + name + "' was not declared by any module, so its files are left out.";
            if (!_problems.Contains(unknown))
            {
                _problems.Add(unknown);
            }

            return null;
        }

        Definition definition = kind.Read(fields);
        if (definition.Id.IsNone)
        {
            throw new JsonException("A definition of kind '" + name + "' has no id.");
        }

        definition.File = _file;
        if (!_byId.TryAdd(definition.Id, definition))
        {
            throw new InvalidOperationException("its id " + root.GetProperty("id").GetRawText() + " is the one of " + _byId[definition.Id].File + " too.");
        }

        kind.Add(definition);
        _loaded.Add(definition);
        fields.TellUnread();
        return definition;
    }

    /// <summary>Finds the references read since the last time, then lets each definition read since work out what it derives.</summary>
    public void Resolve()
    {
        for (int i = 0; i < _pending.Count; i++)
        {
            DefinitionReference reference = _pending[i];
            if (!reference.Resolve(this))
            {
                _problems.Add(reference.File + ": a definition names '" + GetRefName(reference) + "', which no definition of its kind is.");
            }
        }

        _pending.Clear();
        _resolved = true;
        for (int i = 0; i < _loaded.Count; i++)
        {
            _loaded[i].OnLoaded(this);
        }

        _loaded.Clear();
    }

    /// <summary>Throws when there is no definition of that kind with that tag.</summary>
    public T Get<T>(Tag id) where T : Definition
    {
        T? definition;
        if (!TryGet(id, out definition))
        {
            throw new KeyNotFoundException("No definition of that kind has that id.");
        }

        return definition!;
    }

    public bool TryGet<T>(Tag id, out T? definition) where T : Definition
    {
        Definition? found;
        if (_byId.TryGetValue(id, out found))
        {
            T? typed = found as T;
            if (typed is not null)
            {
                definition = typed;
                return true;
            }
        }

        definition = null;
        return false;
    }

    /// <summary>How files of the declared kind are read and written, as tools edit them; null when the kind was not declared.</summary>
    public JsonTypeInfo? GetJson(string type)
    {
        Kind? kind;
        if (_byName.TryGetValue(type, out kind))
        {
            return kind.Json;
        }

        return null;
    }

    /// <summary>
    /// The JSON schema of the declared kind's files, for editors to check and complete them: tags are texts marked <c>x-tag</c>, a
    /// reference names its kind in <c>x-definition</c>, <see cref="EditRangeAttribute"/> gives <c>minimum</c> and <c>maximum</c>,
    /// <see cref="EditFileAttribute"/> the extensions in <c>x-file</c>. Null when the kind was not declared.
    /// </summary>
    public string? GetSchema(string type)
    {
        Kind? kind;
        if (!_byName.TryGetValue(type, out kind))
        {
            return null;
        }

        // The exporter's options take their transform only as they are made.
        JsonSchemaExporterOptions exporter = new JsonSchemaExporterOptions { TransformSchemaNode = Describe };
        JsonNode schema = kind.Json.GetJsonSchemaAsNode(exporter);
        JsonObject? root = schema as JsonObject;
        if (root is not null)
        {
            root["title"] = type;
            JsonObject? properties = root["properties"] as JsonObject;
            if (properties is not null && kind.Extension is null)
            {
                JsonObject typeField = new JsonObject();
                typeField["const"] = type;
                properties["type"] = typeField;
            }
        }

        return schema.ToJsonString();
    }

    /// <summary>Finds what a reference names, for a definition read or changed beside the library, as an editor does; false when there is none.</summary>
    public bool Find(DefinitionReference reference)
    {
        return reference.Resolve(this);
    }

    /// <summary>Adds every definition of the kind named as in its files (<c>"type"</c>), in the order they were read.</summary>
    public void FindAll(string type, List<Definition> into)
    {
        Kind? kind;
        if (_byName.TryGetValue(type, out kind))
        {
            kind.AddTo(into);
        }
    }

    /// <summary>Every definition of the kind, in the order they were read.</summary>
    public ReadOnlySpan<T> All<T>() where T : Definition
    {
        Kind? kind;
        if (_byType.TryGetValue(typeof(T), out kind))
        {
            Kind<T> typed = (Kind<T>)kind;
            return typed.Items;
        }

        return ReadOnlySpan<T>.Empty;
    }

    internal JsonConverter? FindReferenceConverter(Type type, TagRegistry tags)
    {
        JsonConverter? converter;
        if (_references.TryGetValue(type, out converter))
        {
            _tags = tags;
        }

        return converter;
    }

    internal TagRegistry Tags
    {
        get
        {
            return _tags!;
        }
    }

    /// <summary>A reference just read: found with the rest at the next <see cref="Resolve"/>, or at once in a file read after the data (a flow graph, a scene).</summary>
    internal void AddPending(DefinitionReference reference)
    {
        if (!_resolved)
        {
            reference.File = _file;
            _pending.Add(reference);
            return;
        }

        if (!reference.Resolve(this))
        {
            throw new System.Text.Json.JsonException("The file names '" + GetRefName(reference) + "', which no definition of its kind is.");
        }
    }

    private string GetRefName(DefinitionReference reference)
    {
        if (_tags is not null)
        {
            return _tags.GetName(reference.Id);
        }

        return "a tag of number " + reference.Id.Index.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private JsonNode Describe(JsonSchemaExporterContext context, JsonNode schema)
    {
        Type type = context.TypeInfo.Type;
        JsonNode described = schema;
        Kind? referenced;
        if (type == typeof(Tag))
        {
            JsonObject tag = new JsonObject();
            tag["type"] = "string";
            tag["x-tag"] = true;
            described = tag;
        }
        else if (type == typeof(LocalizedText))
        {
            JsonObject text = new JsonObject();
            text["type"] = "object";
            JsonObject fields = new JsonObject();
            fields["key"] = MakeType("string");
            fields["text"] = MakeType("string");
            fields["note"] = MakeType("string");
            text["properties"] = fields;
            described = text;
        }
        else if (type == typeof(ConditionSet) || type == typeof(EffectList))
        {
            described = MakeType("array");
        }
        else if (type == typeof(Requirement))
        {
            described = MakeType("object");
        }
        else if (_byReference.TryGetValue(type, out referenced))
        {
            JsonObject reference = new JsonObject();
            reference["type"] = "string";
            reference["x-definition"] = referenced.Name;
            described = reference;
        }
        else if (type.IsArray)
        {
            Type? element = type.GetElementType();
            JsonObject? array = schema as JsonObject;
            Kind? listed;
            if (element is not null && array is not null && _byReference.TryGetValue(element, out listed))
            {
                JsonObject item = new JsonObject();
                item["type"] = "string";
                item["x-definition"] = listed.Name;
                array["items"] = item;
            }
        }

        ICustomAttributeProvider? attributes = null;
        if (context.PropertyInfo is not null)
        {
            attributes = context.PropertyInfo.AttributeProvider;
        }

        JsonObject? fieldSchema = described as JsonObject;
        if (attributes is null || fieldSchema is null)
        {
            return described;
        }

        object[] ranges = attributes.GetCustomAttributes(typeof(EditRangeAttribute), false);
        if (ranges.Length > 0)
        {
            EditRangeAttribute range = (EditRangeAttribute)ranges[0];
            fieldSchema["minimum"] = range.Minimum;
            fieldSchema["maximum"] = range.Maximum;
        }

        object[] files = attributes.GetCustomAttributes(typeof(EditFileAttribute), false);
        if (files.Length > 0)
        {
            EditFileAttribute file = (EditFileAttribute)files[0];
            fieldSchema["x-file"] = string.Join(";", file.Extensions);
        }

        return fieldSchema;
    }

    private static JsonObject MakeType(string type)
    {
        JsonObject node = new JsonObject();
        node["type"] = type;
        return node;
    }

    private abstract class Kind
    {
        protected Kind(string name, string? extension)
        {
            Name = name;
            Extension = extension;
        }

        public string Name { get; }

        public string? Extension { get; }

        public abstract JsonTypeInfo Json { get; }

        public abstract Definition Read(FieldReader fields);

        public abstract void Add(Definition definition);

        public abstract void AddTo(List<Definition> into);
    }

    private sealed class Kind<T> : Kind where T : Definition
    {
        private readonly JsonTypeInfo<T> _json;
        private T[] _items = new T[16];
        private int _count;

        public Kind(string name, JsonTypeInfo<T> json, string? extension)
            : base(name, extension)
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

        public override Definition Read(FieldReader fields)
        {
            return fields.Read(_json);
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

        public override void AddTo(List<Definition> into)
        {
            for (int i = 0; i < _count; i++)
            {
                into.Add(_items[i]);
            }
        }
    }
}
