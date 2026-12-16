using System.Text.Json.Nodes;

using Straylight.Editor.Scenes;
using Straylight.Editor.Shell;

namespace Straylight.Editor.Inspector;

/// <summary>One value of a component as the inspector shows it: a property of a JSON object, written back in place as it is edited.</summary>
public abstract class FieldItem : Bindable
{
    private readonly string _label;

    protected readonly JsonObject Owner;
    protected readonly string Key;
    protected readonly SceneDocument Document;

    protected FieldItem(JsonObject owner, string key, SceneDocument document)
    {
        Owner = owner;
        Key = key;
        Document = document;
        _label = key;
    }

    public string Label
    {
        get { return _label; }
    }

    protected void Write(JsonNode? value)
    {
        Document.BeginEdit(this);
        Owner[Key] = value;
        Document.MarkChanged();
    }
}
