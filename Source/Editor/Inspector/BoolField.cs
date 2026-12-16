using System.Text.Json.Nodes;

using Straylight.Editor.Scenes;

namespace Straylight.Editor.Inspector;

/// <summary>A switch.</summary>
public sealed class BoolField : FieldItem
{
    private bool _value;

    public BoolField(JsonObject owner, string key, SceneDocument document, bool value)
        : base(owner, key, document)
    {
        _value = value;
    }

    public bool Value
    {
        get { return _value; }
        set
        {
            if (value == _value)
            {
                return;
            }

            _value = value;
            Write(JsonValue.Create(value));
            Raise(nameof(Value));
        }
    }
}
