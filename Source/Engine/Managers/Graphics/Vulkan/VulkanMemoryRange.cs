using Silk.NET.Vulkan;

namespace Straylight.Engine.Managers.Graphics.Vulkan;

/// <summary>The piece of a block of GPU memory a buffer or a texture is bound to, from <see cref="VulkanMemory"/>.</summary>
internal readonly unsafe struct VulkanMemoryRange
{
    /// <summary>What gives it back (<see cref="ReleaseKind.Memory"/>).</summary>
    public readonly int Row;
    public readonly DeviceMemory Memory;
    public readonly ulong Start;

    /// <summary>Where the CPU reaches its first byte; null in memory only the GPU sees.</summary>
    public readonly byte* Mapped;

    /// <summary>The properties of the memory it is in, which may be more than were asked for.</summary>
    public readonly MemoryPropertyFlags Flags;

    public VulkanMemoryRange(int row, DeviceMemory memory, ulong start, byte* mapped, MemoryPropertyFlags flags)
    {
        Row = row;
        Memory = memory;
        Start = start;
        Mapped = mapped;
        Flags = flags;
    }
}
