using Straylight.Editor.Core.Cameras;

namespace Straylight.Editor.Core.Input;

/// <summary>A key, with Ctrl or without, that a binding answers to; one with no key answers to nothing.</summary>
public readonly struct KeyChord
{
    private const string CtrlText = "Ctrl+";

    private readonly ViewportKey _key;
    private readonly bool _hasKey;
    private readonly bool _ctrl;

    public KeyChord(ViewportKey key, bool ctrl)
    {
        _key = key;
        _hasKey = true;
        _ctrl = ctrl;
    }

    public KeyChord(ViewportKey key)
    {
        _key = key;
        _hasKey = true;
        _ctrl = false;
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

    public bool Ctrl
    {
        get { return _ctrl; }
    }

    public bool Matches(ViewportKey key, bool ctrl)
    {
        return _hasKey && _key == key && _ctrl == ctrl;
    }

    public bool SameAs(KeyChord other)
    {
        if (!_hasKey || !other._hasKey)
        {
            return _hasKey == other._hasKey;
        }

        return _key == other._key && _ctrl == other._ctrl;
    }

    /// <summary>The chord as the menus show it and the layout file keeps it: "B", "Ctrl+R", "1"; empty for none.</summary>
    public override string ToString()
    {
        if (!_hasKey)
        {
            return string.Empty;
        }

        string name = GetKeyName(_key);
        if (_ctrl)
        {
            return CtrlText + name;
        }

        return name;
    }

    /// <summary>Reads a chord written by <see cref="ToString"/>; empty text is no key.</summary>
    public static bool TryParse(string text, out KeyChord chord)
    {
        chord = None;
        if (text.Length == 0)
        {
            return true;
        }

        bool ctrl = text.StartsWith(CtrlText, System.StringComparison.Ordinal);
        string name = text;
        if (ctrl)
        {
            name = text.Substring(CtrlText.Length);
        }

        ViewportKey[] keys = System.Enum.GetValues<ViewportKey>();
        for (int index = 0; index < keys.Length; index++)
        {
            if (GetKeyName(keys[index]) == name)
            {
                chord = new KeyChord(keys[index], ctrl);
                return true;
            }
        }

        return false;
    }

    /// <summary>A key's name as people read it: digits as digits, the rest by name.</summary>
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
            case ViewportKey.Escape:
                return "Esc";
            default:
                return key.ToString();
        }
    }
}
