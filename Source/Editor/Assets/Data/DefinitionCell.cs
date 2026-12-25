using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Assets.Data;

/// <summary>One value of a definition in the table of its kind, and the field that shows and edits it.</summary>
public sealed class DefinitionCell : ObservableObject
{
    private readonly IEditableValue _property;

    public DefinitionCell(IEditableValue property, FieldViewModel field)
    {
        _property = property;
        Field = field;
        Known = property.Get();
        Look();
    }

    public FieldViewModel Field { get; }

    public object? Value
    {
        get
        {
            return _property.Get();
        }
    }

    /// <summary>Whether its file says nothing of it, as of an attribute no line names.</summary>
    public bool IsUnsaid
    {
        get
        {
            LineValue? line = _property as LineValue;
            return line is not null && !line.HasLine;
        }
    }

    /// <summary>What its lines do with the number, a sign for each: +, × or =; empty where there is none or but one way.</summary>
    public string Signs { get; private set; } = string.Empty;

    /// <summary>The same in words, a line for each; null where no line says anything.</summary>
    public string? Words { get; private set; }

    /// <summary>The value the table last saw, by which it finds what an edit changed.</summary>
    internal object? Known { get; private set; }

    /// <summary>Takes note of the value after an edit; whether it is another.</summary>
    internal bool Follow()
    {
        object? value = Value;
        if (Equals(value, Known))
        {
            return false;
        }

        Known = value;
        Look();
        return true;
    }

    /// <summary>Takes a value written in another row.</summary>
    internal void Take(object? value)
    {
        Known = value;
        _property.Set(value);
        Field.Refresh();
        Look();
    }

    private void Look()
    {
        LineValue? line = _property as LineValue;
        if (line is null)
        {
            return;
        }

        string signs;
        string words;
        line.Tell(out signs, out words);
        Signs = signs;
        Words = null;
        if (words.Length > 0)
        {
            Words = words;
        }

        OnPropertyChanged(string.Empty);
    }

    /// <summary>Which of two values of one column comes first: numbers and choices by their order, anything else as it is written.</summary>
    public int CompareTo(DefinitionCell other)
    {
        object? mine = Value;
        object? theirs = other.Value;
        IComparable? ordered = mine as IComparable;
        if (ordered is not null && theirs is not null)
        {
            return ordered.CompareTo(theirs);
        }

        string text = _property.ToJson(mine);
        string otherText = other._property.ToJson(theirs);
        return string.Compare(text, otherText, StringComparison.OrdinalIgnoreCase);
    }
}
