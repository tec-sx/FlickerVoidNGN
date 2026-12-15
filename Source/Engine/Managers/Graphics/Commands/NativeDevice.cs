namespace Straylight.Engine.Managers.Graphics.Commands;

/// <summary>A device's Vulkan handles, for a library that records its own commands into the Engine's (<see cref="ExternalPass"/>).</summary>
public readonly struct NativeDevice
{
    public readonly nint Instance;
    public readonly nint PhysicalDevice;
    public readonly nint Device;
    public readonly uint QueueFamily;

    /// <summary>The loader's <c>vkGetInstanceProcAddr</c>, which finds every other function.</summary>
    public readonly nint GetInstanceProcAddr;

    public NativeDevice(nint instance, nint physicalDevice, nint device, uint queueFamily, nint getInstanceProcAddr)
    {
        Instance = instance;
        PhysicalDevice = physicalDevice;
        Device = device;
        QueueFamily = queueFamily;
        GetInstanceProcAddr = getInstanceProcAddr;
    }
}
