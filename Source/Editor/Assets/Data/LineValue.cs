using System.Collections;
using System.Globalization;
using System.Text.Json;

using Straylight.Editor.Core.Data;
using Straylight.Editor.Core.Inspector;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Assets.Data;

/// <summary>
/// What a definition's lines give one other definition, as one number: 0 where no line names it. A number written there makes the
/// line; one already there keeps its line at 0, with the rest of what it says.
/// </summary>
internal sealed class LineValue : IEditableValue
{
    private readonly ObjectProperty _list;
    private readonly LineShape _shape;
    private readonly Tag _id;
    private readonly Action _changed;

    public LineValue(object definition, LineShape shape, Tag id, string label, Action changed)
    {
        _list = new ObjectProperty(definition, shape.List, changed);
        _shape = shape;
        _id = id;
        _changed = changed;
        Label = label;
    }

    public string Label { get; }

    public Type Type
    {
        get
        {
            return typeof(float);
        }
    }

    public bool CanWrite
    {
        get
        {
            return true;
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

    /// <summary>Whether a line names the definition.</summary>
    public bool HasLine
    {
        get
        {
            return FindLine() is not null;
        }
    }

    /// <summary>What the lines that name it do with their numbers, a sign for each, and in words; the number shown is the first one's.</summary>
    public void Tell(out string signs, out string words)
    {
        signs = string.Empty;
        words = string.Empty;
        IList lines = (IList)_list.Get()!;
        for (int i = 0; i < lines.Count; i++)
        {
            object line = lines[i]!;
            if (_shape.GetId(line) == _id)
            {
                signs += _shape.GetSign(line);
                words += _shape.Write(line) + "\n";
            }
        }

        words = words.TrimEnd();
    }

    /// <summary>The ids the definition's lines name, added to the list where they are not in it.</summary>
    public static void AddNamed(object definition, LineShape shape, List<Tag> into)
    {
        IList lines = (IList)shape.List.Get!(definition)!;
        for (int i = 0; i < lines.Count; i++)
        {
            Tag id = shape.GetId(lines[i]!);
            if (!id.IsNone && !into.Contains(id))
            {
                into.Add(id);
            }
        }
    }

    public TAttribute? GetAttribute<TAttribute>()
        where TAttribute : Attribute
    {
        return null;
    }

    public object? Get()
    {
        object? line = FindLine();
        if (line is null)
        {
            return 0f;
        }

        return _shape.Amount.Get!(line);
    }

    public void Set(object? value)
    {
        float amount = Convert.ToSingle(value, CultureInfo.InvariantCulture);
        object? line = FindLine();
        if (line is not null)
        {
            _shape.Amount.Set!(line, amount);
            _changed();
            return;
        }

        if (amount == 0)
        {
            return;
        }

        object made = _shape.Item.CreateObject!();
        DefinitionReference named = (DefinitionReference)_shape.Named.Get!(made)!;
        named.Id = _id;
        _shape.Amount.Set!(made, amount);
        EditableList.Add(_list, made);
    }

    public string ToJson(object? value)
    {
        return Convert.ToString(value, CultureInfo.InvariantCulture)!;
    }

    private object? FindLine()
    {
        IList lines = (IList)_list.Get()!;
        for (int i = 0; i < lines.Count; i++)
        {
            if (_shape.GetId(lines[i]!) == _id)
            {
                return lines[i];
            }
        }

        return null;
    }
}
