using System;
using System.Collections.Generic;
using System.Globalization;

namespace Straylight.Engine.Services.Configuration;

/// <summary>
/// A named value of one of five kinds: a switch, a whole number, a number, a text, or one of a list of choices. The console, the
/// settings files and the owner all see this one object. The owner copies the value into a field of its own when it changes; frame
/// code reads that field, never the variable.
/// </summary>
public sealed class ConfigVariable
{
    private static readonly string[] TrueWords = { "1", "on", "true", "yes" };
    private static readonly string[] FalseWords = { "0", "off", "false", "no" };

    public readonly string Name;
    public readonly string Help;
    public readonly ConfigValueKind Kind;

    /// <summary>False for debug views and other passing switches, which settings files never keep.</summary>
    public readonly bool Saved;

    /// <summary>The names a choice takes, such as an enum's; empty for other kinds.</summary>
    public readonly string[] Choices;

    private readonly int[] _choiceValues;
    private readonly int _defaultInteger;
    private readonly float _defaultNumber;
    private readonly string _defaultText;
    private int _integer;
    private float _number;
    private string _text;

    private ConfigVariable(string name, string help, ConfigValueKind kind, bool saved, string[] choices, int[] choiceValues, int integer, float number, string text)
    {
        Name = name;
        Help = help;
        Kind = kind;
        Saved = saved;
        Choices = choices;
        _choiceValues = choiceValues;
        _defaultInteger = integer;
        _defaultNumber = number;
        _defaultText = text;
        _integer = integer;
        _number = number;
        _text = text;
    }

    /// <summary>Raised when the value changes; its owner copies the new value into its own field here.</summary>
    public event Action<ConfigVariable>? Changed;

    /// <summary>A switch's value.</summary>
    public bool Boolean
    {
        get
        {
            return _integer != 0;
        }
    }

    /// <summary>A whole number's value, or the number of the chosen enum value for a choice, which its owner casts back.</summary>
    public int Integer => _integer;

    public float Number => _number;

    /// <summary>The value as the console shows it and a settings file holds it.</summary>
    public string Text => _text;

    public string DefaultText => _defaultText;

    public bool IsDefault
    {
        get
        {
            if (Kind == ConfigValueKind.Text)
            {
                return string.Equals(_text, _defaultText, StringComparison.Ordinal);
            }

            if (Kind == ConfigValueKind.Number)
            {
                return _number == _defaultNumber;
            }

            return _integer == _defaultInteger;
        }
    }

    internal ConfigurationManager? Owner { get; set; }

    public static ConfigVariable CreateBoolean(string name, string help, bool value, bool saved = true)
    {
        int integer = 0;
        if (value)
        {
            integer = 1;
        }

        string text = FormatBoolean(value);
        return new ConfigVariable(name, help, ConfigValueKind.Boolean, saved, Array.Empty<string>(), Array.Empty<int>(), integer, 0, text);
    }

    public static ConfigVariable CreateInteger(string name, string help, int value, bool saved = true)
    {
        string text = value.ToString(CultureInfo.InvariantCulture);
        return new ConfigVariable(name, help, ConfigValueKind.Integer, saved, Array.Empty<string>(), Array.Empty<int>(), value, 0, text);
    }

    public static ConfigVariable CreateNumber(string name, string help, float value, bool saved = true)
    {
        string text = value.ToString(CultureInfo.InvariantCulture);
        return new ConfigVariable(name, help, ConfigValueKind.Number, saved, Array.Empty<string>(), Array.Empty<int>(), 0, value, text);
    }

    public static ConfigVariable CreateText(string name, string help, string value, bool saved = true)
    {
        return new ConfigVariable(name, help, ConfigValueKind.Text, saved, Array.Empty<string>(), Array.Empty<int>(), 0, 0, value);
    }

    /// <summary>A choice among an enum's names, taken ignoring case and never as numbers; it reads as the chosen value's number.</summary>
    public static ConfigVariable CreateChoice<T>(string name, string help, T value, bool saved = true)
        where T : struct, Enum
    {
        string[] names = Enum.GetNames<T>();
        T[] values = Enum.GetValues<T>();
        int[] numbers = new int[values.Length];
        int chosen = 0;
        for (int index = 0; index < values.Length; index++)
        {
            numbers[index] = Convert.ToInt32(values[index], CultureInfo.InvariantCulture);
            if (EqualityComparer<T>.Default.Equals(values[index], value))
            {
                chosen = index;
            }
        }

        return new ConfigVariable(name, help, ConfigValueKind.Choice, saved, names, numbers, numbers[chosen], 0, names[chosen]);
    }

    public void Set(bool value)
    {
        CheckKind(ConfigValueKind.Boolean);
        int integer = 0;
        if (value)
        {
            integer = 1;
        }

        if (integer == _integer)
        {
            return;
        }

        _integer = integer;
        _text = FormatBoolean(value);
        RaiseChanged();
    }

    /// <summary>Sets a whole number, or a choice by its enum value's number.</summary>
    public void Set(int value)
    {
        if (Kind == ConfigValueKind.Choice)
        {
            int index = Array.IndexOf(_choiceValues, value);
            if (index < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, Name + " has no choice with that number.");
            }

            SetChoice(index);
            return;
        }

        CheckKind(ConfigValueKind.Integer);
        if (value == _integer)
        {
            return;
        }

        _integer = value;
        _text = value.ToString(CultureInfo.InvariantCulture);
        RaiseChanged();
    }

    public void Set(float value)
    {
        CheckKind(ConfigValueKind.Number);
        if (value == _number)
        {
            return;
        }

        _number = value;
        _text = value.ToString(CultureInfo.InvariantCulture);
        RaiseChanged();
    }

    public void Set(string value)
    {
        CheckKind(ConfigValueKind.Text);
        if (string.Equals(value, _text, StringComparison.Ordinal))
        {
            return;
        }

        _text = value;
        RaiseChanged();
    }

    /// <summary>Sets the value from typed text; false, leaving it as it was, when the text is not a value of this variable.</summary>
    public bool TrySet(string text)
    {
        switch (Kind)
        {
            case ConfigValueKind.Boolean:
                if (IsWord(text, TrueWords))
                {
                    Set(true);
                    return true;
                }

                if (IsWord(text, FalseWords))
                {
                    Set(false);
                    return true;
                }

                return false;
            case ConfigValueKind.Integer:
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int integer))
                {
                    Set(integer);
                    return true;
                }

                return false;
            case ConfigValueKind.Number:
                if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number))
                {
                    Set(number);
                    return true;
                }

                return false;
            case ConfigValueKind.Choice:
                for (int index = 0; index < Choices.Length; index++)
                {
                    if (string.Equals(Choices[index], text, StringComparison.OrdinalIgnoreCase))
                    {
                        SetChoice(index);
                        return true;
                    }
                }

                return false;
            default:
                Set(text);
                return true;
        }
    }

    public void Reset()
    {
        switch (Kind)
        {
            case ConfigValueKind.Boolean:
                Set(_defaultInteger != 0);
                break;
            case ConfigValueKind.Number:
                Set(_defaultNumber);
                break;
            case ConfigValueKind.Text:
                Set(_defaultText);
                break;
            default:
                Set(_defaultInteger);
                break;
        }
    }

    /// <summary>Why the text is not a value of this variable, as the console and the settings' problems say it.</summary>
    public string DescribeInvalid(string text)
    {
        switch (Kind)
        {
            case ConfigValueKind.Boolean:
                return "'" + text + "' is not on or off for " + Name + ".";
            case ConfigValueKind.Integer:
                return "'" + text + "' is not a whole number for " + Name + ".";
            case ConfigValueKind.Number:
                return "'" + text + "' is not a number for " + Name + ".";
            case ConfigValueKind.Choice:
                string choices = string.Join(", ", Choices);
                return "'" + text + "' is not one of " + choices + " for " + Name + ".";
            default:
                return "'" + text + "' is not a text for " + Name + ".";
        }
    }

    /// <summary>Sets the value when one is typed after the name, and returns what the console prints back.</summary>
    public string Execute(string arguments)
    {
        if (arguments.Length > 0 && !TrySet(arguments))
        {
            return DescribeInvalid(arguments);
        }

        return Name + " = " + _text;
    }

    private void SetChoice(int index)
    {
        int value = _choiceValues[index];
        if (value == _integer)
        {
            return;
        }

        _integer = value;
        _text = Choices[index];
        RaiseChanged();
    }

    private void CheckKind(ConfigValueKind kind)
    {
        if (Kind != kind)
        {
            throw new InvalidOperationException(Name + " does not hold that kind of value.");
        }
    }

    private void RaiseChanged()
    {
        Changed?.Invoke(this);
        ConfigurationManager? owner = Owner;
        if (owner is not null)
        {
            owner.OnChanged(this);
        }
    }

    private static string FormatBoolean(bool value)
    {
        if (value)
        {
            return "true";
        }

        return "false";
    }

    private static bool IsWord(string text, string[] words)
    {
        foreach (string word in words)
        {
            if (string.Equals(word, text, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
