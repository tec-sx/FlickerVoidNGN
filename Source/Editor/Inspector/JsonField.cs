using System;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Scenes;

namespace Straylight.Editor.Inspector;

/// <summary>A value with no field of its own, such as a list of tags, edited as its JSON text; text that is no JSON is kept out of the file.</summary>
public sealed class JsonField : FieldItem
{
    private string _text;
    private bool _isValid = true;

    public JsonField(JsonObject owner, string key, SceneDocument document, string text)
        : base(owner, key, document)
    {
        _text = text;
    }

    public bool IsValid
    {
        get { return _isValid; }
    }

    public string Text
    {
        get { return _text; }
        set
        {
            if (string.Equals(value, _text, StringComparison.Ordinal))
            {
                return;
            }

            _text = value;
            Raise(nameof(Text));
            JsonNode? node;
            try
            {
                node = JsonNode.Parse(value);
            }
            catch (JsonException)
            {
                SetValid(false);
                return;
            }

            SetValid(true);
            Write(node);
        }
    }

    private void SetValid(bool valid)
    {
        if (valid == _isValid)
        {
            return;
        }

        _isValid = valid;
        Raise(nameof(IsValid));
    }
}
