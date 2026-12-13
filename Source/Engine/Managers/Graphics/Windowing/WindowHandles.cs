namespace Straylight.Engine.Managers.Graphics.Windowing;

/// <summary>
/// The operating system's names for a window, which a swapchain draws into: on Win32 the module and the window, on X11 the display
/// connection and the window, on Wayland the display and the surface.
/// </summary>
public readonly struct WindowHandles
{
    public readonly WindowSystem System;
    public readonly nint Display;
    public readonly nint Window;

    public WindowHandles(WindowSystem system, nint display, nint window)
    {
        System = system;
        Display = display;
        Window = window;
    }
}
