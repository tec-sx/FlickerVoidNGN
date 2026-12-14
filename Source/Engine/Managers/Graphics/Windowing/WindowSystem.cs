namespace Straylight.Engine.Managers.Graphics.Windowing;

/// <summary>Which windowing system a window's handles belong to.</summary>
public enum WindowSystem : byte
{
    None = 0,
    Win32 = 1,
    X11 = 2,
    Wayland = 3,
}
