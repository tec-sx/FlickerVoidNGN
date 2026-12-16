using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Editor.Scenes;

namespace Straylight.Editor.Inspector;

/// <summary>An object inside a component, such as a body's shape: its own fields, indented under its name.</summary>
public sealed class GroupField : FieldItem
{
    private readonly List<FieldItem> _fields;

    public GroupField(JsonObject owner, string key, SceneDocument document, List<FieldItem> fields)
        : base(owner, key, document)
    {
        _fields = new List<FieldItem>(fields);
    }

    public IReadOnlyList<FieldItem> Children
    {
        get { return _fields; }
    }
}
