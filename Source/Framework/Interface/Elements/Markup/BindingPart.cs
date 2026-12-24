using System;

namespace Straylight.Framework.Elements.Markup;

/// <summary>A piece of an attribute's value: words as they stand, or the view model's value named between braces.</summary>
public sealed class BindingPart
{
    /// <summary>The words as they stand; null for a value between braces.</summary>
    public readonly string? Words;

    /// <summary>The names from the model to the value, <c>Prompt.Title</c>; empty for the item itself, <c>{.}</c>.</summary>
    public readonly string[] Names;

    /// <summary>The name of the component's own parameter the value begins at, <c>{$label}</c>, or null.</summary>
    public readonly string? Parameter;

    /// <summary>How many lists outward the names begin, <c>{^Zoom}</c>.</summary>
    public readonly int Outward;

    public readonly BindingTestType Test;

    /// <summary>What the test compares with.</summary>
    public readonly string? Compared;

    /// <summary>How a number is written, <c>{Speed:0.0}</c>, or null.</summary>
    public readonly string? Format;

    /// <summary>Where in the attribute's value it begins, counted from 0.</summary>
    public readonly int Start;

    public BindingPart(string words, int start)
    {
        Words = words;
        Names = Array.Empty<string>();
        Start = start;
    }

    public BindingPart(string[] names, string? parameter, int outward, BindingTestType test, string? compared, string? format, int start)
    {
        Names = names;
        Parameter = parameter;
        Outward = outward;
        Test = test;
        Compared = compared;
        Format = format;
        Start = start;
    }

    public bool IsBinding
    {
        get
        {
            return Words == null;
        }
    }
}
