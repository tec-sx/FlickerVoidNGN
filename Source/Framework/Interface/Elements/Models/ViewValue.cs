using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Framework.Painting.Shapes;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Elements.Models;

/// <summary>A value on its way between a view model and its view; numbers and switches are carried without making an object of them.</summary>
public struct ViewValue
{
    /// <summary>What it is; the other fields are what that kind uses.</summary>
    public ViewValueType Type;

    /// <summary>The number, the enum's number, 1 for yes and 0 for no, or the part across.</summary>
    public double Number;

    /// <summary>The part down.</summary>
    public float Second;

    public PaintColor Color;

    /// <summary>The key of a text the player's language gives; null for words as they stand.</summary>
    public string? Key;

    /// <summary>The words, the model, the list or the object.</summary>
    public object? Object;

    /// <summary>Whether it is more than nothing: yes, a number other than 0, a text with letters, a model, a list with something in it.</summary>
    public readonly bool IsGiven
    {
        get
        {
            switch (Type)
            {
                case ViewValueType.Nothing:
                    return false;
                case ViewValueType.Switch:
                case ViewValueType.Number:
                case ViewValueType.Choice:
                    return Number != 0;
                case ViewValueType.Text:
                    return Key != null || (Object != null && Unsafe.As<string>(Object).Length > 0);
                case ViewValueType.List:
                    return ViewList.GetCount(Object) > 0;
                default:
                    return true;
            }
        }
    }

    public void Clear()
    {
        this = default;
    }

    public void Set(bool value)
    {
        this = default;
        Type = ViewValueType.Switch;
        if (value)
        {
            Number = 1;
        }
    }

    public void Set(double value)
    {
        this = default;
        Type = ViewValueType.Number;
        Number = value;
    }

    public void SetChoice(long value)
    {
        this = default;
        Type = ViewValueType.Choice;
        Number = value;
    }

    public void Set(string? value)
    {
        this = default;
        if (value != null)
        {
            Type = ViewValueType.Text;
            Object = value;
        }
    }

    public void Set(in LocalizedText value)
    {
        this = default;
        if (!value.IsEmpty)
        {
            Type = ViewValueType.Text;
            Object = value.Text;
            if (value.Key.Length > 0)
            {
                Key = value.Key;
            }
        }
    }

    public void Set(Vector2 value)
    {
        this = default;
        Type = ViewValueType.Point;
        Number = value.X;
        Second = value.Y;
    }

    public void Set(PaintColor value)
    {
        this = default;
        Type = ViewValueType.Color;
        Color = value;
    }

    public void Set(ViewModel? value)
    {
        this = default;
        if (value != null)
        {
            Type = ViewValueType.Model;
            Object = value;
        }
    }

    /// <summary>A list of view models or of texts.</summary>
    public void SetList(object? value)
    {
        this = default;
        if (value != null)
        {
            Type = ViewValueType.List;
            Object = value;
        }
    }

    public void SetObject(object? value)
    {
        this = default;
        if (value != null)
        {
            Type = ViewValueType.Object;
            Object = value;
        }
    }
}
