using Avalonia.Data.Converters;
using Avalonia.Input;

namespace Straylight.Editor;

/// <summary>Reads the keys view models name, such as <c>Shift+A</c>, <c>Esc</c> or <c>Ctrl+1</c> as key bindings show them, as Avalonia's gestures.</summary>
public static class KeyGestures
{
    public static FuncValueConverter<string?, KeyGesture?> Parse { get; } = new(Read);

    public static KeyGesture? Read(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        string[] parts = text.Split('+');
        for (int index = 0; index < parts.Length; index++)
        {
            parts[index] = ToAvaloniaKey(parts[index]);
        }

        string named = string.Join('+', parts);
        return KeyGesture.Parse(named);
    }

    // The bindings' own names of keys Avalonia names otherwise: Esc for Escape and a bare digit for D and the digit.
    private static string ToAvaloniaKey(string part)
    {
        if (part == "Esc")
        {
            return "Escape";
        }

        if (part.Length == 1 && char.IsAsciiDigit(part[0]))
        {
            return "D" + part;
        }

        return part;
    }
}
