using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Graphics.Devices;

/// <summary>How a graphics device is created.</summary>
public sealed class GraphicsDeviceOptions
{
    /// <summary>Turns on Vulkan's validation layer, which logs every misuse as an error. Slow; for development and tests.</summary>
    public bool Validation;

    /// <summary>
    /// Part of the name of the GPU to open, in any case, such as <c>RTX</c>, for a machine with two; empty opens the best there is,
    /// as does a name no GPU that can run the engine has, with a warning that lists them.
    /// </summary>
    public string Adapter = "";

    /// <summary>The features to turn on where the GPU has them; leaving one out runs as on a GPU without it.</summary>
    public GraphicsFeatures Features = GraphicsFeatures.RayQueries | GraphicsFeatures.Dlss | GraphicsFeatures.RayReconstruction | GraphicsFeatures.FourSamples;

    /// <summary>
    /// The seconds the engine waits for the GPU to finish something before it takes the device for lost, so a driver that hangs ends
    /// the game with a line in the log instead of holding it for ever. A processor that draws in a GPU's place gets twelve times as
    /// long: it is slow, and compiling a first frame's shaders alone may take it more than ten seconds.
    /// </summary>
    public int WaitSeconds = 10;

    /// <summary>
    /// The folder the driver's compiled pipelines are kept in between runs, in a file named by the GPU and its driver, so a second
    /// run compiles none of them again: <c>Straylight/Cache/Pipelines</c> in the user's local application data unless a program
    /// names another. Null keeps no file.
    /// </summary>
    public string? PipelineCacheFolder = UserFolder.Get("Cache", "Pipelines");

    /// <summary>
    /// For tests on GPUs without DLSS: the device says it has <see cref="GraphicsFeatures.Dlss"/> and its upscalers stand in for it,
    /// drawing frames at two thirds of the output's size for Quality and filling the output from the nearest drawn pixel.
    /// </summary>
    internal bool StandInUpscaler;

    /// <summary>
    /// For tests on drivers whose pipeline cache holds nothing to write, as lavapipe's: the cache's bytes are the driver's header and
    /// a number for each different pipeline made.
    /// </summary>
    internal bool StandInPipelineCache;

    /// <summary>For tests: the device is made as on a GPU that cannot filter textures along a slant.</summary>
    internal bool WithoutAnisotropy;

    /// <summary>Fails once the device is made, as a driver that fails late does, so tests see the constructor give back what it made.</summary>
    internal bool StandInFailure;
}
