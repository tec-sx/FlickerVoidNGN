using Straylight.Engine.Managers.Graphics.Windowing;

namespace Straylight.Engine.Managers.Graphics.Presentation;

/// <summary>The window a swapchain presents to and the size of its back buffers.</summary>
public struct SwapchainDescription
{
    public WindowHandles Window;
    public int Width;
    public int Height;

    /// <summary>Whether presenting waits for the display's refresh at first (<see cref="Swapchain.VSync"/>).</summary>
    public bool VSync;

    /// <summary>Shown in debuggers and validation messages.</summary>
    public string? Name;

    public SwapchainDescription(in WindowHandles window, int width, int height)
    {
        Window = window;
        Width = width;
        Height = height;
    }
}
