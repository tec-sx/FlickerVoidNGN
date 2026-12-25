using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

using Straylight.Editor.Core.Inspector;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Acts;

/// <summary>What the version shown asks of whoever takes a role, as the conditions a list of rules edits.</summary>
internal sealed class ActWhenValue : IEditableValue
{
    private readonly ActEditorViewModel _editor;
    private readonly string _role;

    public ActWhenValue(ActEditorViewModel editor, string role, JsonSerializerOptions options)
    {
        _editor = editor;
        _role = role;
        Options = options;
    }

    public string Label
    {
        get { return "When"; }
    }

    public Type Type
    {
        get { return typeof(ConditionSet); }
    }

    public bool CanWrite
    {
        get { return true; }
    }

    public bool AcceptsNull
    {
        get { return false; }
    }

    public JsonSerializerOptions? Options { get; }

    public TAttribute? GetAttribute<TAttribute>()
        where TAttribute : Attribute
    {
        return null;
    }

    /// <summary>As the file has them, null for none.</summary>
    public object? Get()
    {
        return _editor.ReadWhen(_role);
    }

    public void Set(object? value)
    {
        JsonTypeInfo info = Options!.GetTypeInfo(Type);
        string json = JsonSerializer.Serialize(value, info);
        JsonNode? node = JsonNode.Parse(json);
        _editor.WriteWhen(_role, node);
    }

    public string ToJson(object? value)
    {
        JsonNode node = (JsonNode)value!;
        return node.ToJsonString();
    }
}
