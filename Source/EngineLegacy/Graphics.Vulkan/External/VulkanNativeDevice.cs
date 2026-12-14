namespace FlickerVoid.EngineLegacy.Graphics.Vulkan.External;

/// <summary>The raw Vulkan handles of the engine's device, for a library that draws with Vulkan itself, such as Noesis.</summary>
public readonly record struct VulkanNativeDevice(
    nint Instance,
    nint PhysicalDevice,
    nint Device,
    uint QueueFamily,
    nint GetInstanceProcAddr);
