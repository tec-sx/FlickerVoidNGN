using System;

namespace Straylight.Engine.Graphics.Devices;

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

    /// <summary>
    /// NVIDIA's DLSS upscales frames (<see cref="GraphicsDevice.CreateUpscaler"/>): an RTX GPU, with the engine's DLSS library beside
    /// the program.
    /// </summary>
    Dlss = 4,

    /// <summary>
    /// DLSS Ray Reconstruction denoises traced light as it upscales: asked for with <see cref="Dlss"/>, where NVIDIA's Ray
    /// Reconstruction runtime is beside the program and runs on the GPU.
    /// </summary>
    RayReconstruction = 8,

    /// <summary>
    /// Depth targets of four samples a pixel can be drawn into and read sample by sample, as Vulkan asks of every GPU; found, and
    /// asked for so that a test can go without.
    /// </summary>
    FourSamples = 16,
}
