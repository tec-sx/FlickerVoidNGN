using System;

namespace Straylight.Engine.Managers.Graphics.Devices;

/// <summary>The machine has no GPU or driver that can run Vulkan 1.3 with what the engine needs.</summary>
public sealed class GraphicsUnavailableException : Exception
{
    public GraphicsUnavailableException(string message) : base(message)
    {
    }
}
