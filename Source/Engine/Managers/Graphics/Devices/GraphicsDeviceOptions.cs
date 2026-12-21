namespace Straylight.Engine.Managers.Graphics.Devices;

/// <summary>How a graphics device is created.</summary>
public sealed class GraphicsDeviceOptions
{
    /// <summary>Turns on Vulkan's validation layer, which logs every misuse as an error. Slow; for development and tests.</summary>
    public bool Validation;

    /// <summary>The features to turn on where the GPU has them; leaving one out runs as on a GPU without it.</summary>
    public GraphicsFeatures Features = GraphicsFeatures.RayQueries | GraphicsFeatures.Dlss | GraphicsFeatures.RayReconstruction;

    /// <summary>
    /// The seconds the engine waits for the GPU to finish something before it takes the device for lost, so a driver that hangs ends
    /// the game with a line in the log instead of holding it for ever.
    /// </summary>
    public int WaitSeconds = 10;

    /// <summary>
    /// For tests on GPUs without DLSS: the device says it has <see cref="GraphicsFeatures.Dlss"/> and its upscalers stand in for it,
    /// drawing frames at two thirds of the output's size for Quality and filling the output from the nearest drawn pixel.
    /// </summary>
    internal bool StandInUpscaler;
}
