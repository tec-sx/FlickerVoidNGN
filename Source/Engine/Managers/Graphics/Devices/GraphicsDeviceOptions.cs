namespace Straylight.Engine.Managers.Graphics.Devices;

/// <summary>How a graphics device is created.</summary>
public sealed class GraphicsDeviceOptions
{
    /// <summary>Turns on Vulkan's validation layer, which logs every misuse as an error. Slow; for development and tests.</summary>
    public bool Validation;

    /// <summary>The features to turn on where the GPU has them; leaving one out runs as on a GPU without it.</summary>
    public GraphicsFeatures Features = GraphicsFeatures.RayQueries | GraphicsFeatures.Dlss | GraphicsFeatures.RayReconstruction;

    /// <summary>
    /// For tests on GPUs without DLSS: the device says it has <see cref="GraphicsFeatures.Dlss"/> and its upscalers stand in for it,
    /// drawing frames at two thirds of the output's size for Quality and filling the output from the nearest drawn pixel.
    /// </summary>
    internal bool StandInUpscaler;
}
