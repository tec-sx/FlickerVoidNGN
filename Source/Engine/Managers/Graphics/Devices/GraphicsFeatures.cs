using System;

namespace Straylight.Engine.Managers.Graphics.Devices;

/// <summary>What a device can do beyond what every Vulkan 1.3 GPU does.</summary>
[Flags]
public enum GraphicsFeatures : byte
{
    None = 0,

    /// <summary>Shaders trace rays against acceleration structures (ray queries), as on RTX and other ray tracing GPUs.</summary>
    RayQueries = 1,

    /// <summary>
    /// The GPU writes timestamps, so command lists time their work (<see cref="Commands.CommandList.BeginTimer"/>); found, not
    /// asked for. Without it timers record nothing.
    /// </summary>
    Timestamps = 2,
}
