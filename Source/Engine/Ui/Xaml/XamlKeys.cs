namespace FlickerVoid.Engine.Ui.Xaml;

/// <summary>The keys the game's interface reacts to, from the window's keys to Noesis's; typed text arrives separately.</summary>
internal static class XamlKeys
{
    public static readonly (Silk.NET.Input.Key Silk, Noesis.Key Noesis)[] Map =
    [
        (Silk.NET.Input.Key.Escape, Noesis.Key.Escape),
        (Silk.NET.Input.Key.Enter, Noesis.Key.Return),
        (Silk.NET.Input.Key.Space, Noesis.Key.Space),
        (Silk.NET.Input.Key.Tab, Noesis.Key.Tab),
        (Silk.NET.Input.Key.Backspace, Noesis.Key.Back),
        (Silk.NET.Input.Key.Delete, Noesis.Key.Delete),
        (Silk.NET.Input.Key.Left, Noesis.Key.Left),
        (Silk.NET.Input.Key.Right, Noesis.Key.Right),
        (Silk.NET.Input.Key.Up, Noesis.Key.Up),
        (Silk.NET.Input.Key.Down, Noesis.Key.Down),
        (Silk.NET.Input.Key.Home, Noesis.Key.Home),
        (Silk.NET.Input.Key.End, Noesis.Key.End),
        (Silk.NET.Input.Key.Number1, Noesis.Key.D1),
        (Silk.NET.Input.Key.Number2, Noesis.Key.D2),
        (Silk.NET.Input.Key.Number3, Noesis.Key.D3),
    ];
}
