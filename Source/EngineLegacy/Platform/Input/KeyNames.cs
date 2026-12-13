using FlickerVoid.EngineLegacy.Gameplay.Localization;

using Silk.NET.Input;

namespace FlickerVoid.EngineLegacy.Platform.Input;

/// <summary>
/// The names of keys and mouse buttons as the player reads them, as keyed texts (<c>Key.Escape</c>: "Esc", <c>Mouse.Left</c>: "Mouse left"),
/// for key hints and the bindings screen; <see cref="All"/> declares them to the localizer.
/// </summary>
public static class KeyNames
{
    private static readonly Dictionary<Key, LocalizedText> Keys = BuildKeys();
    private static readonly Dictionary<MouseButton, LocalizedText> Buttons = BuildButtons();

    /// <summary>Every key's and button's name.</summary>
    public static IReadOnlyList<LocalizedText> All { get; } = [.. Keys.Values, .. Buttons.Values];

    public static LocalizedText Of(Key key)
    {
        if (Keys.TryGetValue(key, out LocalizedText? name))
        {
            return name;
        }

        string text = key.ToString();
        return new LocalizedText("Key." + text, text);
    }

    public static LocalizedText Of(MouseButton button)
    {
        if (Buttons.TryGetValue(button, out LocalizedText? name))
        {
            return name;
        }

        string text = button.ToString();
        return new LocalizedText("Mouse." + text, text);
    }

    /// <summary>The name of a binding's key or button; null for the mouse's movement.</summary>
    public static LocalizedText? Of(InputBinding binding)
    {
        if (binding.Key is { } key)
        {
            return Of(key);
        }

        if (binding.Button is { } button)
        {
            return Of(button);
        }

        return null;
    }

    private static Dictionary<Key, LocalizedText> BuildKeys()
    {
        Dictionary<Key, string> shown = new()
        {
            [Key.Escape] = "Esc",
            [Key.Enter] = "Enter",
            [Key.Space] = "Space",
            [Key.Tab] = "Tab",
            [Key.Backspace] = "Backspace",
            [Key.Delete] = "Del",
            [Key.Insert] = "Ins",
            [Key.Home] = "Home",
            [Key.End] = "End",
            [Key.PageUp] = "PgUp",
            [Key.PageDown] = "PgDn",
            [Key.Up] = "Up",
            [Key.Down] = "Down",
            [Key.Left] = "Left",
            [Key.Right] = "Right",
            [Key.ShiftLeft] = "Shift",
            [Key.ShiftRight] = "Right Shift",
            [Key.ControlLeft] = "Ctrl",
            [Key.ControlRight] = "Right Ctrl",
            [Key.AltLeft] = "Alt",
            [Key.AltRight] = "Alt Gr",
            [Key.CapsLock] = "Caps",
            [Key.GraveAccent] = "`",
            [Key.Minus] = "-",
            [Key.Equal] = "=",
            [Key.LeftBracket] = "[",
            [Key.RightBracket] = "]",
            [Key.Semicolon] = ";",
            [Key.Apostrophe] = "'",
            [Key.Comma] = ",",
            [Key.Period] = ".",
            [Key.Slash] = "/",
            [Key.BackSlash] = "\\",
        };
        Dictionary<Key, LocalizedText> names = [];
        foreach (Key key in Enum.GetValues<Key>())
        {
            if (key == Key.Unknown || names.ContainsKey(key))
            {
                continue;
            }

            string name = key.ToString();
            if (!shown.TryGetValue(key, out string? text))
            {
                text = Shorten(name);
            }

            names[key] = new LocalizedText("Key." + name, text, "A key's name on a key hint or binding.");
        }

        return names;
    }

    private static Dictionary<MouseButton, LocalizedText> BuildButtons()
    {
        const string Note = "A mouse button's name on a key hint or binding.";
        return new Dictionary<MouseButton, LocalizedText>
        {
            [MouseButton.Left] = new("Mouse.Left", "Mouse left", Note),
            [MouseButton.Right] = new("Mouse.Right", "Mouse right", Note),
            [MouseButton.Middle] = new("Mouse.Middle", "Mouse middle", Note),
        };
    }

    /// <summary>Number1 reads 1 and Keypad1 Num 1; other names are kept.</summary>
    private static string Shorten(string name)
    {
        if (name.StartsWith("Number", StringComparison.Ordinal) && name.Length == 7)
        {
            return name[6..];
        }

        if (name.StartsWith("Keypad", StringComparison.Ordinal))
        {
            return "Num " + name[6..];
        }

        return name;
    }
}
