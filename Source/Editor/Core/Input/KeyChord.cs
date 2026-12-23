using Straylight.Editor.Core.Cameras;

namespace Straylight.Editor.Core.Input;

/// <summary>A key, with Ctrl, Shift or Alt held or none, that a binding answers to; one with no key answers to nothing.</summary>
public readonly struct KeyChord
{
    private const string CtrlText = "Ctrl+";
    private const string ShiftText = "Shift+";
    private const string AltText = "Alt+";
    private const string NumPadText = "Numpad ";

    private readonly ViewportKey _key;
    private readonly bool _hasKey;
    private readonly ChordModifiers _modifiers;

    public KeyChord(ViewportKey key, ChordModifiers modifiers)
    {
        _key = key;
        _hasKey = true;
        _modifiers = modifiers;
    }

    public KeyChord(ViewportKey key)
    {
        _key = key;
        _hasKey = true;
        _modifiers = ChordModifiers.None;
    }

    /// <summary>No key: the binding is not on the keyboard.</summary>
    public static KeyChord None
    {
        get { return new KeyChord(); }
    }

    public bool HasKey
    {
        get { return _hasKey; }
    }

    public ViewportKey Key
    {
        get { return _key; }
    }

    public ChordModifiers Modifiers
    {
        get { return _modifiers; }
    }

    /// <summary>Whether the key pressed with exactly these held is this chord.</summary>
    public bool Matches(ViewportKey key, ChordModifiers modifiers)
    {
        return _hasKey && _key == key && _modifiers == modifiers;
    }

    public bool SameAs(KeyChord other)
    {
        if (!_hasKey || !other._hasKey)
        {
            return _hasKey == other._hasKey;
        }

        return _key == other._key && _modifiers == other._modifiers;
    }

    /// <summary>The chord as the menus show it and the layout file keeps it: "B", "Ctrl+R", "Shift+Alt+H", "Numpad 0"; empty for none.</summary>
    public override string ToString()
    {
        if (!_hasKey)
        {
            return string.Empty;
        }

        System.Text.StringBuilder text = new System.Text.StringBuilder();
        if ((_modifiers & ChordModifiers.Ctrl) != 0)
        {
            text.Append(CtrlText);
        }

        if ((_modifiers & ChordModifiers.Shift) != 0)
        {
            text.Append(ShiftText);
        }

        if ((_modifiers & ChordModifiers.Alt) != 0)
        {
            text.Append(AltText);
        }

        string name = GetKeyName(_key);
        text.Append(name);
        return text.ToString();
    }

    /// <summary>Reads a chord written by <see cref="ToString"/>, its held keys in any order; empty text is no key.</summary>
    public static bool TryParse(string text, out KeyChord chord)
    {
        chord = None;
        if (text.Length == 0)
        {
            return true;
        }

        ChordModifiers modifiers = ChordModifiers.None;
        string name = text;
        bool found = true;
        while (found)
        {
            found = false;
            if (name.StartsWith(CtrlText, System.StringComparison.Ordinal))
            {
                modifiers = modifiers | ChordModifiers.Ctrl;
                name = name.Substring(CtrlText.Length);
                found = true;
            }
            else if (name.StartsWith(ShiftText, System.StringComparison.Ordinal))
            {
                modifiers = modifiers | ChordModifiers.Shift;
                name = name.Substring(ShiftText.Length);
                found = true;
            }
            else if (name.StartsWith(AltText, System.StringComparison.Ordinal))
            {
                modifiers = modifiers | ChordModifiers.Alt;
                name = name.Substring(AltText.Length);
                found = true;
            }
        }

        ViewportKey[] keys = System.Enum.GetValues<ViewportKey>();
        for (int index = 0; index < keys.Length; index++)
        {
            if (GetKeyName(keys[index]) == name)
            {
                chord = new KeyChord(keys[index], modifiers);
                return true;
            }
        }

        return false;
    }

    /// <summary>A key's name as people read it: digits as digits, the number pad's as "Numpad 0" and "Numpad .", the rest by name.</summary>
    public static string GetKeyName(ViewportKey key)
    {
        switch (key)
        {
            case ViewportKey.Zero:
                return "0";
            case ViewportKey.One:
                return "1";
            case ViewportKey.Two:
                return "2";
            case ViewportKey.Three:
                return "3";
            case ViewportKey.Four:
                return "4";
            case ViewportKey.Five:
                return "5";
            case ViewportKey.Six:
                return "6";
            case ViewportKey.Seven:
                return "7";
            case ViewportKey.Eight:
                return "8";
            case ViewportKey.Nine:
                return "9";
            case ViewportKey.NumPadZero:
                return NumPadText + "0";
            case ViewportKey.NumPadOne:
                return NumPadText + "1";
            case ViewportKey.NumPadTwo:
                return NumPadText + "2";
            case ViewportKey.NumPadThree:
                return NumPadText + "3";
            case ViewportKey.NumPadFour:
                return NumPadText + "4";
            case ViewportKey.NumPadFive:
                return NumPadText + "5";
            case ViewportKey.NumPadSix:
                return NumPadText + "6";
            case ViewportKey.NumPadSeven:
                return NumPadText + "7";
            case ViewportKey.NumPadEight:
                return NumPadText + "8";
            case ViewportKey.NumPadNine:
                return NumPadText + "9";
            case ViewportKey.NumPadPeriod:
                return NumPadText + ".";
            case ViewportKey.Escape:
                return "Esc";
            case ViewportKey.PageUp:
                return "PgUp";
            case ViewportKey.PageDown:
                return "PgDn";
            case ViewportKey.BracketLeft:
                return "[";
            case ViewportKey.BracketRight:
                return "]";
            default:
                return key.ToString();
        }
    }
}
