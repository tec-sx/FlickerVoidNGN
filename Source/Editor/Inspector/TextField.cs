using System;
using System.Text.Json.Nodes;

using Straylight.Editor.Scenes;

namespace Straylight.Editor.Inspector;

/// <summary>A text, such as a file path or an id.</summary>
public sealed class TextField : FieldItem
{
    private string _value;

    public TextField(JsonObject owner, string key, SceneDocument document, string value)
        : base(owner, key, document)
    {
        _value = value;
    }

    public string Value
    {
        get { return _value; }
        set
        {
            if (string.Equals(value, _value, StringComparison.Ordinal))
            {
                return;
            }

            _value = value;
            Write(JsonValue.Create(value));
            Raise(nameof(Value));
        }
    }
}
