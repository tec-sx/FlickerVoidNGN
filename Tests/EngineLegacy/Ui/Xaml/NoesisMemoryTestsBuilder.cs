using System.Text;

using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.Devices;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.External;
using FlickerVoid.EngineLegacy.Ui.Xaml;

using Microsoft.Extensions.Logging.Abstractions;

using Silk.NET.Vulkan;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

/// <summary>
/// Reads memory types as Noesis does, through the entry point the engine hands it, or straight from Vulkan, on a Vulkan device without validation (skipping the
/// test without Vulkan 1.3); and makes the memory types of an RTX 5060 Ti with and without Resizable BAR and of a GPU sharing the system's memory.
/// </summary>
internal sealed unsafe class NoesisMemoryTestsBuilder : IDisposable
{
    private IGraphicsDevice? _device;

    /// <summary>
    /// The memory types vulkaninfo showed on the owner's RTX 5060 Ti (driver 616.56): none, the GPU's memory, system memory, cached
    /// system memory, and the 214 MiB window on the GPU the CPU writes to (heap 2).
    /// </summary>
    public static PhysicalDeviceMemoryProperties Rtx5060Ti()
    {
        PhysicalDeviceMemoryProperties properties = new() { MemoryTypeCount = 5, MemoryHeapCount = 3 };
        properties.MemoryHeaps[0] = new MemoryHeap(16_831_741_952, MemoryHeapFlags.DeviceLocalBit);
        properties.MemoryHeaps[1] = new MemoryHeap(17_070_460_928, MemoryHeapFlags.None);
        properties.MemoryHeaps[2] = new MemoryHeap(224_395_264, MemoryHeapFlags.DeviceLocalBit);
        properties.MemoryTypes[0] = new MemoryType(MemoryPropertyFlags.None, 1);
        properties.MemoryTypes[1] = new MemoryType(MemoryPropertyFlags.DeviceLocalBit, 0);
        properties.MemoryTypes[2] = new MemoryType(MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit, 1);
        properties.MemoryTypes[3] = new MemoryType(MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit | MemoryPropertyFlags.HostCachedBit, 1);
        properties.MemoryTypes[4] = new MemoryType(MemoryPropertyFlags.DeviceLocalBit | MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit, 2);
        return properties;
    }

    /// <summary>The same card with Resizable BAR on: the window the CPU writes to is the GPU's whole memory.</summary>
    public static PhysicalDeviceMemoryProperties Rtx5060TiWithResizableBar()
    {
        PhysicalDeviceMemoryProperties properties = Rtx5060Ti();
        properties.MemoryTypes[4] = new MemoryType(properties.MemoryTypes[4].PropertyFlags, 0);
        return properties;
    }

    /// <summary>A GPU sharing the system's memory, as lavapipe and integrated GPUs do: one heap, every type writable.</summary>
    public static PhysicalDeviceMemoryProperties SharedMemory()
    {
        PhysicalDeviceMemoryProperties properties = new() { MemoryTypeCount = 1, MemoryHeapCount = 1 };
        properties.MemoryHeaps[0] = new MemoryHeap(8_000_000_000, MemoryHeapFlags.DeviceLocalBit);
        properties.MemoryTypes[0] = new MemoryType(MemoryPropertyFlags.DeviceLocalBit | MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit | MemoryPropertyFlags.HostCachedBit, 0);
        return properties;
    }

    public PhysicalDeviceMemoryProperties ReadMemoryTypes(bool throughNoesis)
    {
        VulkanNativeDevice native = GetDevice();
        nint function = ReadFunction("vkGetPhysicalDeviceMemoryProperties", throughNoesis);
        PhysicalDeviceMemoryProperties properties = default;
        ((delegate* unmanaged<nint, PhysicalDeviceMemoryProperties*, void>)function)(native.PhysicalDevice, &properties);
        return properties;
    }

    public nint ReadFunction(string name, bool throughNoesis)
    {
        VulkanNativeDevice native = GetDevice();
        nint getInstanceProcAddr = native.GetInstanceProcAddr;
        if (throughNoesis)
        {
            getInstanceProcAddr = NoesisMemory.GetInstanceProcAddr(getInstanceProcAddr);
        }

        byte[] bytes = Encoding.ASCII.GetBytes(name + "\0");
        fixed (byte* pointer = bytes)
        {
            return ((delegate* unmanaged<nint, byte*, nint>)getInstanceProcAddr)(native.Instance, pointer);
        }
    }

    public void Dispose()
    {
        _device?.Dispose();
    }

    private VulkanNativeDevice GetDevice()
    {
        if (_device is null)
        {
            try
            {
                _device = new VulkanGraphicsDevice(new GraphicsDeviceOptions(), NullLoggerFactory.Instance);
            }
            catch (GraphicsUnavailableException exception)
            {
                Assert.Skip(exception.Message);
                throw;
            }
        }

        return VulkanExternalPass.GetDevice(_device);
    }
}
