using Silk.NET.Vulkan;

using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Managers.Graphics.Vulkan;

/// <summary>One allocation of the driver's: cut into ranges, or whole for a single large object.</summary>
internal sealed unsafe class VulkanMemoryBlock
{
    public readonly DeviceMemory Memory;
    public readonly long Size;
    public readonly byte* Mapped;

    /// <summary>The pool it is cut for; -1 for a block of a single object.</summary>
    public readonly int Pool;

    /// <summary>What is taken of it; null for a block of a single object.</summary>
    public readonly RangeAllocator? Ranges;

    public VulkanMemoryBlock(DeviceMemory memory, long size, byte* mapped, int pool)
    {
        Memory = memory;
        Size = size;
        Mapped = mapped;
        Pool = pool;
        if (pool >= 0)
        {
            Ranges = new RangeAllocator(size);
        }
    }
}
