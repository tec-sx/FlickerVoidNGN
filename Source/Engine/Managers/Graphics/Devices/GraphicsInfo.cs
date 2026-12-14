namespace Straylight.Engine.Managers.Graphics.Devices;

/// <summary>What a graphics device is and how much memory its resources hold, for debugging.</summary>
public readonly struct GraphicsInfo
{
    /// <summary>The GPU's name.</summary>
    public readonly string AdapterName;

    /// <summary>The Vulkan version the device runs, such as 1.3.280.</summary>
    public readonly string ApiVersion;

    /// <summary>The size of the GPU's own memory; integrated GPUs report the memory they share.</summary>
    public readonly long DeviceMemoryBytes;

    /// <summary>The memory held by the buffers and textures created and not yet released.</summary>
    public readonly long AllocatedBytes;

    /// <summary>How many memory allocations hold it.</summary>
    public readonly int Allocations;

    public GraphicsInfo(string adapterName, string apiVersion, long deviceMemoryBytes, long allocatedBytes, int allocations)
    {
        AdapterName = adapterName;
        ApiVersion = apiVersion;
        DeviceMemoryBytes = deviceMemoryBytes;
        AllocatedBytes = allocatedBytes;
        Allocations = allocations;
    }
}
