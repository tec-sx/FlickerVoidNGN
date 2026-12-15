using System;
using System.Runtime.InteropServices;
using Silk.NET.Vulkan;

namespace Straylight.Framework.Interface.UI.Drawing;

/// <summary>
/// Hands Noesis Vulkan's entry point with the small window of GPU memory the CPU writes to shown as system memory. Noesis puts its
/// vertex and index buffers in such memory when a GPU offers it, which without Resizable BAR is a window of about 200 MiB that every
/// program on the PC shares; when the window is full the allocation fails, which Noesis does not check, and it crashes in the driver
/// mapping the memory. Shown this way, Noesis keeps its buffers in system memory, as the Engine keeps its own.
/// </summary>
internal static unsafe class NoesisMemory
{
    private const MemoryPropertyFlags Writable = MemoryPropertyFlags.DeviceLocalBit | MemoryPropertyFlags.HostVisibleBit;

    private static nint _getInstanceProcAddr;
    private static nint _getMemoryProperties;

    /// <summary>The <c>vkGetInstanceProcAddr</c> to hand Noesis in place of the loader's.</summary>
    public static nint GetInstanceProcAddr(nint getInstanceProcAddr)
    {
        _getInstanceProcAddr = getInstanceProcAddr;
        delegate* unmanaged<nint, byte*, nint> function = &GetProcAddr;
        return (nint)function;
    }

    /// <summary>
    /// Shows each memory type that is both on the GPU and writable by the CPU as system memory, when it sits in a heap smaller than the
    /// GPU's own memory: the shared window. With Resizable BAR the window is the GPU's whole memory, and where the GPU shares the
    /// system's memory (integrated GPUs, lavapipe) every type is writable; both stay as they are.
    /// </summary>
    public static void HideSharedWindow(ref PhysicalDeviceMemoryProperties properties)
    {
        ulong gpuMemory = GetGpuMemory(ref properties);
        for (int index = 0; index < properties.MemoryTypeCount; index++)
        {
            ref MemoryType type = ref properties.MemoryTypes[index];
            ulong heap = properties.MemoryHeaps[(int)type.HeapIndex].Size;
            if ((type.PropertyFlags & Writable) == Writable && heap < gpuMemory)
            {
                type.PropertyFlags &= ~MemoryPropertyFlags.DeviceLocalBit;
            }
        }
    }

    /// <summary>The size of the largest heap holding memory on the GPU the CPU can't write to, or 0 when there is none.</summary>
    private static ulong GetGpuMemory(ref PhysicalDeviceMemoryProperties properties)
    {
        ulong largest = 0;
        for (int index = 0; index < properties.MemoryTypeCount; index++)
        {
            MemoryType type = properties.MemoryTypes[index];
            bool gpuOnly = (type.PropertyFlags & Writable) == MemoryPropertyFlags.DeviceLocalBit;
            ulong heap = properties.MemoryHeaps[(int)type.HeapIndex].Size;
            if (gpuOnly && heap > largest)
            {
                largest = heap;
            }
        }

        return largest;
    }

    [UnmanagedCallersOnly]
    private static nint GetProcAddr(nint instance, byte* name)
    {
        delegate* unmanaged<nint, byte*, nint> loader = (delegate* unmanaged<nint, byte*, nint>)_getInstanceProcAddr;
        nint function = loader(instance, name);
        ReadOnlySpan<byte> requested = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(name);
        if (function == 0 || !requested.SequenceEqual("vkGetPhysicalDeviceMemoryProperties"u8))
        {
            return function;
        }

        _getMemoryProperties = function;
        delegate* unmanaged<nint, PhysicalDeviceMemoryProperties*, void> replaced = &GetMemoryProperties;
        return (nint)replaced;
    }

    [UnmanagedCallersOnly]
    private static void GetMemoryProperties(nint physicalDevice, PhysicalDeviceMemoryProperties* properties)
    {
        delegate* unmanaged<nint, PhysicalDeviceMemoryProperties*, void> original = (delegate* unmanaged<nint, PhysicalDeviceMemoryProperties*, void>)_getMemoryProperties;
        original(physicalDevice, properties);
        HideSharedWindow(ref *properties);
    }
}
