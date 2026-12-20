using System;
using System.Globalization;

using Straylight.Editor.Core.Cameras;

namespace Straylight.Editor.Core.Gizmos;

/// <summary>
/// The numbers typed during G, R or S, as Blender's number input: digits and a point add to the field being typed, minus negates it,
/// Backspace takes its last letter off, Tab goes on to the next field; once nothing is left typed, the mouse leads again.
/// </summary>
public sealed class TransformNumbers
{
    public const int MaxFields = 3;

    private readonly string[] _texts = new string[] { string.Empty, string.Empty, string.Empty };
    private int _field;

    /// <summary>Whether anything is typed, so the numbers set the change instead of the mouse.</summary>
    public bool IsTyping { get; private set; }

    /// <summary>The field being typed.</summary>
    public int Field
    {
        get { return _field; }
    }

    /// <summary>Takes a key for the field being typed, out of the given number of fields; false when it is no number key.</summary>
    public bool Type(ViewportKey key, int fields)
    {
        if (_field >= fields)
        {
            _field = 0;
        }

        string text = _texts[_field];
        string digit = GetDigit(key);
        if (digit.Length > 0)
        {
            _texts[_field] = text + digit;
            IsTyping = true;
            return true;
        }

        switch (key)
        {
            case ViewportKey.Period:
            case ViewportKey.NumPadPeriod:
                if (text.IndexOf('.') < 0)
                {
                    _texts[_field] = text + ".";
                }

                IsTyping = true;
                return true;
            case ViewportKey.Minus:
                if (text.StartsWith('-'))
                {
                    _texts[_field] = text.Substring(1);
                }
                else
                {
                    _texts[_field] = "-" + text;
                }

                IsTyping = HasAny();
                return true;
            case ViewportKey.Backspace:
                if (text.Length > 0)
                {
                    _texts[_field] = text.Substring(0, text.Length - 1);
                }

                IsTyping = HasAny();
                return true;
            case ViewportKey.Tab:
                _field = (_field + 1) % Math.Max(fields, 1);
                return true;
            default:
                return false;
        }
    }

    /// <summary>A field's text as typed; empty when it is not.</summary>
    public string GetText(int field)
    {
        return _texts[field];
    }

    /// <summary>Whether a field has a letter typed.</summary>
    public bool HasValue(int field)
    {
        return _texts[field].Length > 0;
    }

    /// <summary>Whether only the first field is typed, which Blender gives to every axis a scale works on.</summary>
    public bool HasOnlyFirst()
    {
        return HasValue(0) && !HasValue(1) && !HasValue(2);
    }

    /// <summary>A field's value: 0 for one that holds no number, such as a lone minus.</summary>
    public float GetValue(int field)
    {
        float value;
        if (float.TryParse(_texts[field], NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return value;
        }

        return 0;
    }

    public void Clear()
    {
        for (int index = 0; index < MaxFields; index++)
        {
            _texts[index] = string.Empty;
        }

        _field = 0;
        IsTyping = false;
    }

    private bool HasAny()
    {
        return HasValue(0) || HasValue(1) || HasValue(2);
    }

    private static string GetDigit(ViewportKey key)
    {
        switch (key)
        {
            case ViewportKey.Zero:
            case ViewportKey.NumPadZero:
                return "0";
            case ViewportKey.One:
            case ViewportKey.NumPadOne:
                return "1";
            case ViewportKey.Two:
            case ViewportKey.NumPadTwo:
                return "2";
            case ViewportKey.Three:
            case ViewportKey.NumPadThree:
                return "3";
            case ViewportKey.Four:
            case ViewportKey.NumPadFour:
                return "4";
            case ViewportKey.Five:
            case ViewportKey.NumPadFive:
                return "5";
            case ViewportKey.Six:
            case ViewportKey.NumPadSix:
                return "6";
            case ViewportKey.Seven:
            case ViewportKey.NumPadSeven:
                return "7";
            case ViewportKey.Eight:
            case ViewportKey.NumPadEight:
                return "8";
            case ViewportKey.Nine:
            case ViewportKey.NumPadNine:
                return "9";
            default:
                return string.Empty;
        }
    }
}
