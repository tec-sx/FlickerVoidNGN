using System;

namespace Straylight.Framework.Elements.Models;

/// <summary>A property or a method of a view model that a view can name.</summary>
public readonly struct ViewProperty
{
    public readonly string Name;
    public readonly ViewValueType Type;

    /// <summary>Whether a view can set it, as a slider does.</summary>
    public readonly bool IsWritable;

    /// <summary>An enum's names and, beside them, their numbers.</summary>
    public readonly string[] Choices;
    public readonly long[] Numbers;

    public ViewProperty(string name, ViewValueType type, bool isWritable)
    {
        Name = name;
        Type = type;
        IsWritable = isWritable;
        Choices = Array.Empty<string>();
        Numbers = Array.Empty<long>();
    }

    public ViewProperty(string name, bool isWritable, string[] choices, long[] numbers)
    {
        Name = name;
        Type = ViewValueType.Choice;
        IsWritable = isWritable;
        Choices = choices;
        Numbers = numbers;
    }
}
