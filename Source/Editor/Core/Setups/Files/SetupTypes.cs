using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Straylight.Editor.Core.Inspector;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Animation;
using Straylight.Framework.Animation.BlendSpaces;
using Straylight.Framework.Animation.Graphs;
using Straylight.Framework.Animation.Graphs.Nodes;
using Straylight.Framework.Animation.Logic;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Audio;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Setups.Files;

/// <summary>
/// The game's animation kinds as the setup editor reads, writes and shows them: setup and motion map files read by the
/// Framework's own readers (anything of the wrong shape makes a file unreadable), written back by <see cref="SetupWriter"/>,
/// and the metadata the editor's forms list a part's fields from.
/// </summary>
public sealed class SetupTypes
{
    private readonly SetupWriter _writer;

    public SetupTypes(AnimationTypes types, TagRegistry? tags, RuleTypes? rules)
    {
        Kinds = new SetupKinds(types);
        Tags = tags;
        if (tags is not null)
        {
            SetupTags.Use(tags);
        }

        Rules = rules;
        _writer = new SetupWriter(Kinds, tags);
        Options = CreateOptions(tags);
    }

    /// <summary>The Framework's own kinds alone, for views shown without a game.</summary>
    public SetupTypes()
        : this(new AnimationTypes(), SetupTags.Registry, null)
    {
    }

    public SetupKinds Kinds { get; }

    public TagRegistry? Tags { get; }

    public RuleTypes? Rules { get; }

    /// <summary>The metadata of the animation files' parts: each public field by its file name, with the content files a path names.</summary>
    public JsonSerializerOptions Options { get; }

    public SetupWriter Writer
    {
        get
        {
            return _writer;
        }
    }

    /// <summary>A tag's name as files and the editor write it; empty for none.</summary>
    public string GetName(Tag tag)
    {
        if (tag.IsNone || Tags is null)
        {
            return "";
        }

        return Tags.GetName(tag);
    }

    /// <summary>The tag of the name, declared when the game has none yet; none for an empty name or one that is not a tag's.</summary>
    public Tag GetTag(string name)
    {
        if (name.Length == 0 || Tags is null)
        {
            return Tag.None;
        }

        try
        {
            return Tags.Declare(name);
        }
        catch (ArgumentException)
        {
            return Tag.None;
        }
    }

    /// <summary>How the setup editor says a condition: <c>Speed &gt; 0.5</c>, a tag's name, <c>done</c>, or a rule's kind.</summary>
    public string Describe(AnimationCondition condition)
    {
        ParameterCondition? parameter = condition as ParameterCondition;
        if (parameter is not null)
        {
            string value = parameter.Value.ToString(CultureInfo.InvariantCulture);
            return parameter.Parameter + " " + ToSymbol(parameter.Compare) + " " + value;
        }

        AnimationTagCondition? tag = condition as AnimationTagCondition;
        if (tag is not null)
        {
            return GetName(tag.Tag);
        }

        if (condition is StateDoneCondition)
        {
            return "done";
        }

        JsonNode? json = _writer.Write(condition);
        JsonNode? kind = json is null ? null : json["type"];
        if (kind is null)
        {
            return "rule";
        }

        return kind.ToString();
    }

    public static string ToSymbol(CompareType compare)
    {
        if (compare == CompareType.Equal)
        {
            return "==";
        }

        if (compare == CompareType.NotEqual)
        {
            return "!=";
        }

        if (compare == CompareType.Greater)
        {
            return ">";
        }

        if (compare == CompareType.GreaterOrEqual)
        {
            return ">=";
        }

        if (compare == CompareType.Less)
        {
            return "<";
        }

        return "<=";
    }

    /// <summary>The setup the bytes hold; throws <see cref="InvalidDataException"/> when they hold anything the game can't read.</summary>
    public PoseGraphFile ReadSetup(string path, byte[] bytes)
    {
        return Read<PoseGraphFile>(path, bytes);
    }

    public MotionMapFile ReadMotionMap(string path, byte[] bytes)
    {
        return Read<MotionMapFile>(path, bytes);
    }

    /// <summary>The part of an animation file the bytes hold, its rules' parts kept to write them back as they were.</summary>
    public T Read<T>(string path, byte[] bytes)
        where T : class, IAnimationData, new()
    {
        AnimationReader reader = new AnimationReader(path, Tags, Rules, Kinds.Types);
        T file;
        using (MemoryStream stream = new MemoryStream(bytes))
        {
            file = reader.ReadFile<T>(stream);
        }

        if (reader.Problems.Count > 0)
        {
            throw new InvalidDataException(reader.Problems[0]);
        }

        JsonNode? json = JsonNode.Parse(bytes, null, JsonFiles.DocumentOptions);
        _writer.KeepOriginals(file, json);
        return file;
    }

    /// <summary>The part as the indented JSON of its file, ending in a new line.</summary>
    public byte[] Write(object file)
    {
        JsonNode? json = _writer.Write(file);
        JsonSerializerOptions options = new JsonSerializerOptions();
        options.WriteIndented = true;
        string text = json is null ? "{}" : json.ToJsonString(options);
        return Encoding.UTF8.GetBytes(text + "\n");
    }

    /// <summary>A part made anew from its JSON as written, such as a pasted node, its rules' parts kept.</summary>
    public T Copy<T>(T part)
        where T : class
    {
        JsonNode? json = _writer.Write(part);
        string text = json is null ? "{}" : json.ToJsonString();
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        object copy = ReadPart(part.GetType(), bytes);
        return (T)copy;
    }

    private object ReadPart(Type type, byte[] bytes)
    {
        AnimationReader reader = new AnimationReader("Copy", Tags, Rules, Kinds.Types);
        using JsonDocument document = JsonDocument.Parse(bytes);
        JsonElement root = document.RootElement;
        object part = Kinds.Create(type);
        IAnimationData? data = part as IAnimationData;
        GraphNode? node = part as GraphNode;
        AnimationCondition? condition = part as AnimationCondition;
        TimelineClip? clip = part as TimelineClip;
        if (data is not null)
        {
            data.Read(root, reader);
        }
        else if (node is not null)
        {
            node.Read(root, reader);
        }
        else if (condition is not null)
        {
            condition.Read(root, reader);
        }
        else if (clip is not null)
        {
            clip.Read(root, reader);
        }

        JsonNode? json = JsonNode.Parse(bytes);
        _writer.KeepOriginals(part, json);
        return part;
    }

    private static JsonSerializerOptions CreateOptions(TagRegistry? tags)
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        options.IncludeFields = true;
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.Converters.Add(new SetupValueConverter(tags));
        DefaultJsonTypeInfoResolver resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(KeepFields);
        options.TypeInfoResolver = resolver;
        options.MakeReadOnly();
        return options;
    }

    /// <summary>Leaves a part's public fields that files hold, giving those that name content files the extensions they name.</summary>
    private static void KeepFields(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object)
        {
            return;
        }

        for (int index = typeInfo.Properties.Count - 1; index >= 0; index--)
        {
            JsonPropertyInfo property = typeInfo.Properties[index];
            FieldInfo? field = property.AttributeProvider as FieldInfo;
            if (field is null || field.IsInitOnly)
            {
                typeInfo.Properties.RemoveAt(index);
                continue;
            }

            ContentFileAttribute? file = FindContentFile(field);
            if (file is not null)
            {
                property.AttributeProvider = new SetupFieldAttributes(field, file);
            }
        }
    }

    /// <summary>The content files a field names, as the old editor's forms offered them.</summary>
    private static ContentFileAttribute? FindContentFile(FieldInfo field)
    {
        Type? type = field.DeclaringType;
        if (type == typeof(ClipNode) && field.Name == "Clip")
        {
            return new ContentFileAttribute(".slclip", ".glb", ".gltf");
        }

        if (type == typeof(BlendSpaceNode) && field.Name == "BlendSpace")
        {
            return new ContentFileAttribute(BlendSpaceFile.Extension);
        }

        if (type == typeof(SoundClip) && field.Name == "Sound")
        {
            return new ContentFileAttribute(SoundDefinition.Extension);
        }

        if (type == typeof(PoseGraphFile) && field.Name == "Skeleton")
        {
            return new ContentFileAttribute(".slskeleton");
        }

        return null;
    }
}
