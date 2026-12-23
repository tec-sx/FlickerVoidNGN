using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Inspector;

/// <summary>A tag or a reference to a definition as the name a file writes for it, picked from those the game knows; no name is none.</summary>
public sealed class NamedValue : IEditableValue
{
    private readonly IEditableValue _value;
    private readonly JsonTypeInfo _json;
    private readonly INamedValues _names;

    public NamedValue(IEditableValue value, JsonTypeInfo json, INamedValues names)
    {
        _value = value;
        _json = json;
        _names = names;
    }

    public string Label
    {
        get
        {
            return _value.Label;
        }
    }

    public Type Type
    {
        get
        {
            return typeof(string);
        }
    }

    public bool CanWrite
    {
        get
        {
            return _value.CanWrite;
        }
    }

    public bool AcceptsNull
    {
        get
        {
            return true;
        }
    }

    public JsonSerializerOptions? Options
    {
        get
        {
            return null;
        }
    }

    public TAttribute? GetAttribute<TAttribute>()
        where TAttribute : Attribute
    {
        return _value.GetAttribute<TAttribute>();
    }

    public object? Get()
    {
        string json = JsonSerializer.Serialize(_value.Get(), _json);
        JsonNode? name = JsonNode.Parse(json);
        return name?.GetValue<string>();
    }

    public void Set(object? value)
    {
        string json = ToJson(value);
        object? made = JsonSerializer.Deserialize(json, _json);
        _value.Set(made);
    }

    public string ToJson(object? value)
    {
        string name = value as string ?? "";
        JsonValue node = JsonValue.Create(name);
        return node.ToJsonString();
    }

    public IReadOnlyList<string> Find()
    {
        List<string> names = new List<string>();
        _names.AddNames(names);
        names.Sort(StringComparer.Ordinal);
        return names;
    }
}
