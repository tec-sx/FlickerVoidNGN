using System.Text.Json;

using Straylight.Framework.Texts;

namespace Straylight.Editor.Core.Inspector;

/// <summary>The words of a text the player reads, edited in place; its key and its note stay.</summary>
public sealed class LocalizedValue : IEditableValue
{
    private readonly IEditableValue _value;

    public LocalizedValue(IEditableValue value)
    {
        _value = value;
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
            return false;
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
        LocalizedText text = GetText();
        return text.Text;
    }

    public void Set(object? value)
    {
        LocalizedText before = GetText();
        LocalizedText after = new LocalizedText(before.Key, value as string ?? "", before.Note);
        _value.Set(after);
    }

    public string ToJson(object? value)
    {
        return _value.ToJson(value);
    }

    private LocalizedText GetText()
    {
        return (LocalizedText)_value.Get()!;
    }
}
