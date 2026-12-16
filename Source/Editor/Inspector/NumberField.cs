using System.Text.Json.Nodes;

using Straylight.Editor.Scenes;

namespace Straylight.Editor.Inspector;

/// <summary>A number.</summary>
public sealed class NumberField : FieldItem
{
    private double _value;

    public NumberField(JsonObject owner, string key, SceneDocument document, double value)
        : base(owner, key, document)
    {
        _value = value;
    }

    public double Value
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
