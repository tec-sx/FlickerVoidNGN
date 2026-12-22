using System;
using System.Collections.Generic;
using System.Threading;

using Silk.NET.Vulkan;

using Straylight.Engine.Managers.Graphics.Devices;

namespace Straylight.Engine.Managers.Graphics.Vulkan;

/// <summary>
/// The memory behind every buffer and texture: ranges cut out of few large blocks, as a driver may allow no more than 4,096
/// allocations. Each kind of memory has a pool of blocks for buffers and one for textures, whose neighbours would else need room
/// between them; the first block is 8 MB and each next one twice the last, up to 64 MB. An object larger than a quarter of the
/// largest block, or one the driver or another API wants alone, has a block of its own. Any thread.
/// </summary>
internal sealed unsafe class VulkanMemory
{
    private const long SmallestBlock = 8L << 20;
    private const long LargestBlock = 64L << 20;
    private const long LargestShared = LargestBlock / 4;
    private const int NoPool = -1;
    private const uint NoMemoryType = uint.MaxValue;
    private const string BudgetExtension = "VK_EXT_memory_budget";

    private readonly Vk _vk;
    private readonly PhysicalDevice _physicalDevice;
    private readonly Device _device;
    private readonly bool _addressed;
    private readonly bool _tellsBudget;
    private readonly PhysicalDeviceMemoryProperties _properties;
    private readonly Lock _lock = new Lock();
    private readonly List<VulkanMemoryBlock> _blocks = new List<VulkanMemoryBlock>();

    // A row for each object: its block, and its range of it. A free row names the next free one as its start.
    private VulkanMemoryBlock?[] _block = new VulkanMemoryBlock?[1024];
    private long[] _start = new long[1024];
    private long[] _size = new long[1024];
    private int _firstFree = -1;
    private int _rows;
    private int _objects;
    private long _usedBytes;
    private long _blockBytes;

    /// <summary>With <paramref name="addressed"/>, shaders and structure builds reach buffers by their address.</summary>
    public VulkanMemory(Vk vk, PhysicalDevice physicalDevice, Device device, bool addressed)
    {
        _vk = vk;
        _physicalDevice = physicalDevice;
        _device = device;
        _addressed = addressed;
        _tellsBudget = vk.IsDeviceExtensionPresent(physicalDevice, BudgetExtension);
        vk.GetPhysicalDeviceMemoryProperties(physicalDevice, out _properties);
    }

    /// <summary>Whether any memory type has all the properties.</summary>
    public bool HasType(MemoryPropertyFlags properties)
    {
        return FindType(uint.MaxValue, properties) != NoMemoryType;
    }

    /// <summary>
    /// Memory for a buffer or a texture, in a type with all of <paramref name="properties"/> and, where the device has one, the
    /// preferred ones as well.
    /// </summary>
    public VulkanMemoryRange Take(in MemoryRequirements requirements, MemoryPropertyFlags properties, MemoryPropertyFlags preferred, bool isTexture)
    {
        uint type = ChooseType(requirements.MemoryTypeBits, properties, preferred);
        long size = (long)requirements.Size;
        lock (_lock)
        {
            if (size > LargestShared)
            {
                VulkanMemoryBlock own = AllocateBlock(type, size, size, NoPool, null);
                return AddRow(own, 0, size, type);
            }

            int pool = (int)type * 2;
            if (isTexture)
            {
                pool++;
            }

            long start;
            long last = 0;
            for (int index = 0; index < _blocks.Count; index++)
            {
                VulkanMemoryBlock block = _blocks[index];
                if (block.Pool != pool)
                {
                    continue;
                }

                last = Math.Max(last, block.Size);
                if (block.Ranges!.TryTake(size, (long)requirements.Alignment, out start))
                {
                    return AddRow(block, start, size, type);
                }
            }

            long next = Math.Clamp(last * 2, SmallestBlock, LargestBlock);
            while (next < size)
            {
                next *= 2;
            }

            VulkanMemoryBlock added = AllocateBlock(type, next, size, pool, null);
            added.Ranges!.TryTake(size, (long)requirements.Alignment, out start);
            return AddRow(added, start, size, type);
        }
    }

    /// <summary>A block of its own for an object the driver wants alone or another API is handed, <paramref name="next"/> saying so to Vulkan.</summary>
    public VulkanMemoryRange TakeOwn(in MemoryRequirements requirements, MemoryPropertyFlags properties, void* next)
    {
        uint type = ChooseType(requirements.MemoryTypeBits, properties, 0);
        long size = (long)requirements.Size;
        lock (_lock)
        {
            VulkanMemoryBlock block = AllocateBlock(type, size, size, NoPool, next);
            return AddRow(block, 0, size, type);
        }
    }

    /// <summary>
    /// Gives an object's memory back now; objects do so once the GPU has finished with them. Its block goes back to the driver when
    /// nothing is left in it, unless it is the pool's only empty one, which the next object finds ready.
    /// </summary>
    public void Give(int row)
    {
        lock (_lock)
        {
            VulkanMemoryBlock block = _block[row]!;
            long size = _size[row];
            _usedBytes -= size;
            _objects--;
            bool leaves = block.Ranges == null;
            if (block.Ranges != null)
            {
                block.Ranges.Give(_start[row], size);
                leaves = block.Ranges.IsEmpty && HasOtherEmpty(block);
            }

            _block[row] = null;
            _start[row] = _firstFree;
            _firstFree = row;
            if (leaves)
            {
                FreeBlock(block);
            }
        }
    }

    public void GetStatistics(ref GpuMemoryStatistics statistics)
    {
        lock (_lock)
        {
            statistics.UsedBytes = _usedBytes;
            statistics.Objects = _objects;
            statistics.BlockBytes = _blockBytes;
            statistics.Blocks = _blocks.Count;
        }

        statistics.ProgramBytes = 0;
        statistics.BudgetBytes = 0;
        if (!_tellsBudget)
        {
            return;
        }

        PhysicalDeviceMemoryBudgetPropertiesEXT budget = new PhysicalDeviceMemoryBudgetPropertiesEXT();
        budget.SType = StructureType.PhysicalDeviceMemoryBudgetPropertiesExt;
        PhysicalDeviceMemoryProperties2 properties = new PhysicalDeviceMemoryProperties2();
        properties.SType = StructureType.PhysicalDeviceMemoryProperties2;
        properties.PNext = &budget;
        _vk.GetPhysicalDeviceMemoryProperties2(_physicalDevice, &properties);
        for (int heap = 0; heap < _properties.MemoryHeapCount; heap++)
        {
            if ((_properties.MemoryHeaps[heap].Flags & MemoryHeapFlags.DeviceLocalBit) != 0)
            {
                statistics.ProgramBytes += (long)budget.HeapUsage[heap];
                statistics.BudgetBytes += (long)budget.HeapBudget[heap];
            }
        }
    }

    /// <summary>The size of the GPU's own memory; integrated GPUs report the memory they share.</summary>
    public long GetDeviceBytes()
    {
        long bytes = 0;
        for (int heap = 0; heap < _properties.MemoryHeapCount; heap++)
        {
            if ((_properties.MemoryHeaps[heap].Flags & MemoryHeapFlags.DeviceLocalBit) != 0)
            {
                bytes += (long)_properties.MemoryHeaps[heap].Size;
            }
        }

        return bytes;
    }

    /// <summary>Gives every block back, as the device closes and everything made on it is gone.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            for (int index = _blocks.Count - 1; index >= 0; index--)
            {
                FreeBlock(_blocks[index]);
            }
        }
    }

    private uint ChooseType(uint allowed, MemoryPropertyFlags properties, MemoryPropertyFlags preferred)
    {
        uint type = FindType(allowed, properties | preferred);
        if (type == NoMemoryType)
        {
            type = FindType(allowed, properties);
        }

        if (type == NoMemoryType)
        {
            throw new InvalidOperationException("No Vulkan memory type has the properties asked for.");
        }

        return type;
    }

    private uint FindType(uint allowed, MemoryPropertyFlags properties)
    {
        for (int type = 0; type < _properties.MemoryTypeCount; type++)
        {
            MemoryPropertyFlags flags = _properties.MemoryTypes[type].PropertyFlags;
            if ((allowed & (1u << type)) != 0 && (flags & properties) == properties)
            {
                return (uint)type;
            }
        }

        return NoMemoryType;
    }

    // A driver with no room for the whole block is asked for a half as long as that holds the object it is for.
    private VulkanMemoryBlock AllocateBlock(uint type, long size, long least, int pool, void* next)
    {
        MemoryAllocateFlagsInfo flags = new MemoryAllocateFlagsInfo();
        flags.SType = StructureType.MemoryAllocateFlagsInfo;
        flags.Flags = MemoryAllocateFlags.DeviceAddressBit;
        flags.PNext = next;
        MemoryAllocateInfo info = new MemoryAllocateInfo();
        info.SType = StructureType.MemoryAllocateInfo;
        info.PNext = next;
        info.AllocationSize = (ulong)size;
        info.MemoryTypeIndex = type;
        if (_addressed)
        {
            info.PNext = &flags;
        }

        DeviceMemory memory;
        Result taken = _vk.AllocateMemory(_device, &info, null, out memory);
        while (taken == Result.ErrorOutOfDeviceMemory && size / 2 >= least)
        {
            size /= 2;
            info.AllocationSize = (ulong)size;
            taken = _vk.AllocateMemory(_device, &info, null, out memory);
        }

        VulkanResult.Check(taken);
        void* mapped = null;
        if ((_properties.MemoryTypes[(int)type].PropertyFlags & MemoryPropertyFlags.HostVisibleBit) != 0)
        {
            Result result = _vk.MapMemory(_device, memory, 0, Vk.WholeSize, 0, &mapped);
            if (result != Result.Success)
            {
                _vk.FreeMemory(_device, memory, null);
                VulkanResult.Check(result);
            }
        }

        VulkanMemoryBlock block = new VulkanMemoryBlock(memory, size, (byte*)mapped, pool);
        _blocks.Add(block);
        _blockBytes += size;
        return block;
    }

    private void FreeBlock(VulkanMemoryBlock block)
    {
        _blocks.Remove(block);
        _blockBytes -= block.Size;
        _vk.FreeMemory(_device, block.Memory, null);
    }

    private bool HasOtherEmpty(VulkanMemoryBlock block)
    {
        for (int index = 0; index < _blocks.Count; index++)
        {
            VulkanMemoryBlock other = _blocks[index];
            if (other != block && other.Pool == block.Pool && other.Ranges != null && other.Ranges.IsEmpty)
            {
                return true;
            }
        }

        return false;
    }

    private VulkanMemoryRange AddRow(VulkanMemoryBlock block, long start, long size, uint type)
    {
        int row = _firstFree;
        if (row >= 0)
        {
            _firstFree = (int)_start[row];
        }
        else
        {
            row = _rows;
            _rows++;
            if (row == _block.Length)
            {
                Array.Resize(ref _block, row * 2);
                Array.Resize(ref _start, row * 2);
                Array.Resize(ref _size, row * 2);
            }
        }

        _block[row] = block;
        _start[row] = start;
        _size[row] = size;
        _objects++;
        _usedBytes += size;
        byte* mapped = block.Mapped;
        if (mapped != null)
        {
            mapped += start;
        }

        return new VulkanMemoryRange(row, block.Memory, (ulong)start, mapped, _properties.MemoryTypes[(int)type].PropertyFlags);
    }
}
