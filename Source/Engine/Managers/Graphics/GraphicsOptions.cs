using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Windowing;

namespace Straylight.Engine.Managers.Graphics;

/// <summary>Which window to open and which device features to turn on.</summary>
public sealed class GraphicsOptions
{
    /// <summary>Null draws off screen: no window and no swapchain.</summary>
    public WindowOptions? Window;

    public GraphicsDeviceOptions Device = new GraphicsDeviceOptions();

    /// <summary>Whether presenting waits for the display's refresh, the default of <c>r.VSync</c>, which settings files may change.</summary>
    public bool VSync = true;

    /// <summary>Frames the CPU records while the GPU draws earlier ones; each has its command list.</summary>
    public int FramesInFlight = 2;
}
