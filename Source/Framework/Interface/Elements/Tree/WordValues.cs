using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Tree;

/// <summary>Turns what a model says of a style into the style's own value; what it says in words is read once and remembered.</summary>
internal sealed class WordValues
{
    private readonly Dictionary<string, StyleValue>[] _read;
    private readonly ViewProblems _problems;

    public WordValues(ViewProblems problems)
    {
        _problems = problems;
        _read = new Dictionary<string, StyleValue>[(int)StylePropertyType.Trim + 1];
    }

    /// <summary>The style's value, or false where the model says nothing; what is true or false is so by whether it says anything.</summary>
    public bool TryConvert(in ViewValue value, PlanBinding binding, out StyleValue style)
    {
        style = default;
        style.Property = binding.Property;
        if (StyleProperties.IsSwitch(binding.Property))
        {
            style.Word = value.IsGiven ? (byte)1 : (byte)0;
            return true;
        }

        switch (value.Type)
        {
            case ViewValueType.Number:
                SetNumber(value, binding.Parts[0].Format, ref style);
                return true;
            case ViewValueType.Point:
                style.Number = (float)value.Number;
                style.Second = value.Second;
                style.Word = (byte)StyleSizeType.Number;
                style.SecondWord = (byte)StyleSizeType.Number;
                style.HasNumbers = true;
                return true;
            case ViewValueType.Color:
                style.HasColor = true;
                style.Color = value.Color.Packed;
                return true;
            case ViewValueType.Text:
            case ViewValueType.Choice:
                return TryRead(value, binding, ref style);
            default:
                return false;
        }
    }

    // A number is a length; one asked for as a percentage, {Share:0%}, is that part of the room.
    private static void SetNumber(in ViewValue value, string? format, ref StyleValue style)
    {
        float number = (float)value.Number;
        style.Number = number;
        style.Second = number;
        style.Third = number;
        style.Fourth = number;
        style.HasNumbers = true;
        switch (style.Property)
        {
            case StylePropertyType.Width:
            case StylePropertyType.Height:
            case StylePropertyType.Size:
                style.Word = (byte)StyleSizeType.Number;
                if (format != null && format.EndsWith('%'))
                {
                    style.Word = (byte)StyleSizeType.Percent;
                }

                style.SecondWord = style.Word;
                break;
            case StylePropertyType.Glow:
                style.Second = 0;
                style.Third = 0;
                break;
            case StylePropertyType.Sweep:
                // Degrees to go to, or a part of the sweep its style says.
                if (format != null && format.EndsWith('%'))
                {
                    style.Word = StyleEffectReader.Part;
                    break;
                }

                style.Number = 0;
                break;
            case StylePropertyType.Segments:
            case StylePropertyType.Reveal:
            case StylePropertyType.Glitch:
                // The gap and the way are its style's.
                style.HasNumbers = false;
                break;
        }
    }

    private bool TryRead(in ViewValue value, PlanBinding binding, ref StyleValue style)
    {
        string? text = Unsafe.As<string>(value.Object);
        if (text == null)
        {
            return false;
        }

        Dictionary<string, StyleValue>? known = _read[(int)binding.Property];
        if (known == null)
        {
            known = new Dictionary<string, StyleValue>(StringComparer.Ordinal);
            _read[(int)binding.Property] = known;
        }

        if (!known.TryGetValue(text, out style))
        {
            style = default;
            MarkupAttribute place = binding.Place;
            string name = StyleProperties.GetName(binding.Property);
            string words = text;
            if (value.Type == ViewValueType.Choice)
            {
                // Styles are written in small letters, an enum's names are not.
                words = text.ToLowerInvariant();
            }

            StyleDeclaration declaration = new StyleDeclaration(place.Path, name, words, place.Line, place.Column);
            try
            {
                style = StyleValueReader.Read(declaration, words);
            }
            catch (MarkupException wrong)
            {
                _problems.Add(wrong.Message);
            }

            known.Add(text, style);
        }

        return style.Property != StylePropertyType.None;
    }
}
