namespace FlickerVoid.EngineLegacy.Ui.Xaml;

/// <summary>The keys a text box in focus edits with, from the window's keys to Noesis's; typed text arrives separately.</summary>
internal static class XamlKeys
{
    public static readonly (Silk.NET.Input.Key Silk, Noesis.Key Noesis)[] Map =
    [
        (Silk.NET.Input.Key.Escape, Noesis.Key.Escape),
        (Silk.NET.Input.Key.Enter, Noesis.Key.Return),
        (Silk.NET.Input.Key.Tab, Noesis.Key.Tab),
        (Silk.NET.Input.Key.Backspace, Noesis.Key.Back),
        (Silk.NET.Input.Key.Delete, Noesis.Key.Delete),
        (Silk.NET.Input.Key.Left, Noesis.Key.Left),
        (Silk.NET.Input.Key.Right, Noesis.Key.Right),
        (Silk.NET.Input.Key.Up, Noesis.Key.Up),
        (Silk.NET.Input.Key.Down, Noesis.Key.Down),
        (Silk.NET.Input.Key.Home, Noesis.Key.Home),
        (Silk.NET.Input.Key.End, Noesis.Key.End),
    ];
}
