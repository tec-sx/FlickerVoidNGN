using System;
using System.Collections.Generic;
using System.Globalization;
using Straylight.Engine.Input;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Input;

/// <summary>
/// The names of keys, buttons, axes and sticks, in tables made once: as files write them (the Engine's names, <c>ShiftLeft</c>,
/// <c>Number1</c>, <c>South</c>), and as the player reads them, as keyed texts (<c>Key.Escape</c>: "Esc", <c>Mouse.Left</c>:
/// "Mouse left", <c>Pad.South</c>: "A") for hints and the bindings screen; <see cref="Declare"/> gives those to the texts. A gamepad's
/// are an Xbox one's, but for what PlayStation and Nintendo print otherwise (<c>Pad.PlayStation.South</c>: "Cross").
/// </summary>
public static class InputNames
{
    private const string KeyNote = "A key's name on a key hint or a binding.";
    private const string MouseNote = "A mouse button's name, or the mouse's, on a key hint or a binding.";
    private const string PadNote = "A gamepad's button, stick or trigger on a key hint or a binding, by its place (South is the lowest face button).";

    private static readonly string?[] KeyNames = new string?[256];
    private static readonly LocalizedText[] KeyTexts = new LocalizedText[256];
    private static readonly string[] MouseNames = new string[] { "", "Left", "Middle", "Right", "Back", "Forward" };
    private static readonly LocalizedText[] MouseTexts = new LocalizedText[6];
    private static readonly string[] PadNames = new string[]
    {
        "South", "East", "West", "North", "Back", "Guide", "Start", "LeftStick", "RightStick", "LeftShoulder", "RightShoulder", "DPadUp",
        "DPadDown", "DPadLeft", "DPadRight",
    };

    private static readonly LocalizedText[] PadTexts = new LocalizedText[15];
    private static readonly string[] AxisNames = new string[] { "LeftX", "LeftY", "RightX", "RightY", "LeftTrigger", "RightTrigger" };
    private static readonly LocalizedText[] AxisTexts = new LocalizedText[6];

    // By GamepadKind, the buttons and then the axes: only what that kind prints otherwise.
    private static readonly LocalizedText[][] KindTexts = new LocalizedText[4][];
    private static readonly string[] StickNames = new string[] { "Left", "Right" };
    private static readonly LocalizedText[] StickTexts = new LocalizedText[2];
    private static readonly LocalizedText MovementText = new LocalizedText("Mouse.Move", "Mouse", MouseNote);
    private static readonly LocalizedText WheelText = new LocalizedText("Mouse.Wheel", "Mouse wheel", MouseNote);
    private static readonly Dictionary<string, byte> KeysByName = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
    private static readonly LocalizedText[] AllTexts = Build();

    /// <summary>Every name the player reads, each once.</summary>
    public static ReadOnlySpan<LocalizedText> All
    {
        get
        {
            return AllTexts;
        }
    }

    /// <summary>The key's name as files write it; null for a number the Engine names no key.</summary>
    public static string? GetName(Key key)
    {
        return KeyNames[(int)key];
    }

    public static string GetName(MouseButton button)
    {
        int code = (int)button;
        if (code >= MouseNames.Length)
        {
            return "";
        }

        return MouseNames[code];
    }

    public static string GetName(GamepadButton button)
    {
        int code = (int)button;
        if (code >= PadNames.Length)
        {
            return "";
        }

        return PadNames[code];
    }

    public static string GetName(GamepadAxis axis)
    {
        int code = (int)axis;
        if (code >= AxisNames.Length)
        {
            return "";
        }

        return AxisNames[code];
    }

    public static string GetName(GamepadStickType stick)
    {
        int code = (int)stick;
        if (code >= StickNames.Length)
        {
            return "";
        }

        return StickNames[code];
    }

    /// <summary>Every name files write for a binding of the kind, by its number; null or empty where a number has none, and nothing for a kind that needs no name.</summary>
    public static ReadOnlySpan<string?> GetNames(BindingKindType kind)
    {
        switch (kind)
        {
            case BindingKindType.Key:
                return KeyNames;
            case BindingKindType.MouseButton:
                return MouseNames;
            case BindingKindType.GamepadButton:
                return PadNames;
            case BindingKindType.GamepadAxis:
                return AxisNames;
            case BindingKindType.GamepadStick:
                return StickNames;
            default:
                return ReadOnlySpan<string?>.Empty;
        }
    }

    /// <summary>The key of the name, any case.</summary>
    public static bool TryParseKey(string name, out Key key)
    {
        byte code;
        if (KeysByName.TryGetValue(name, out code))
        {
            key = (Key)code;
            return true;
        }

        key = Key.Unknown;
        return false;
    }

    public static bool TryParseMouseButton(string name, out MouseButton button)
    {
        int index = Find(MouseNames, name, 1);
        button = (MouseButton)Math.Max(index, 0);
        return index > 0;
    }

    public static bool TryParseGamepadButton(string name, out GamepadButton button)
    {
        int index = Find(PadNames, name, 0);
        button = (GamepadButton)Math.Max(index, 0);
        return index >= 0;
    }

    public static bool TryParseGamepadAxis(string name, out GamepadAxis axis)
    {
        int index = Find(AxisNames, name, 0);
        axis = (GamepadAxis)Math.Max(index, 0);
        return index >= 0;
    }

    public static bool TryParseGamepadStick(string name, out GamepadStickType stick)
    {
        int index = Find(StickNames, name, 0);
        stick = (GamepadStickType)Math.Max(index, 0);
        return index >= 0;
    }

    /// <summary>The name of what the binding reads, as the player reads it on a gamepad of the kind, in the language it was written in; empty for none.</summary>
    public static LocalizedText GetText(in InputBinding binding, GamepadKind kind = GamepadKind.Unknown)
    {
        int code = binding.Code;
        LocalizedText[]? printed = KindTexts[(int)kind];
        if (printed is not null)
        {
            LocalizedText own = LocalizedText.Empty;
            if (binding.Kind == BindingKindType.GamepadButton && code < PadNames.Length)
            {
                own = printed[code];
            }
            else if (binding.Kind == BindingKindType.GamepadAxis && code < AxisNames.Length)
            {
                own = printed[PadNames.Length + code];
            }

            if (!own.IsEmpty)
            {
                return own;
            }
        }

        switch (binding.Kind)
        {
            case BindingKindType.Key:
                return KeyTexts[code];
            case BindingKindType.MouseButton:
                if (code < MouseTexts.Length)
                {
                    return MouseTexts[code];
                }

                break;
            case BindingKindType.MouseMovement:
                return MovementText;
            case BindingKindType.Scroll:
                return WheelText;
            case BindingKindType.GamepadButton:
                if (code < PadTexts.Length)
                {
                    return PadTexts[code];
                }

                break;
            case BindingKindType.GamepadAxis:
                if (code < AxisTexts.Length)
                {
                    return AxisTexts[code];
                }

                break;
            case BindingKindType.GamepadStick:
                if (code < StickTexts.Length)
                {
                    return StickTexts[code];
                }

                break;
        }

        return LocalizedText.Empty;
    }

    /// <summary>Gives every name to the texts, so string tables can translate them and code can ask for them by key.</summary>
    public static void Declare(TextManager texts)
    {
        for (int i = 0; i < AllTexts.Length; i++)
        {
            texts.Declare(in AllTexts[i]);
        }
    }

    /// <summary>The index of the name, any case, from the first index to look at; -1 when none has it.</summary>
    private static int Find(string[] names, string name, int first)
    {
        for (int i = first; i < names.Length; i++)
        {
            if (string.Equals(names[i], name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static LocalizedText[] Build()
    {
        List<LocalizedText> all = new List<LocalizedText>();
        for (int i = 0; i < 26; i++)
        {
            string letter = new string((char)('A' + i), 1);
            AddKey(all, (Key)((int)Key.A + i), letter, letter);
        }

        for (int i = 0; i < 9; i++)
        {
            string digit = (i + 1).ToString(CultureInfo.InvariantCulture);
            AddKey(all, (Key)((int)Key.Number1 + i), "Number" + digit, digit);
        }

        AddKey(all, Key.Number0, "Number0", "0");
        AddKey(all, Key.Enter, "Enter", "Enter");
        AddKey(all, Key.Escape, "Escape", "Esc");
        AddKey(all, Key.Backspace, "Backspace", "Backspace");
        AddKey(all, Key.Tab, "Tab", "Tab");
        AddKey(all, Key.Space, "Space", "Space");
        AddKey(all, Key.Minus, "Minus", "-");
        AddKey(all, Key.Equal, "Equal", "=");
        AddKey(all, Key.LeftBracket, "LeftBracket", "[");
        AddKey(all, Key.RightBracket, "RightBracket", "]");
        AddKey(all, Key.BackSlash, "BackSlash", "\\");
        AddKey(all, Key.NonUsHash, "NonUsHash", "#");
        AddKey(all, Key.Semicolon, "Semicolon", ";");
        AddKey(all, Key.Apostrophe, "Apostrophe", "'");
        AddKey(all, Key.GraveAccent, "GraveAccent", "`");
        AddKey(all, Key.Comma, "Comma", ",");
        AddKey(all, Key.Period, "Period", ".");
        AddKey(all, Key.Slash, "Slash", "/");
        AddKey(all, Key.CapsLock, "CapsLock", "Caps");
        for (int i = 0; i < 12; i++)
        {
            string name = "F" + (i + 1).ToString(CultureInfo.InvariantCulture);
            AddKey(all, (Key)((int)Key.F1 + i), name, name);
        }

        AddKey(all, Key.PrintScreen, "PrintScreen", "PrtSc");
        AddKey(all, Key.ScrollLock, "ScrollLock", "Scroll Lock");
        AddKey(all, Key.Pause, "Pause", "Pause");
        AddKey(all, Key.Insert, "Insert", "Ins");
        AddKey(all, Key.Home, "Home", "Home");
        AddKey(all, Key.PageUp, "PageUp", "PgUp");
        AddKey(all, Key.Delete, "Delete", "Del");
        AddKey(all, Key.End, "End", "End");
        AddKey(all, Key.PageDown, "PageDown", "PgDn");
        AddKey(all, Key.Right, "Right", "Right");
        AddKey(all, Key.Left, "Left", "Left");
        AddKey(all, Key.Down, "Down", "Down");
        AddKey(all, Key.Up, "Up", "Up");
        AddKey(all, Key.NumLock, "NumLock", "Num Lock");
        AddKey(all, Key.KeypadDivide, "KeypadDivide", "Num /");
        AddKey(all, Key.KeypadMultiply, "KeypadMultiply", "Num *");
        AddKey(all, Key.KeypadSubtract, "KeypadSubtract", "Num -");
        AddKey(all, Key.KeypadAdd, "KeypadAdd", "Num +");
        AddKey(all, Key.KeypadEnter, "KeypadEnter", "Num Enter");
        for (int i = 0; i < 9; i++)
        {
            string digit = (i + 1).ToString(CultureInfo.InvariantCulture);
            AddKey(all, (Key)((int)Key.Keypad1 + i), "Keypad" + digit, "Num " + digit);
        }

        AddKey(all, Key.Keypad0, "Keypad0", "Num 0");
        AddKey(all, Key.KeypadDecimal, "KeypadDecimal", "Num .");
        AddKey(all, Key.NonUsBackslash, "NonUsBackslash", "\\");
        AddKey(all, Key.Menu, "Menu", "Menu");
        AddKey(all, Key.KeypadEqual, "KeypadEqual", "Num =");
        for (int i = 0; i < 12; i++)
        {
            string name = "F" + (i + 13).ToString(CultureInfo.InvariantCulture);
            AddKey(all, (Key)((int)Key.F13 + i), name, name);
        }

        AddKey(all, Key.ControlLeft, "ControlLeft", "Ctrl");
        AddKey(all, Key.ShiftLeft, "ShiftLeft", "Shift");
        AddKey(all, Key.AltLeft, "AltLeft", "Alt");
        AddKey(all, Key.SuperLeft, "SuperLeft", "Win");
        AddKey(all, Key.ControlRight, "ControlRight", "Right Ctrl");
        AddKey(all, Key.ShiftRight, "ShiftRight", "Right Shift");
        AddKey(all, Key.AltRight, "AltRight", "Alt Gr");
        AddKey(all, Key.SuperRight, "SuperRight", "Right Win");

        string[] mouseShown = new string[] { "", "Mouse left", "Mouse middle", "Mouse right", "Mouse back", "Mouse forward" };
        for (int i = 1; i < MouseNames.Length; i++)
        {
            MouseTexts[i] = new LocalizedText("Mouse." + MouseNames[i], mouseShown[i], MouseNote);
            all.Add(MouseTexts[i]);
        }

        all.Add(MovementText);
        all.Add(WheelText);
        string[] padShown = new string[]
        {
            "A", "B", "X", "Y", "View", "Guide", "Menu", "LS", "RS", "LB", "RB", "D-pad up", "D-pad down", "D-pad left", "D-pad right",
        };

        for (int i = 0; i < PadNames.Length; i++)
        {
            PadTexts[i] = new LocalizedText("Pad." + PadNames[i], padShown[i], PadNote);
            all.Add(PadTexts[i]);
        }

        string[] axisShown = new string[]
        {
            "Left stick across", "Left stick up and down", "Right stick across", "Right stick up and down", "LT", "RT",
        };

        for (int i = 0; i < AxisNames.Length; i++)
        {
            AxisTexts[i] = new LocalizedText("Pad.Axis." + AxisNames[i], axisShown[i], PadNote);
            all.Add(AxisTexts[i]);
        }

        string[] playStation = new string[]
        {
            "Cross", "Circle", "Square", "Triangle", "Create", "", "Options", "L3", "R3", "L1", "R1", "", "", "", "", "", "", "", "", "L2", "R2",
        };
        string[] nintendo = new string[]
        {
            "B", "A", "Y", "X", "-", "Home", "+", "", "", "L", "R", "", "", "", "", "", "", "", "", "ZL", "ZR",
        };
        AddKind(all, GamepadKind.PlayStation, playStation);
        AddKind(all, GamepadKind.Nintendo, nintendo);
        StickTexts[0] = new LocalizedText("Pad.Stick.Left", "Left stick", PadNote);
        StickTexts[1] = new LocalizedText("Pad.Stick.Right", "Right stick", PadNote);
        all.Add(StickTexts[0]);
        all.Add(StickTexts[1]);
        return all.ToArray();
    }

    private static void AddKind(List<LocalizedText> all, GamepadKind kind, string[] shown)
    {
        LocalizedText[] texts = new LocalizedText[shown.Length];
        for (int i = 0; i < shown.Length; i++)
        {
            texts[i] = LocalizedText.Empty;
            if (shown[i].Length == 0)
            {
                continue;
            }

            string name;
            if (i < PadNames.Length)
            {
                name = PadNames[i];
            }
            else
            {
                name = AxisNames[i - PadNames.Length];
            }

            texts[i] = new LocalizedText("Pad." + kind + "." + name, shown[i], PadNote);
            all.Add(texts[i]);
        }

        KindTexts[(int)kind] = texts;
    }

    private static void AddKey(List<LocalizedText> all, Key key, string name, string shown)
    {
        int code = (int)key;
        KeyNames[code] = name;
        KeyTexts[code] = new LocalizedText("Key." + name, shown, KeyNote);
        KeysByName.Add(name, (byte)code);
        all.Add(KeyTexts[code]);
    }
}
