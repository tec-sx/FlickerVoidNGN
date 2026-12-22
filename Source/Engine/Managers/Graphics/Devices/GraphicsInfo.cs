namespace Straylight.Engine.Managers.Graphics.Devices;

/// <summary>What a graphics device is, for logs and debugging; <see cref="GpuMemoryStatistics"/> tells what its memory holds.</summary>
public readonly struct GraphicsInfo
{
    /// <summary>The GPU's name.</summary>
    public readonly string AdapterName;

    /// <summary>The Vulkan version the device runs, such as 1.3.280.</summary>
    public readonly string ApiVersion;

    /// <summary>The size of the GPU's own memory; integrated GPUs report the memory they share.</summary>
    public readonly long DeviceMemoryBytes;

    public GraphicsInfo(string adapterName, string apiVersion, long deviceMemoryBytes)
    {
        AdapterName = adapterName;
        ApiVersion = apiVersion;
        DeviceMemoryBytes = deviceMemoryBytes;
    }
}
