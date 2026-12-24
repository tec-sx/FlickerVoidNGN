using System;
using System.Collections.Generic;
using System.Globalization;

namespace Straylight.Framework;

/// <summary>
/// What a program was started with: switches (<c>--check</c>) and options with a value (<c>--frames 600</c>). Whoever knows a name asks
/// for it; the names nobody asked for are told (<see cref="FindUnread"/>). A value it can't read throws a <see cref="FormatException"/>
/// that says which and why.
/// </summary>
public sealed class CommandLine
{
    private readonly string[] _arguments;
    private readonly bool[] _read;

    public CommandLine(string[] arguments)
    {
        _arguments = arguments;
        _read = new bool[arguments.Length];
    }

    public bool Has(string name)
    {
        bool found = false;
        for (int i = 0; i < _arguments.Length; i++)
        {
            if (_arguments[i] == name)
            {
                _read[i] = true;
                found = true;
            }
        }

        return found;
    }

    /// <summary>The value after the name, the last one's when it is given again; null when the name is not given.</summary>
    public string? Read(string name)
    {
        string[] values = ReadAll(name);
        if (values.Length == 0)
        {
            return null;
        }

        return values[values.Length - 1];
    }

    /// <summary>The value after each time the name is given.</summary>
    public string[] ReadAll(string name)
    {
        List<string> values = new List<string>();
        for (int i = 0; i < _arguments.Length; i++)
        {
            if (_arguments[i] != name)
            {
                continue;
            }

            if (i + 1 == _arguments.Length || _arguments[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new FormatException(name + " needs a value after it.");
            }

            values.Add(_arguments[i + 1]);
            _read[i] = true;
            _read[i + 1] = true;
            i++;
        }

        return values.ToArray();
    }

    public int ReadInteger(string name, int otherwise)
    {
        string? text = Read(name);
        if (text is null)
        {
            return otherwise;
        }

        int value;
        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value))
        {
            throw new FormatException(name + " needs a whole number, not '" + text + "'.");
        }

        return value;
    }

    public float ReadNumber(string name, float otherwise)
    {
        string? text = Read(name);
        if (text is null)
        {
            return otherwise;
        }

        float value;
        if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            throw new FormatException(name + " needs a number, not '" + text + "'.");
        }

        return value;
    }

    /// <summary>The first word nobody asked for, or null.</summary>
    public string? FindUnread()
    {
        int at = Array.IndexOf(_read, false);
        if (at < 0)
        {
            return null;
        }

        return _arguments[at];
    }
}
