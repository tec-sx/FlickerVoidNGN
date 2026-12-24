namespace Straylight.Framework.Elements.Styles;

/// <summary>
/// A property's value, read: a number, four of them for sides and corners, a colour, or a word's number, and what is more than that
/// as an object (a grid's tracks, a gradient, a picture, a font's name).
/// </summary>
public struct StyleValue
{
    public StylePropertyType Property;

    /// <summary>The word chosen, of the property's own type, such as a <see cref="StyleLayoutType"/>.</summary>
    public byte Word;

    /// <summary>The second word, down, where the first is across.</summary>
    public byte SecondWord;

    /// <summary>Whether the colour is given; a line may say its widths alone.</summary>
    public bool HasColor;

    /// <summary>Whether the colour is that of the words around, as solid as the colour given.</summary>
    public bool IsOfText;

    /// <summary>Whether the numbers are given; a line may say its colour alone.</summary>
    public bool HasNumbers;

    /// <summary>Red, green, blue and how solid, a byte each, red in the lowest.</summary>
    public uint Color;

    /// <summary>The number, or the first of four: the left side, the top left corner, the part across.</summary>
    public float Number;

    /// <summary>The top side, the top right corner, the part down.</summary>
    public float Second;

    /// <summary>The right side, the bottom right corner.</summary>
    public float Third;

    /// <summary>The bottom side, the bottom left corner.</summary>
    public float Fourth;

    public object? Data;

    public StyleValue(StylePropertyType property, float number)
    {
        Property = property;
        Word = 0;
        SecondWord = 0;
        HasColor = false;
        IsOfText = false;
        HasNumbers = true;
        Color = 0;
        Number = number;
        Second = number;
        Third = number;
        Fourth = number;
        Data = null;
    }
}
