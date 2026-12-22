using System;

using Silk.NET.Vulkan;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Vulkan;

using VkBuffer = Silk.NET.Vulkan.Buffer;

namespace Straylight.Engine.Managers.Graphics.Buffers;

/// <summary>
/// A Vulkan buffer with its own memory; upload and readback buffers stay mapped, and buffers acceleration structure builds read
/// have a device address.
/// </summary>
public sealed unsafe class GpuBuffer : IDisposable
{
    public readonly BufferDescription Description;

    /// <summary>Where shaders find it; <see cref="Resources.BindlessIndex.None"/> unless shaders read or write it.</summary>
    public readonly uint BindlessIndex;

    internal readonly VkBuffer Handle;

    /// <summary>Where acceleration structure builds find it; 0 unless it is their input, scratch or storage.</summary>
    internal readonly ulong DeviceAddress;

    /// <summary>The state the last recorded barrier left it in.</summary>
    internal ResourceState State;

    /// <summary>The properties of the memory it was given, such as cached for a readback buffer where the device has such memory.</summary>
    internal readonly MemoryPropertyFlags MemoryFlags;

    private readonly GraphicsDevice _device;
    private readonly DeviceMemory _memory;
    private readonly byte* _mapped;
    private bool _disposed;

    internal GpuBuffer(GraphicsDevice device, in BufferDescription description, BufferUsageFlags extraUsage)
    {
        _device = device;
        Description = description;
        Vk vk = device.Vk;

        bool rayQueries = (device.Features & GraphicsFeatures.RayQueries) != 0;
        BufferUsageFlags usage = GetUsage(description.Usage, rayQueries) | extraUsage;
        BufferCreateInfo info = new BufferCreateInfo();
        info.SType = StructureType.BufferCreateInfo;
        info.Size = (ulong)description.Size;
        info.Usage = usage;
        info.SharingMode = SharingMode.Exclusive;
        VkBuffer buffer;
        VulkanResult.Check(vk.CreateBuffer(device.Handle, &info, null, out buffer));
        Handle = buffer;

        MemoryRequirements requirements;
        vk.GetBufferMemoryRequirements(device.Handle, buffer, out requirements);
        MemoryPropertyFlags properties = GetMemoryProperties(description.Memory);
        bool addressed = (usage & BufferUsageFlags.ShaderDeviceAddressBit) != 0;
        MemoryAllocateFlagsInfo addressFlags = new MemoryAllocateFlagsInfo();
        addressFlags.SType = StructureType.MemoryAllocateFlagsInfo;
        addressFlags.Flags = MemoryAllocateFlags.DeviceAddressBit;
        void* next = null;
        if (addressed)
        {
            next = &addressFlags;
        }

        MemoryPropertyFlags preferred = 0;
        if (description.Memory == MemoryLocation.Readback)
        {
            preferred = MemoryPropertyFlags.HostCachedBit;
        }

        MemoryPropertyFlags taken;
        _memory = device.AllocateMemory(requirements, properties, preferred, next, out taken);
        MemoryFlags = taken;
        VulkanResult.Check(vk.BindBufferMemory(device.Handle, buffer, _memory, 0));
        if (addressed)
        {
            BufferDeviceAddressInfo addressInfo = new BufferDeviceAddressInfo();
            addressInfo.SType = StructureType.BufferDeviceAddressInfo;
            addressInfo.Buffer = buffer;
            DeviceAddress = vk.GetBufferDeviceAddress(device.Handle, &addressInfo);
        }

        if (description.Memory != MemoryLocation.Gpu)
        {
            void* mapped;
            VulkanResult.Check(vk.MapMemory(device.Handle, _memory, 0, Vk.WholeSize, 0, &mapped));
            _mapped = (byte*)mapped;
        }

        if ((description.Usage & (BufferUsage.ShaderRead | BufferUsage.ShaderWrite)) != 0)
        {
            BindlessIndex = (uint)device.Bindless.Resources.Allocate();
            device.Bindless.WriteBuffer(BindlessIndex, buffer);
        }

        device.SetName(ObjectType.Buffer, buffer.Handle, description.Name);
    }

    /// <summary>Copies the data into an upload buffer, which the GPU reads as it is when it next runs.</summary>
    public void Write(ReadOnlySpan<byte> data, long offset = 0)
    {
        RequireMapped(MemoryLocation.Upload, data.Length, offset);
        Span<byte> destination = new Span<byte>(_mapped + offset, data.Length);
        data.CopyTo(destination);
    }

    /// <summary>Copies a readback buffer's bytes out, as the GPU's last finished copy left them.</summary>
    public void Read(Span<byte> data, long offset = 0)
    {
        RequireMapped(MemoryLocation.Readback, data.Length, offset);
        ReadOnlySpan<byte> source = new ReadOnlySpan<byte>(_mapped + offset, data.Length);
        source.CopyTo(data);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _device.ReleaseLater(ReleaseKind.Buffer, Handle.Handle);
        _device.ReleaseLater(ReleaseKind.Memory, _memory.Handle);
        if (BindlessIndex != Resources.BindlessIndex.None)
        {
            _device.ReleaseLater(ReleaseKind.ResourceSlot, BindlessIndex);
        }
    }

    private static BufferUsageFlags GetUsage(BufferUsage usage, bool rayQueries)
    {
        BufferUsageFlags flags = 0;
        if ((usage & BufferUsage.AccelerationStructureInput) != 0 && rayQueries)
        {
            flags |= BufferUsageFlags.ShaderDeviceAddressBit | BufferUsageFlags.AccelerationStructureBuildInputReadOnlyBitKhr;
        }

        if ((usage & (BufferUsage.ShaderRead | BufferUsage.ShaderWrite)) != 0)
        {
            flags |= BufferUsageFlags.StorageBufferBit;
        }

        if ((usage & BufferUsage.Index) != 0)
        {
            flags |= BufferUsageFlags.IndexBufferBit;
        }

        if ((usage & BufferUsage.Indirect) != 0)
        {
            flags |= BufferUsageFlags.IndirectBufferBit;
        }

        if ((usage & BufferUsage.CopySource) != 0)
        {
            flags |= BufferUsageFlags.TransferSrcBit;
        }

        if ((usage & BufferUsage.CopyDestination) != 0)
        {
            flags |= BufferUsageFlags.TransferDstBit;
        }

        return flags;
    }

    private static MemoryPropertyFlags GetMemoryProperties(MemoryLocation location)
    {
        switch (location)
        {
            case MemoryLocation.Gpu:
                return MemoryPropertyFlags.DeviceLocalBit;
            case MemoryLocation.Upload:
                return MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit;
            case MemoryLocation.Readback:
                return MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit;
            default:
                throw new ArgumentOutOfRangeException(nameof(location), location, null);
        }
    }

    private void RequireMapped(MemoryLocation location, int length, long offset)
    {
        if (Description.Memory != location)
        {
            if (location == MemoryLocation.Upload)
            {
                throw new InvalidOperationException("Only upload buffers are written by the CPU.");
            }

            throw new InvalidOperationException("Only readback buffers are read by the CPU.");
        }

        if (offset < 0 || offset + length > Description.Size)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), length + " bytes at " + offset + " don't fit in " + Description.Size + ".");
        }
    }
}

