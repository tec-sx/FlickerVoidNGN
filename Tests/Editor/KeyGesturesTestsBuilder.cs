using Avalonia.Input;

namespace Straylight.Editor.Tests;

/// <summary>Reads a key's text as a menu shows it.</summary>
internal static class KeyGesturesTestsBuilder
{
    public static KeyGesture Read(string text)
    {
        return KeyGestures.Read(text)!;
    }
}
