using System;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Vulkan;

namespace Straylight.Engine.Managers.Graphics.AccelerationStructures;

/// <summary>
/// A Vulkan acceleration structure in a buffer of its own, sized for its triangles or instances, with the scratch its builds and
/// refits need; top-level structures take a bindless slot shaders trace against.
/// </summary>
public sealed unsafe class GpuAccelerationStructure : IDisposable
{
    internal const BuildAccelerationStructureFlagsKHR TopLevelFlags = BuildAccelerationStructureFlagsKHR.PreferFastTraceBitKhr;

    /// <summary>Where shaders trace against a top-level structure; <see cref="Resources.BindlessIndex.None"/> for a bottom-level one.</summary>
    public readonly uint BindlessIndex;

    /// <summary>Where the GPU finds it; an instance names its mesh's bottom-level structure by it.</summary>
    public readonly ulong Address;

    /// <summary>The triangles' vertices and indices it was sized for; builds may take fewer.</summary>
    public readonly int VertexCount;

    public readonly int IndexCount;

    /// <summary>The instances a top-level structure was sized for.</summary>
    public readonly int InstanceCapacity;

    public readonly bool Refittable;

    /// <summary>The bytes of GPU memory it is kept in.</summary>
    public readonly long Size;

    internal readonly AccelerationStructureKHR Handle;
    internal readonly AccelerationStructureTypeKHR Type;

    /// <summary>The scratch memory a build takes.</summary>
    internal readonly ulong BuildScratchSize;

    /// <summary>The scratch memory a refit takes.</summary>
    internal readonly ulong UpdateScratchSize;

    /// <summary>Whether a build was recorded, so a refit has something to refit.</summary>
    internal bool Built;

    private readonly GraphicsDevice _device;
    private readonly GpuBuffer _storage;
    private bool _disposed;

    private GpuAccelerationStructure(GraphicsDevice device, AccelerationStructureTypeKHR type, in AccelerationStructureBuildSizesInfoKHR sizes, string? name, int vertexCount, int indexCount, int instanceCapacity, bool refittable)
    {
        _device = device;
        Type = type;
        VertexCount = vertexCount;
        IndexCount = indexCount;
        InstanceCapacity = instanceCapacity;
        Refittable = refittable;
        BuildScratchSize = sizes.BuildScratchSize;
        UpdateScratchSize = sizes.UpdateScratchSize;
        Size = (long)sizes.AccelerationStructureSize;
        BufferDescription storageDescription = new BufferDescription((long)sizes.AccelerationStructureSize, BufferUsage.None);
        storageDescription.Name = name;
        _storage = new GpuBuffer(device, storageDescription, BufferUsageFlags.AccelerationStructureStorageBitKhr | BufferUsageFlags.ShaderDeviceAddressBit);
        KhrAccelerationStructure extension = device.RequireAccelerationStructures();
        AccelerationStructureCreateInfoKHR info = new AccelerationStructureCreateInfoKHR();
        info.SType = StructureType.AccelerationStructureCreateInfoKhr;
        info.Buffer = _storage.Handle;
        info.Offset = 0;
        info.Size = sizes.AccelerationStructureSize;
        info.Type = type;
        AccelerationStructureKHR handle;
        VulkanResult.Check(extension.CreateAccelerationStructure(device.Handle, &info, null, out handle));
        Handle = handle;
        AccelerationStructureDeviceAddressInfoKHR addressInfo = new AccelerationStructureDeviceAddressInfoKHR();
        addressInfo.SType = StructureType.AccelerationStructureDeviceAddressInfoKhr;
        addressInfo.AccelerationStructure = handle;
        Address = extension.GetAccelerationStructureDeviceAddress(device.Handle, &addressInfo);
        if (type == AccelerationStructureTypeKHR.TopLevelKhr)
        {
            BindlessIndex = (uint)device.Bindless.AccelerationStructures!.Allocate();
            device.Bindless.WriteAccelerationStructure(BindlessIndex, handle);
        }

        device.SetName(ObjectType.AccelerationStructureKhr, handle.Handle, name);
    }

    internal static GpuAccelerationStructure CreateBottomLevel(GraphicsDevice device, in BottomLevelDescription description)
    {
        if (description.VertexCount <= 0 || description.IndexCount <= 0 || description.IndexCount % 3 != 0)
        {
            throw new ArgumentException("A bottom-level structure holds whole triangles; got " + description.VertexCount + " vertices and " + description.IndexCount + " indices.", nameof(description));
        }

        AccelerationStructureGeometryKHR geometry = DescribeTriangles(default, description.VertexCount, 0, default);
        AccelerationStructureBuildGeometryInfoKHR info = new AccelerationStructureBuildGeometryInfoKHR
        {
            SType = StructureType.AccelerationStructureBuildGeometryInfoKhr,
            Type = AccelerationStructureTypeKHR.BottomLevelKhr,
            Flags = GetBottomLevelFlags(description.Refittable),
            Mode = BuildAccelerationStructureModeKHR.BuildKhr,
            GeometryCount = 1,
            PGeometries = &geometry,
        };
        uint triangles = (uint)(description.IndexCount / 3);
        AccelerationStructureBuildSizesInfoKHR sizes = Measure(device, info, triangles);
        return new GpuAccelerationStructure(device, AccelerationStructureTypeKHR.BottomLevelKhr, sizes, description.Name, description.VertexCount, description.IndexCount, 0, description.Refittable);
    }

    /// <summary>A structure of that many bytes for a copy of one that was built, whose least size it is.</summary>
    internal static GpuAccelerationStructure CreateCompacted(GraphicsDevice device, GpuAccelerationStructure whole, long size)
    {
        AccelerationStructureBuildSizesInfoKHR sizes = new AccelerationStructureBuildSizesInfoKHR();
        sizes.AccelerationStructureSize = (ulong)size;
        return new GpuAccelerationStructure(device, AccelerationStructureTypeKHR.BottomLevelKhr, sizes, "Compacted mesh part", whole.VertexCount, whole.IndexCount, 0, false);
    }

    internal static GpuAccelerationStructure CreateTopLevel(GraphicsDevice device, in TopLevelDescription description)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(description.InstanceCapacity);
        AccelerationStructureGeometryKHR geometry = DescribeInstances(0);
        AccelerationStructureBuildGeometryInfoKHR info = new AccelerationStructureBuildGeometryInfoKHR
        {
            SType = StructureType.AccelerationStructureBuildGeometryInfoKhr,
            Type = AccelerationStructureTypeKHR.TopLevelKhr,
            Flags = TopLevelFlags,
            Mode = BuildAccelerationStructureModeKHR.BuildKhr,
            GeometryCount = 1,
            PGeometries = &geometry,
        };
        AccelerationStructureBuildSizesInfoKHR sizes = Measure(device, info, (uint)description.InstanceCapacity);
        return new GpuAccelerationStructure(device, AccelerationStructureTypeKHR.TopLevelKhr, sizes, description.Name, 0, 0, description.InstanceCapacity, false);
    }

    internal static BuildAccelerationStructureFlagsKHR GetBottomLevelFlags(bool refittable)
    {
        if (refittable)
        {
            return BuildAccelerationStructureFlagsKHR.PreferFastTraceBitKhr | BuildAccelerationStructureFlagsKHR.AllowUpdateBitKhr;
        }

        return BuildAccelerationStructureFlagsKHR.PreferFastTraceBitKhr | BuildAccelerationStructureFlagsKHR.AllowCompactionBitKhr;
    }

    /// <summary>Opaque triangles: float3 positions at the start of each vertex and 32-bit indices, at those addresses.</summary>
    internal static AccelerationStructureGeometryKHR DescribeTriangles(ulong vertices, int vertexCount, int vertexStride, ulong indices)
    {
        AccelerationStructureGeometryTrianglesDataKHR triangles = new AccelerationStructureGeometryTrianglesDataKHR
        {
            SType = StructureType.AccelerationStructureGeometryTrianglesDataKhr,
            VertexFormat = Format.R32G32B32Sfloat,
            VertexData = new DeviceOrHostAddressConstKHR { DeviceAddress = vertices },
            VertexStride = (ulong)vertexStride,
            MaxVertex = (uint)(vertexCount - 1),
            IndexType = IndexType.Uint32,
            IndexData = new DeviceOrHostAddressConstKHR { DeviceAddress = indices },
        };
        return new AccelerationStructureGeometryKHR
        {
            SType = StructureType.AccelerationStructureGeometryKhr,
            GeometryType = GeometryTypeKHR.TrianglesKhr,
            Geometry = new AccelerationStructureGeometryDataKHR { Triangles = triangles },
            Flags = GeometryFlagsKHR.OpaqueBitKhr,
        };
    }

    /// <summary>Instances packed one after another at that address.</summary>
    internal static AccelerationStructureGeometryKHR DescribeInstances(ulong instances)
    {
        AccelerationStructureGeometryInstancesDataKHR data = new AccelerationStructureGeometryInstancesDataKHR
        {
            SType = StructureType.AccelerationStructureGeometryInstancesDataKhr,
            ArrayOfPointers = false,
            Data = new DeviceOrHostAddressConstKHR { DeviceAddress = instances },
        };
        return new AccelerationStructureGeometryKHR
        {
            SType = StructureType.AccelerationStructureGeometryKhr,
            GeometryType = GeometryTypeKHR.InstancesKhr,
            Geometry = new AccelerationStructureGeometryDataKHR { Instances = data },
        };
    }

    /// <summary>Lets go of the structure and its memory once the GPU has finished what was submitted before.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _device.ReleaseLater(ReleaseKind.AccelerationStructure, Handle.Handle);
        if (BindlessIndex != Resources.BindlessIndex.None)
        {
            _device.ReleaseLater(ReleaseKind.AccelerationStructureSlot, BindlessIndex);
        }

        _storage.Dispose();
    }

    private static AccelerationStructureBuildSizesInfoKHR Measure(GraphicsDevice device, in AccelerationStructureBuildGeometryInfoKHR info, uint primitives)
    {
        AccelerationStructureBuildSizesInfoKHR sizes = new AccelerationStructureBuildSizesInfoKHR { SType = StructureType.AccelerationStructureBuildSizesInfoKhr };
        fixed (AccelerationStructureBuildGeometryInfoKHR* infoPointer = &info)
        {
            device.RequireAccelerationStructures().GetAccelerationStructureBuildSizes(device.Handle, AccelerationStructureBuildTypeKHR.DeviceKhr, infoPointer, &primitives, &sizes);
        }

        return sizes;
    }
}
