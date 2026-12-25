using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;
using Straylight.Engine.Graphics.AccelerationStructures;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Graphics.Vulkan;

namespace Straylight.Engine.Graphics.Commands;

/// <summary>
/// A command buffer with its own pool, reset on Begin once the GPU has finished its previous submission, the scratch memory its
/// acceleration structure builds share, kept until the builds recorded with it have run, and a timestamp query pool for its
/// timers, read back on Begin.
/// </summary>
public sealed unsafe class CommandList : IDisposable
{
    /// <summary>The width and height in texels of a block of a block-compressed format.</summary>
    private const int BlockTexels = 4;

    /// <summary>Queries per timer: its start and its end.</summary>
    private const int QueriesPerTimer = 2;

    /// <summary>How deep timers nest.</summary>
    private const int MaxOpenTimers = 32;

    internal readonly CommandBuffer Handle;

    /// <summary>The device timeline value its last submission signals; 0 before the first.</summary>
    internal ulong SubmissionValue;

    /// <summary>Its number among the lists begun, given by <see cref="Begin"/>; 0 before the first.</summary>
    internal ulong Number;

    /// <summary>How many times it was begun, so a reader of <see cref="Timings"/> can tell which recording they are of: the one before.</summary>
    internal int Recordings;

    /// <summary>The bytes of scratch memory structures are built in at once; one that needs more is built alone.</summary>
    internal ulong ScratchLimit = 16UL << 20;

    private readonly GraphicsDevice _device;
    private readonly Vk _vk;
    private readonly CommandPool _pool;

    // Scratch that builds recorded since Begin use and a larger buffer replaced; released once they have run.
    private readonly List<GpuBuffer> _replacedScratch;
    private GpuBuffer? _scratch;
    private ulong _scratchAddress;

    // What a batch of bottom-level builds hands Vulkan, kept and grown so building makes no garbage.
    private AccelerationStructureGeometryKHR[] _buildGeometries;
    private AccelerationStructureBuildGeometryInfoKHR[] _buildInfos;
    private AccelerationStructureBuildRangeInfoKHR[] _buildRanges;
    private ulong[] _buildScratchOffsets;

    // Timers recorded since Begin, a start and an end query each, and those still open, -1 for one past the capacity.
    private readonly string[] _timerNames;
    private readonly int[] _timerDepths;
    private readonly int[] _openTimers;
    private readonly GpuTiming[] _timings;
    private readonly ulong[] _timestamps;
    private readonly QueryPool _queries;
    private readonly bool _timed;
    private int _timerCount;
    private int _openTimerCount;
    private bool _drawing;
    private int _timingCount;
    private ulong _readSubmission;
    private bool _disposed;

    internal CommandList(GraphicsDevice device)
    {
        _device = device;
        _vk = device.Vk;
        _replacedScratch = new List<GpuBuffer>();
        _buildGeometries = new AccelerationStructureGeometryKHR[4];
        _buildInfos = new AccelerationStructureBuildGeometryInfoKHR[4];
        _buildRanges = new AccelerationStructureBuildRangeInfoKHR[4];
        _buildScratchOffsets = new ulong[4];
        _timerNames = new string[GraphicsLimits.TimersPerCommandList];
        _timerDepths = new int[GraphicsLimits.TimersPerCommandList];
        _openTimers = new int[MaxOpenTimers];
        _timings = new GpuTiming[GraphicsLimits.TimersPerCommandList];
        _timestamps = new ulong[GraphicsLimits.TimersPerCommandList * QueriesPerTimer];
        _timed = (device.Features & GraphicsFeatures.Timestamps) != 0;
        if (_timed)
        {
            QueryPoolCreateInfo queryInfo = new QueryPoolCreateInfo
            {
                SType = StructureType.QueryPoolCreateInfo,
                QueryType = QueryType.Timestamp,
                QueryCount = (uint)_timestamps.Length,
            };
            QueryPool queries;
            VulkanResult.Check(_vk.CreateQueryPool(device.Handle, &queryInfo, null, out queries));
            _queries = queries;
        }

        CommandPoolCreateInfo poolInfo = new CommandPoolCreateInfo
        {
            SType = StructureType.CommandPoolCreateInfo,
            Flags = CommandPoolCreateFlags.TransientBit,
            QueueFamilyIndex = device.QueueFamily,
        };
        CommandPool pool;
        VulkanResult.Check(_vk.CreateCommandPool(device.Handle, &poolInfo, null, out pool));
        _pool = pool;

        CommandBufferAllocateInfo allocateInfo = new CommandBufferAllocateInfo
        {
            SType = StructureType.CommandBufferAllocateInfo,
            CommandPool = pool,
            Level = CommandBufferLevel.Primary,
            CommandBufferCount = 1,
        };
        CommandBuffer buffer;
        VulkanResult.Check(_vk.AllocateCommandBuffers(device.Handle, &allocateInfo, out buffer));
        Handle = buffer;
    }

    /// <summary>How long the timers of the last submission took, read by <see cref="Begin"/>; empty where the GPU writes no timestamps.</summary>
    public ReadOnlySpan<GpuTiming> Timings
    {
        get
        {
            return new ReadOnlySpan<GpuTiming>(_timings, 0, _timingCount);
        }
    }

    /// <summary>The timers opened since <see cref="Begin"/>, but those past the capacity, which time nothing.</summary>
    internal int TimerCount
    {
        get { return _timerCount; }
    }

    public void Begin()
    {
        _device.WaitFor(SubmissionValue);
        _device.Lists.Drop(Number);
        Number = _device.Lists.Begin();
        ReadTimings();
        Recordings++;
        ReleaseReplacedScratch();
        VulkanResult.Check(_vk.ResetCommandPool(_device.Handle, _pool, 0));
        CommandBufferBeginInfo info = new CommandBufferBeginInfo
        {
            SType = StructureType.CommandBufferBeginInfo,
            Flags = CommandBufferUsageFlags.OneTimeSubmitBit,
        };
        VulkanResult.Check(_vk.BeginCommandBuffer(Handle, &info));
        _drawing = false;
        _device.Bindless.Bind(Handle, PipelineBindPoint.Graphics);
        _device.Bindless.Bind(Handle, PipelineBindPoint.Compute);
        if (_timed)
        {
            _vk.CmdResetQueryPool(Handle, _queries, 0, (uint)_timestamps.Length);
        }
    }

    public void End()
    {
        if (_openTimerCount > 0)
        {
            throw new InvalidOperationException("A timer is still open; end every timer before ending the command list.");
        }

        VulkanResult.Check(_vk.EndCommandBuffer(Handle));
    }

    /// <summary>Ends the drawing and the timers a recording that threw left open, so the list can still be ended.</summary>
    internal void EndOpen()
    {
        if (_drawing)
        {
            EndRendering();
        }

        while (_openTimerCount > 0)
        {
            EndTimer();
        }
    }

    /// <summary>Starts timing what is recorded until the matching <see cref="EndTimer"/>; timers nest, and those past the capacity time nothing.</summary>
    public void BeginTimer(string name)
    {
        if (_openTimerCount == MaxOpenTimers)
        {
            throw new InvalidOperationException("Timers nest at most 32 deep.");
        }

        int index = _timerCount;
        if (index >= GraphicsLimits.TimersPerCommandList)
        {
            _openTimers[_openTimerCount] = -1;
            _openTimerCount++;
            return;
        }

        _timerNames[index] = name;
        _timerDepths[index] = _openTimerCount;
        _timerCount++;
        _openTimers[_openTimerCount] = index;
        _openTimerCount++;
        WriteTimestamp(index * QueriesPerTimer);
    }

    public void EndTimer()
    {
        if (_openTimerCount == 0)
        {
            throw new InvalidOperationException("No timer is open.");
        }

        _openTimerCount--;
        int index = _openTimers[_openTimerCount];
        if (index >= 0)
        {
            WriteTimestamp((index * QueriesPerTimer) + 1);
        }
    }

    public void Barrier(GpuTexture texture, ResourceState state)
    {
        VulkanResourceStates before = VulkanResourceStates.For(texture.State);
        VulkanResourceStates after = VulkanResourceStates.For(state);
        ImageMemoryBarrier2 barrier = new ImageMemoryBarrier2
        {
            SType = StructureType.ImageMemoryBarrier2,
            SrcStageMask = before.Stages,
            SrcAccessMask = before.Access,
            DstStageMask = after.Stages,
            DstAccessMask = after.Access,
            OldLayout = before.Layout,
            NewLayout = after.Layout,
            SrcQueueFamilyIndex = Vk.QueueFamilyIgnored,
            DstQueueFamilyIndex = Vk.QueueFamilyIgnored,
            Image = texture.Handle,
            SubresourceRange = new ImageSubresourceRange(texture.Aspect, 0, (uint)texture.Description.MipLevels, 0, 1),
        };
        DependencyInfo dependency = new DependencyInfo
        {
            SType = StructureType.DependencyInfo,
            ImageMemoryBarrierCount = 1,
            PImageMemoryBarriers = &barrier,
        };
        _vk.CmdPipelineBarrier2(Handle, &dependency);
        texture.State = state;
    }

    public void Barrier(GpuBuffer buffer, ResourceState state)
    {
        VulkanResourceStates before = VulkanResourceStates.For(buffer.State);
        VulkanResourceStates after = VulkanResourceStates.For(state);
        BufferMemoryBarrier2 barrier = new BufferMemoryBarrier2
        {
            SType = StructureType.BufferMemoryBarrier2,
            SrcStageMask = before.Stages,
            SrcAccessMask = before.Access,
            DstStageMask = after.Stages,
            DstAccessMask = after.Access,
            SrcQueueFamilyIndex = Vk.QueueFamilyIgnored,
            DstQueueFamilyIndex = Vk.QueueFamilyIgnored,
            Buffer = buffer.Handle,
            Offset = 0,
            Size = Vk.WholeSize,
        };
        DependencyInfo dependency = new DependencyInfo
        {
            SType = StructureType.DependencyInfo,
            BufferMemoryBarrierCount = 1,
            PBufferMemoryBarriers = &barrier,
        };
        _vk.CmdPipelineBarrier2(Handle, &dependency);
        buffer.State = state;
    }

    /// <summary>
    /// One wait for every buffer at once, for a pass with many of its own: what was done with any of them as <paramref name="before"/>
    /// is over before any is used as <paramref name="after"/>. The buffers' own states stay as they were.
    /// </summary>
    public void Barrier(ResourceState before, ResourceState after)
    {
        VulkanResourceStates from = VulkanResourceStates.For(before);
        VulkanResourceStates to = VulkanResourceStates.For(after);
        MemoryBarrier2 barrier = new MemoryBarrier2
        {
            SType = StructureType.MemoryBarrier2,
            SrcStageMask = from.Stages,
            SrcAccessMask = from.Access,
            DstStageMask = to.Stages,
            DstAccessMask = to.Access,
        };
        DependencyInfo dependency = new DependencyInfo
        {
            SType = StructureType.DependencyInfo,
            MemoryBarrierCount = 1,
            PMemoryBarriers = &barrier,
        };
        _vk.CmdPipelineBarrier2(Handle, &dependency);
    }

    public void CopyBuffer(GpuBuffer source, long sourceOffset, GpuBuffer destination, long destinationOffset, long size)
    {
        BufferCopy region = new BufferCopy((ulong)sourceOffset, (ulong)destinationOffset, (ulong)size);
        _vk.CmdCopyBuffer(Handle, source.Handle, destination.Handle, 1, &region);
        MakeVisibleToHost(destination);
    }

    public void CopyBufferToTexture(GpuBuffer source, long sourceOffset, GpuTexture destination, int mipLevel = 0)
    {
        BufferImageCopy region = CreateTextureCopy(destination, sourceOffset, mipLevel);
        _vk.CmdCopyBufferToImage(Handle, source.Handle, destination.Handle, ImageLayout.TransferDstOptimal, 1, &region);
    }

    public void CopyBufferToTexture(GpuBuffer source, long sourceOffset, GpuTexture destination, int x, int y, int width, int height)
    {
        PixelFormat format = destination.Description.Format;
        int pitch = format.GetCopyRowPitch(width);
        ImageSubresourceLayers level = new ImageSubresourceLayers(destination.Aspect, 0, 0, 1);
        BufferImageCopy region = new BufferImageCopy
        {
            BufferOffset = (ulong)sourceOffset,
            BufferRowLength = (uint)(pitch / format.GetBytesPerPixel()),
            BufferImageHeight = (uint)height,
            ImageSubresource = level,
            ImageOffset = new Offset3D(x, y, 0),
            ImageExtent = new Extent3D((uint)width, (uint)height, 1),
        };
        _vk.CmdCopyBufferToImage(Handle, source.Handle, destination.Handle, ImageLayout.TransferDstOptimal, 1, &region);
    }

    public void CopyTextureToBuffer(GpuTexture source, GpuBuffer destination, long destinationOffset, int mipLevel = 0)
    {
        BufferImageCopy region = CreateTextureCopy(source, destinationOffset, mipLevel);
        _vk.CmdCopyImageToBuffer(Handle, source.Handle, ImageLayout.TransferSrcOptimal, destination.Handle, 1, &region);
        MakeVisibleToHost(destination);
    }

    public void CopyTexture(GpuTexture source, GpuTexture destination, int destinationX = 0, int destinationY = 0)
    {
        ImageSubresourceLayers fromLevel = new ImageSubresourceLayers(source.Aspect, 0, 0, 1);
        ImageSubresourceLayers toLevel = new ImageSubresourceLayers(destination.Aspect, 0, 0, 1);
        Extent3D extent = new Extent3D((uint)source.Description.Width, (uint)source.Description.Height, 1);
        Offset3D offset = new Offset3D(destinationX, destinationY, 0);
        ImageCopy region = new ImageCopy { SrcSubresource = fromLevel, DstSubresource = toLevel, DstOffset = offset, Extent = extent };
        _vk.CmdCopyImage(Handle, source.Handle, ImageLayout.TransferSrcOptimal, destination.Handle, ImageLayout.TransferDstOptimal, 1, &region);
    }

    public void CopyTextureRegion(GpuTexture source, GpuTexture destination, int x, int y, int width, int height)
    {
        CopyTextureRegion(source, x, y, destination, x, y, width, height);
    }

    public void CopyTextureRegion(GpuTexture source, int sourceX, int sourceY, GpuTexture destination, int destinationX, int destinationY, int width, int height)
    {
        ImageSubresourceLayers fromLevel = new ImageSubresourceLayers(source.Aspect, 0, 0, 1);
        ImageSubresourceLayers toLevel = new ImageSubresourceLayers(destination.Aspect, 0, 0, 1);
        Offset3D fromOffset = new Offset3D(sourceX, sourceY, 0);
        Offset3D toOffset = new Offset3D(destinationX, destinationY, 0);
        Extent3D extent = new Extent3D((uint)width, (uint)height, 1);
        ImageCopy region = new ImageCopy { SrcSubresource = fromLevel, SrcOffset = fromOffset, DstSubresource = toLevel, DstOffset = toOffset, Extent = extent };
        _vk.CmdCopyImage(Handle, source.Handle, ImageLayout.TransferSrcOptimal, destination.Handle, ImageLayout.TransferDstOptimal, 1, &region);
    }

    /// <summary>Starts drawing into the color targets, testing against the depth target; they are all one size.</summary>
    public void BeginRendering(ReadOnlySpan<ColorTarget> colorTargets, in DepthTarget depthTarget)
    {
        RenderingAttachmentInfo* colors = stackalloc RenderingAttachmentInfo[colorTargets.Length];
        WriteColorAttachments(colorTargets, colors);
        GpuTexture texture = depthTarget.Texture;
        ClearValue clear = new ClearValue(depthStencil: new ClearDepthStencilValue(depthTarget.ClearDepth, 0));
        RenderingAttachmentInfo depth = CreateAttachment(texture, ImageLayout.DepthStencilAttachmentOptimal, depthTarget.Load, clear);
        Extent2D extent = new Extent2D((uint)texture.Description.Width, (uint)texture.Description.Height);
        RenderingInfo info = CreateRenderingInfo(extent, colorTargets.Length, colors);
        info.PDepthAttachment = &depth;
        if (texture.Description.Format.HasStencil())
        {
            info.PStencilAttachment = &depth;
        }

        _vk.CmdBeginRendering(Handle, &info);
        _drawing = true;
    }

    /// <summary>Starts drawing into the color targets, all one size, with no depth.</summary>
    public void BeginRendering(ReadOnlySpan<ColorTarget> colorTargets)
    {
        RenderingAttachmentInfo* colors = stackalloc RenderingAttachmentInfo[colorTargets.Length];
        Extent2D extent = WriteColorAttachments(colorTargets, colors);
        RenderingInfo info = CreateRenderingInfo(extent, colorTargets.Length, colors);
        _vk.CmdBeginRendering(Handle, &info);
        _drawing = true;
    }

    public void EndRendering()
    {
        _drawing = false;
        _vk.CmdEndRendering(Handle);
    }

    /// <summary>Clears a rectangle of the first color target being drawn, in pixels from its top left.</summary>
    public void ClearColor(int x, int y, int width, int height, in Vector4 color)
    {
        ClearValue value = new ClearValue(new ClearColorValue(color.X, color.Y, color.Z, color.W));
        ClearAttachment attachment = new ClearAttachment(ImageAspectFlags.ColorBit, 0, value);
        Rect2D area = new Rect2D(new Offset2D(x, y), new Extent2D((uint)width, (uint)height));
        ClearRect rect = new ClearRect(area, 0, 1);
        _vk.CmdClearAttachments(Handle, 1, &attachment, 1, &rect);
    }

    /// <summary>Fills every pixel of the texture's first level with the colour, outside rendering; the texture must be in CopyDestination.</summary>
    /// <summary>Stretches the source over the whole destination, taking the nearest texel; the source must be in CopySource and the destination in CopyDestination.</summary>
    internal void BlitNearest(GpuTexture source, GpuTexture destination)
    {
        ImageSubresourceLayers fromLevel = new ImageSubresourceLayers(source.Aspect, 0, 0, 1);
        ImageSubresourceLayers toLevel = new ImageSubresourceLayers(destination.Aspect, 0, 0, 1);
        ImageBlit region = new ImageBlit();
        region.SrcSubresource = fromLevel;
        region.DstSubresource = toLevel;
        region.SrcOffsets.Element1 = new Offset3D(source.Description.Width, source.Description.Height, 1);
        region.DstOffsets.Element1 = new Offset3D(destination.Description.Width, destination.Description.Height, 1);
        _vk.CmdBlitImage(Handle, source.Handle, ImageLayout.TransferSrcOptimal, destination.Handle, ImageLayout.TransferDstOptimal, 1, &region, Filter.Nearest);
    }

    internal void ClearImage(GpuTexture texture, in Vector4 color)
    {
        ClearColorValue value = new ClearColorValue(color.X, color.Y, color.Z, color.W);
        ImageSubresourceRange range = new ImageSubresourceRange(ImageAspectFlags.ColorBit, 0, 1, 0, 1);
        _vk.CmdClearColorImage(Handle, texture.Handle, ImageLayout.TransferDstOptimal, &value, 1, &range);
    }

    public void ClearDepth(int x, int y, int width, int height, float depth = 1)
    {
        ClearValue value = new ClearValue(depthStencil: new ClearDepthStencilValue(depth, 0));
        ClearAttachment attachment = new ClearAttachment(ImageAspectFlags.DepthBit, 0, value);
        Rect2D area = new Rect2D(new Offset2D(x, y), new Extent2D((uint)width, (uint)height));
        ClearRect rect = new ClearRect(area, 0, 1);
        _vk.CmdClearAttachments(Handle, 1, &attachment, 1, &rect);
    }

    public void SetViewport(in Viewport viewport)
    {
        // A negative height flips y, so clip space is y-up, as the HLSL shaders expect (core since Vulkan 1.1).
        Silk.NET.Vulkan.Viewport flipped = new Silk.NET.Vulkan.Viewport(viewport.X, viewport.Y + viewport.Height, viewport.Width, -viewport.Height, viewport.MinDepth, viewport.MaxDepth);
        _vk.CmdSetViewport(Handle, 0, 1, &flipped);
    }

    public void SetScissor(int x, int y, int width, int height)
    {
        Rect2D scissor = new Rect2D(new Offset2D(x, y), new Extent2D((uint)width, (uint)height));
        _vk.CmdSetScissor(Handle, 0, 1, &scissor);
    }

    public void SetPipeline(GpuPipeline pipeline)
    {
        _vk.CmdBindPipeline(Handle, pipeline.BindPoint, pipeline.Handle);
    }

    public void SetIndexBuffer(GpuBuffer buffer, IndexFormat format, long offset = 0)
    {
        _vk.CmdBindIndexBuffer(Handle, buffer.Handle, (ulong)offset, format.ToVulkan());
    }

    public void PushConstants<T>(in T data)
        where T : unmanaged
    {
        int size = Unsafe.SizeOf<T>();
        if (size > GraphicsLimits.PushConstantSize || size % sizeof(uint) != 0)
        {
            throw new ArgumentException("Push constants are a multiple of 4 bytes, at most " + GraphicsLimits.PushConstantSize + "; " + typeof(T).Name + " has " + size + ".", nameof(data));
        }

        fixed (T* pointer = &data)
        {
            _vk.CmdPushConstants(Handle, _device.Bindless.PipelineLayout, ShaderStageFlags.All, 0, (uint)size, pointer);
        }
    }

    public void Draw(int vertexCount, int instanceCount = 1, int firstVertex = 0, int firstInstance = 0)
    {
        _vk.CmdDraw(Handle, (uint)vertexCount, (uint)instanceCount, (uint)firstVertex, (uint)firstInstance);
    }

    public void Dispatch(int groupsX, int groupsY = 1, int groupsZ = 1)
    {
        _vk.CmdDispatch(Handle, (uint)groupsX, (uint)groupsY, (uint)groupsZ);
    }

    /// <summary>Dispatches the three group counts found at the offset of the buffer.</summary>
    public void DispatchIndirect(GpuBuffer arguments, long offset = 0)
    {
        _vk.CmdDispatchIndirect(Handle, arguments.Handle, (ulong)offset);
    }

    public void DrawIndexed(int indexCount, int instanceCount = 1, int firstIndex = 0, int vertexOffset = 0, int firstInstance = 0)
    {
        _vk.CmdDrawIndexed(Handle, (uint)indexCount, (uint)instanceCount, (uint)firstIndex, vertexOffset, (uint)firstInstance);
    }

    /// <summary>Draws as many rows of arguments as follow one another from the offset on.</summary>
    public void DrawIndexedIndirect(GpuBuffer arguments, long offset = 0, int count = 1)
    {
        _vk.CmdDrawIndexedIndirect(Handle, arguments.Handle, (ulong)offset, (uint)count, 20);
    }

    /// <summary>
    /// Builds or refits the meshes' structures, as many at once as <see cref="ScratchLimit"/> bytes of this list's scratch memory hold.
    /// </summary>
    public void BuildBottomLevels(ReadOnlySpan<BottomLevelBuild> builds)
    {
        if (builds.IsEmpty)
        {
            return;
        }

        EnsureBuildCapacity(builds.Length);
        int first = 0;
        ulong scratchSize = 0;
        for (int index = 0; index < builds.Length; index++)
        {
            ref readonly BottomLevelBuild build = ref builds[index];
            CheckBottomLevel(build);
            ulong needed = build.Structure.BuildScratchSize;
            if (build.Refit)
            {
                needed = build.Structure.UpdateScratchSize;
            }

            ulong offset = AlignScratch(scratchSize);
            if (index > first && offset + needed > ScratchLimit)
            {
                BuildTogether(builds.Slice(first, index - first), scratchSize);
                first = index;
                offset = 0;
            }

            _buildScratchOffsets[index - first] = offset;
            scratchSize = offset + needed;
        }

        BuildTogether(builds.Slice(first), scratchSize);
    }

    private void BuildTogether(ReadOnlySpan<BottomLevelBuild> builds, ulong scratchSize)
    {
        KhrAccelerationStructure extension = _device.RequireAccelerationStructures();
        int count = builds.Length;
        ulong scratch = EnsureScratch(scratchSize);
        AccelerationStructureBuildRangeInfoKHR** rangePointers = stackalloc AccelerationStructureBuildRangeInfoKHR*[count];
        fixed (AccelerationStructureGeometryKHR* geometries = _buildGeometries)
        fixed (AccelerationStructureBuildGeometryInfoKHR* infos = _buildInfos)
        fixed (AccelerationStructureBuildRangeInfoKHR* ranges = _buildRanges)
        {
            for (int index = 0; index < count; index++)
            {
                ref readonly BottomLevelBuild build = ref builds[index];
                GpuAccelerationStructure structure = build.Structure;
                BottomLevelGeometry geometry = build.Geometry;
                geometries[index] = GpuAccelerationStructure.DescribeTriangles(geometry.Vertices.DeviceAddress + (ulong)geometry.FirstVertexByte, geometry.VertexCount, geometry.VertexStride, geometry.Indices.DeviceAddress);
                AccelerationStructureKHR source = default;
                if (build.Refit)
                {
                    source = structure.Handle;
                }

                infos[index] = new AccelerationStructureBuildGeometryInfoKHR
                {
                    SType = StructureType.AccelerationStructureBuildGeometryInfoKhr,
                    Type = AccelerationStructureTypeKHR.BottomLevelKhr,
                    Flags = GpuAccelerationStructure.GetBottomLevelFlags(structure.Refittable),
                    Mode = GetBuildMode(build.Refit),
                    SrcAccelerationStructure = source,
                    DstAccelerationStructure = structure.Handle,
                    GeometryCount = 1,
                    PGeometries = geometries + index,
                    ScratchData = new DeviceOrHostAddressKHR { DeviceAddress = scratch + _buildScratchOffsets[index] },
                };
                ranges[index] = new AccelerationStructureBuildRangeInfoKHR { PrimitiveCount = (uint)(geometry.IndexCount / 3), PrimitiveOffset = (uint)(geometry.FirstIndex * sizeof(uint)) };
                rangePointers[index] = ranges + index;
            }

            WaitBeforeBuilds();
            extension.CmdBuildAccelerationStructures(Handle, (uint)count, infos, rangePointers);
            MakeBuildsReadable();
        }

        for (int index = 0; index < count; index++)
        {
            builds[index].Structure.Built = true;
        }
    }

    /// <summary>Copies a built structure into one of the least size it needs; <see cref="FinishCopies"/> comes after the last.</summary>
    internal void CopyCompacted(GpuAccelerationStructure whole, GpuAccelerationStructure compact)
    {
        CopyAccelerationStructureInfoKHR info = new CopyAccelerationStructureInfoKHR();
        info.SType = StructureType.CopyAccelerationStructureInfoKhr;
        info.Src = whole.Handle;
        info.Dst = compact.Handle;
        info.Mode = CopyAccelerationStructureModeKHR.CompactKhr;
        _device.RequireAccelerationStructures().CmdCopyAccelerationStructure(Handle, &info);
        compact.Built = true;
    }

    /// <summary>Later builds and rays read the structures copied before.</summary>
    internal void FinishCopies()
    {
        MakeBuildsReadable();
    }

    public void BuildTopLevel(GpuAccelerationStructure structure, GpuBuffer instances, int instanceCount)
    {
        KhrAccelerationStructure extension = _device.RequireAccelerationStructures();
        if (structure.Type != AccelerationStructureTypeKHR.TopLevelKhr)
        {
            throw new ArgumentException("Only a top-level structure is built from instances.", nameof(structure));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(instanceCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(instanceCount, structure.InstanceCapacity);
        if (instances.DeviceAddress == 0)
        {
            throw new ArgumentException("The instances' buffer needs " + nameof(BufferUsage.AccelerationStructureInput) + ".", nameof(instances));
        }

        ulong scratch = EnsureScratch(structure.BuildScratchSize);
        AccelerationStructureGeometryKHR geometry = GpuAccelerationStructure.DescribeInstances(instances.DeviceAddress);
        AccelerationStructureBuildGeometryInfoKHR info = new AccelerationStructureBuildGeometryInfoKHR
        {
            SType = StructureType.AccelerationStructureBuildGeometryInfoKhr,
            Type = AccelerationStructureTypeKHR.TopLevelKhr,
            Flags = GpuAccelerationStructure.TopLevelFlags,
            Mode = BuildAccelerationStructureModeKHR.BuildKhr,
            DstAccelerationStructure = structure.Handle,
            GeometryCount = 1,
            PGeometries = &geometry,
            ScratchData = new DeviceOrHostAddressKHR { DeviceAddress = scratch },
        };
        AccelerationStructureBuildRangeInfoKHR range = new AccelerationStructureBuildRangeInfoKHR { PrimitiveCount = (uint)instanceCount };
        AccelerationStructureBuildRangeInfoKHR* rangePointer = &range;
        WaitBeforeBuilds();
        extension.CmdBuildAccelerationStructures(Handle, 1, &info, &rangePointer);
        MakeBuildsReadable();
        structure.Built = true;
    }

    /// <summary>
    /// Fills every mip level below the top one by blitting from the level above with linear filtering. Every level must be in
    /// CopyDestination, as after copying the top level in, and they stay there.
    /// </summary>
    internal void FillMipLevels(GpuTexture texture)
    {
        TextureDescription description = texture.Description;
        for (int level = 1; level < description.MipLevels; level++)
        {
            uint source = (uint)(level - 1);
            MoveMipLevel(texture, source, ImageLayout.TransferDstOptimal, AccessFlags2.TransferWriteBit, ImageLayout.TransferSrcOptimal, AccessFlags2.TransferReadBit);
            TextureDescription from = description.GetMipDescription(level - 1);
            TextureDescription to = description.GetMipDescription(level);
            ImageBlit2 region = new ImageBlit2
            {
                SType = StructureType.ImageBlit2,
                SrcSubresource = new ImageSubresourceLayers(texture.Aspect, source, 0, 1),
                DstSubresource = new ImageSubresourceLayers(texture.Aspect, (uint)level, 0, 1),
            };
            region.SrcOffsets[1] = new Offset3D(from.Width, from.Height, 1);
            region.DstOffsets[1] = new Offset3D(to.Width, to.Height, 1);
            BlitImageInfo2 blit = new BlitImageInfo2
            {
                SType = StructureType.BlitImageInfo2,
                SrcImage = texture.Handle,
                SrcImageLayout = ImageLayout.TransferSrcOptimal,
                DstImage = texture.Handle,
                DstImageLayout = ImageLayout.TransferDstOptimal,
                RegionCount = 1,
                PRegions = &region,
                Filter = Filter.Linear,
            };
            _vk.CmdBlitImage2(Handle, &blit);
            MoveMipLevel(texture, source, ImageLayout.TransferSrcOptimal, AccessFlags2.TransferReadBit, ImageLayout.TransferDstOptimal, AccessFlags2.TransferWriteBit);
        }
    }

    /// <summary>Lets go of the list once the GPU has finished its last submission.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _device.Lists.Drop(Number);
        ReleaseReplacedScratch();
        if (_scratch != null)
        {
            _scratch.Dispose();
        }

        _device.ReleaseLater(ReleaseKind.CommandPool, _pool.Handle);
        if (_timed)
        {
            _device.ReleaseLater(ReleaseKind.QueryPool, _queries.Handle);
        }
    }

    /// <summary>Writes the query once the GPU has finished everything recorded before it.</summary>
    private void WriteTimestamp(int query)
    {
        if (_timed)
        {
            _vk.CmdWriteTimestamp2(Handle, PipelineStageFlags2.AllCommandsBit, _queries, (uint)query);
        }
    }

    /// <summary>
    /// Turns the timestamps of the last recording into timings when that recording was submitted, which Begin has waited for, and
    /// forgets its timers.
    /// </summary>
    private void ReadTimings()
    {
        _timingCount = 0;
        bool submitted = SubmissionValue != _readSubmission;
        _readSubmission = SubmissionValue;
        int count = _timerCount;
        if (_timed && submitted && count > 0)
        {
            int queryCount = count * QueriesPerTimer;
            Result result;
            fixed (ulong* data = _timestamps)
            {
                nuint size = (nuint)(queryCount * sizeof(ulong));
                result = _vk.GetQueryPoolResults(_device.Handle, _queries, 0, (uint)queryCount, size, data, sizeof(ulong), QueryResultFlags.Result64Bit);
            }

            if (result == Result.Success)
            {
                AddTimings(count);
            }
        }

        _timerCount = 0;
        _openTimerCount = 0;
    }

    private void AddTimings(int count)
    {
        _timingCount = count;
        ulong mask = _device.TimestampMask;
        double millisecondsPerTick = _device.TimestampPeriod / 1_000_000.0;
        ulong first = _timestamps[0] & mask;
        for (int index = 0; index < count; index++)
        {
            ulong start = _timestamps[index * QueriesPerTimer] & mask;
            ulong end = _timestamps[(index * QueriesPerTimer) + 1] & mask;
            double startMilliseconds = (start - first) * millisecondsPerTick;
            double milliseconds = (end - start) * millisecondsPerTick;
            _timings[index] = new GpuTiming(_timerNames[index], _timerDepths[index], startMilliseconds, milliseconds);
        }
    }

    private static void CheckBottomLevel(in BottomLevelBuild build)
    {
        BottomLevelGeometry geometry = build.Geometry;
        if (build.Structure.Type != AccelerationStructureTypeKHR.BottomLevelKhr)
        {
            throw new ArgumentException("Only a bottom-level structure is built from triangles.", nameof(build));
        }

        if (geometry.VertexCount > build.Structure.VertexCount || geometry.IndexCount > build.Structure.IndexCount || geometry.IndexCount % 3 != 0)
        {
            throw new ArgumentException("The structure holds up to " + build.Structure.VertexCount + " vertices and " + build.Structure.IndexCount + " indices of whole triangles; got " + geometry.VertexCount + " and " + geometry.IndexCount + ".", nameof(build));
        }

        long lastIndex = ((long)geometry.FirstIndex + geometry.IndexCount) * sizeof(uint);
        if (geometry.FirstIndex < 0 || lastIndex > geometry.Indices.Description.Size)
        {
            throw new ArgumentException("The indices from " + geometry.FirstIndex + " on run past the end of their buffer.", nameof(build));
        }

        long lastVertex = geometry.FirstVertexByte + ((long)geometry.VertexCount * geometry.VertexStride);
        if (geometry.FirstVertexByte < 0 || lastVertex > geometry.Vertices.Description.Size)
        {
            throw new ArgumentException("The vertices from byte " + geometry.FirstVertexByte + " on run past the end of their buffer.", nameof(build));
        }

        if (geometry.Vertices.DeviceAddress == 0 || geometry.Indices.DeviceAddress == 0)
        {
            throw new ArgumentException("The vertices' and indices' buffers need " + nameof(BufferUsage.AccelerationStructureInput) + ".", nameof(build));
        }

        if (build.Refit && (!build.Structure.Refittable || !build.Structure.Built))
        {
            throw new InvalidOperationException("Only a refittable structure that was built can be refitted.");
        }
    }

    private static BuildAccelerationStructureModeKHR GetBuildMode(bool refit)
    {
        if (refit)
        {
            return BuildAccelerationStructureModeKHR.UpdateKhr;
        }

        return BuildAccelerationStructureModeKHR.BuildKhr;
    }

    /// <summary>Grows the batch arrays to hold the builds, doubling, so a frame's builds reuse them.</summary>
    private void EnsureBuildCapacity(int count)
    {
        if (_buildInfos.Length >= count)
        {
            return;
        }

        int capacity = (int)BitOperations.RoundUpToPowerOf2((uint)count);
        _buildGeometries = new AccelerationStructureGeometryKHR[capacity];
        _buildInfos = new AccelerationStructureBuildGeometryInfoKHR[capacity];
        _buildRanges = new AccelerationStructureBuildRangeInfoKHR[capacity];
        _buildScratchOffsets = new ulong[capacity];
    }

    private ulong AlignScratch(ulong offset)
    {
        ulong alignment = _device.ScratchAlignment;
        return (offset + alignment - 1) / alignment * alignment;
    }

    /// <summary>
    /// The aligned address of scratch memory of at least the size; a larger buffer replaces a smaller one, which builds recorded
    /// before may still use, so it is released only once they have run. Builds in one list share it: each waits for the one before.
    /// </summary>
    private ulong EnsureScratch(ulong size)
    {
        ulong alignment = _device.ScratchAlignment;
        ulong needed = size + alignment;
        if (_scratch == null || (ulong)_scratch.Description.Size < needed)
        {
            if (_scratch != null)
            {
                _replacedScratch.Add(_scratch);
            }

            ulong capacity = BitOperations.RoundUpToPowerOf2(Math.Max(needed, 1));
            BufferDescription description = new BufferDescription((long)capacity, BufferUsage.None);
            description.Name = "Acceleration structure scratch";
            _scratch = new GpuBuffer(_device, description, BufferUsageFlags.StorageBufferBit | BufferUsageFlags.ShaderDeviceAddressBit);
            _scratchAddress = AlignScratch(_scratch.DeviceAddress);
        }

        return _scratchAddress;
    }

    /// <summary>Releases the scratch larger buffers replaced, once the GPU is done with the list that recorded builds in it.</summary>
    private void ReleaseReplacedScratch()
    {
        for (int index = 0; index < _replacedScratch.Count; index++)
        {
            _replacedScratch[index].Dispose();
        }

        _replacedScratch.Clear();
    }

    /// <summary>Builds read what every earlier command wrote, and write only after earlier reads and builds are done.</summary>
    private void WaitBeforeBuilds()
    {
        MemoryBarrier2 barrier = new MemoryBarrier2
        {
            SType = StructureType.MemoryBarrier2,
            SrcStageMask = PipelineStageFlags2.AllCommandsBit,
            SrcAccessMask = AccessFlags2.MemoryWriteBit,
            DstStageMask = PipelineStageFlags2.AccelerationStructureBuildBitKhr,
            DstAccessMask = AccessFlags2.AccelerationStructureReadBitKhr | AccessFlags2.AccelerationStructureWriteBitKhr | AccessFlags2.ShaderReadBit,
        };
        PipelineBarrier(barrier);
    }

    /// <summary>Later builds and shaders' ray queries read what the builds wrote.</summary>
    private void MakeBuildsReadable()
    {
        MemoryBarrier2 barrier = new MemoryBarrier2
        {
            SType = StructureType.MemoryBarrier2,
            SrcStageMask = PipelineStageFlags2.AccelerationStructureBuildBitKhr,
            SrcAccessMask = AccessFlags2.AccelerationStructureWriteBitKhr,
            DstStageMask = PipelineStageFlags2.AccelerationStructureBuildBitKhr | PipelineStageFlags2.VertexShaderBit | PipelineStageFlags2.FragmentShaderBit | PipelineStageFlags2.ComputeShaderBit,
            DstAccessMask = AccessFlags2.AccelerationStructureReadBitKhr,
        };
        PipelineBarrier(barrier);
    }

    private void PipelineBarrier(in MemoryBarrier2 barrier)
    {
        fixed (MemoryBarrier2* pointer = &barrier)
        {
            DependencyInfo dependency = new DependencyInfo
            {
                SType = StructureType.DependencyInfo,
                MemoryBarrierCount = 1,
                PMemoryBarriers = pointer,
            };
            _vk.CmdPipelineBarrier2(Handle, &dependency);
        }
    }

    private void MoveMipLevel(GpuTexture texture, uint level, ImageLayout oldLayout, AccessFlags2 oldAccess, ImageLayout newLayout, AccessFlags2 newAccess)
    {
        ImageMemoryBarrier2 barrier = new ImageMemoryBarrier2
        {
            SType = StructureType.ImageMemoryBarrier2,
            SrcStageMask = PipelineStageFlags2.AllTransferBit,
            SrcAccessMask = oldAccess,
            DstStageMask = PipelineStageFlags2.AllTransferBit,
            DstAccessMask = newAccess,
            OldLayout = oldLayout,
            NewLayout = newLayout,
            SrcQueueFamilyIndex = Vk.QueueFamilyIgnored,
            DstQueueFamilyIndex = Vk.QueueFamilyIgnored,
            Image = texture.Handle,
            SubresourceRange = new ImageSubresourceRange(texture.Aspect, level, 1, 0, 1),
        };
        DependencyInfo dependency = new DependencyInfo
        {
            SType = StructureType.DependencyInfo,
            ImageMemoryBarrierCount = 1,
            PImageMemoryBarriers = &barrier,
        };
        _vk.CmdPipelineBarrier2(Handle, &dependency);
    }

    /// <summary>Fills one attachment per color target and returns their size.</summary>
    private static Extent2D WriteColorAttachments(ReadOnlySpan<ColorTarget> colorTargets, RenderingAttachmentInfo* colors)
    {
        Extent2D extent = default;
        for (int index = 0; index < colorTargets.Length; index++)
        {
            ref readonly ColorTarget target = ref colorTargets[index];
            GpuTexture texture = target.Texture;
            ClearColorValue color = new ClearColorValue(target.ClearColor.X, target.ClearColor.Y, target.ClearColor.Z, target.ClearColor.W);
            ClearValue clear = new ClearValue(color);
            colors[index] = CreateAttachment(texture, ImageLayout.ColorAttachmentOptimal, target.Load, clear);
            extent = new Extent2D((uint)texture.Description.Width, (uint)texture.Description.Height);
        }

        return extent;
    }

    private static RenderingInfo CreateRenderingInfo(Extent2D extent, int colorCount, RenderingAttachmentInfo* colors)
    {
        return new RenderingInfo
        {
            SType = StructureType.RenderingInfo,
            RenderArea = new Rect2D(new Offset2D(0, 0), extent),
            LayerCount = 1,
            ColorAttachmentCount = (uint)colorCount,
            PColorAttachments = colors,
        };
    }

    private static RenderingAttachmentInfo CreateAttachment(GpuTexture texture, ImageLayout layout, LoadAction load, ClearValue clear)
    {
        return new RenderingAttachmentInfo
        {
            SType = StructureType.RenderingAttachmentInfo,
            ImageView = texture.View,
            ImageLayout = layout,
            LoadOp = load.ToVulkan(),
            StoreOp = AttachmentStoreOp.Store,
            ClearValue = clear,
        };
    }

    private static BufferImageCopy CreateTextureCopy(GpuTexture texture, long bufferOffset, int mipLevel)
    {
        // Row length and image height count texels, whole blocks of them for block-compressed formats.
        TextureDescription description = texture.Description.GetMipDescription(mipLevel);
        PixelFormat format = description.Format;
        int pitch = format.GetCopyRowPitch(description.Width);
        int texelsPerRow;
        int rows;
        if (format.IsBlockCompressed())
        {
            int bytesPerBlock = format.GetRowSize(BlockTexels);
            texelsPerRow = pitch / bytesPerBlock * BlockTexels;
            rows = format.GetRowCount(description.Height) * BlockTexels;
        }
        else
        {
            texelsPerRow = pitch / format.GetBytesPerPixel();
            rows = description.Height;
        }

        return new BufferImageCopy
        {
            BufferOffset = (ulong)bufferOffset,
            BufferRowLength = (uint)texelsPerRow,
            BufferImageHeight = (uint)rows,
            ImageSubresource = new ImageSubresourceLayers(texture.Aspect, (uint)mipLevel, 0, 1),
            ImageExtent = new Extent3D((uint)description.Width, (uint)description.Height, 1),
        };
    }

    /// <summary>Copies into readback memory become visible to the CPU once the submission completes.</summary>
    private void MakeVisibleToHost(GpuBuffer destination)
    {
        if (destination.Description.Memory != MemoryLocation.Readback)
        {
            return;
        }

        MemoryBarrier2 barrier = new MemoryBarrier2
        {
            SType = StructureType.MemoryBarrier2,
            SrcStageMask = PipelineStageFlags2.AllTransferBit,
            SrcAccessMask = AccessFlags2.TransferWriteBit,
            DstStageMask = PipelineStageFlags2.HostBit,
            DstAccessMask = AccessFlags2.HostReadBit,
        };
        DependencyInfo dependency = new DependencyInfo
        {
            SType = StructureType.DependencyInfo,
            MemoryBarrierCount = 1,
            PMemoryBarriers = &barrier,
        };
        _vk.CmdPipelineBarrier2(Handle, &dependency);
    }
}
