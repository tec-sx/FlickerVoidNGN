using FlickerVoid.EngineLegacy.Runtime.Debugging;

namespace FlickerVoid.EngineLegacy.Platform.Windowing;

/// <summary>
/// The game window's mode and size as console variables (<c>window.Mode</c>, <c>window.Size</c>), which settings files keep and the
/// game window follows as they change.
/// </summary>
public sealed class WindowSettings
{
    /// <summary>Settings whose size is, until they say otherwise, the one the window opened at.</summary>
    public WindowSettings(WindowSize openedAt)
    {
        Size = ConsoleVariable.Create(
            "window.Size", "The game window's size in a frame or fullscreen, such as 1920x1080; a borderless window takes its display's.", openedAt);
        Mode.Changed += _ => Changed?.Invoke();
        Size.Changed += _ => Changed?.Invoke();
    }

    /// <summary>Raised when either variable is set.</summary>
    public event Action? Changed;

    public ConsoleVariable<WindowMode> Mode { get; } = ConsoleVariable.CreateEnum(
        "window.Mode", "How the game window shows: Windowed, Borderless (over the whole display) or Fullscreen (the display at window.Size).", WindowMode.Windowed);

    public ConsoleVariable<WindowSize> Size { get; }

    public void Register(IDebugConsole console)
    {
        console.Add(Mode);
        console.Add(Size);
    }

    /// <summary>Shows the window as the variables say.</summary>
    public void Apply(IGameWindow window)
    {
        WindowSize size = Size.Value;
        window.SetMode(Mode.Value, size.ToVector());
    }
}
