using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Microsoft.Extensions.Logging;
using Silk.NET.Core;
using Silk.NET.Core.Native;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.EXT;
using Silk.NET.Vulkan.Extensions.KHR;

using Straylight.Engine.Managers.Graphics.AccelerationStructures;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Presentation;
using Straylight.Engine.Managers.Graphics.Resources;
using Straylight.Engine.Managers.Graphics.Samplers;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Managers.Graphics.Upscaling;
using Straylight.Engine.Managers.Graphics.Vulkan;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Logging;

using SamplerAddressMode = Straylight.Engine.Managers.Graphics.Samplers.SamplerAddressMode;
using VkBuffer = Silk.NET.Vulkan.Buffer;
using VkSemaphore = Silk.NET.Vulkan.Semaphore;

namespace Straylight.Engine.Managers.Graphics.Devices;

/// <summary>
/// The GPU, on Vulkan 1.3: one graphics queue, a timeline semaphore counting submissions, the bindless tables, and GPU objects
/// let go of once the GPU has finished with them. It needs dynamic rendering, synchronization2 and descriptor indexing; it presents
/// to windows where the driver has the surface and swapchain extensions, and traces rays where it has acceleration structures and
/// ray queries. Every GPU object is made here.
/// </summary>
public sealed unsafe class GraphicsDevice : IDisposable
{
    private const string ValidationLayer = "VK_LAYER_KHRONOS_validation";
    private const string RayQueryExtension = "VK_KHR_ray_query";

    /// <summary>The most addresses and vendor entries read from a driver's fault report.</summary>
    private const uint MostFaultEntries = 16;
    private const string WaylandSurfaceExtension = "VK_KHR_wayland_surface";
    private const int MessageCharacters = 2048;

    /// <summary>The GPU's name.</summary>
    public readonly string AdapterName;

    /// <summary>What it can do beyond what every Vulkan 1.3 GPU does.</summary>
    public readonly GraphicsFeatures Features;

    /// <summary>
    /// The format with depth and a stencil the GPU draws into: <see cref="PixelFormat.Depth24UNormStencil8"/> where it has it, else
    /// <see cref="PixelFormat.Depth32FloatStencil8"/> (AMD's GPUs keep no 24-bit depth).
    /// </summary>
    public readonly PixelFormat StencilFormat;

    /// <summary>The most texels a sampler blends along a slant on this GPU (anisotropic filtering); 1 where it has none.</summary>
    public readonly float MaxAnisotropy = 1;

    /// <summary>The thread that made the device, on which files that go to the GPU are loaded.</summary>
    public readonly MainThread MainThread = MainThread.Here();

    internal readonly Vk Vk;
    internal readonly Instance Instance;
    internal readonly PhysicalDevice PhysicalDevice;
    internal readonly Device Handle;
    internal readonly uint QueueFamily;
    internal readonly Queue Queue;
    internal readonly VulkanBindlessTables Bindless;

    /// <summary>The alignment of the scratch memory acceleration structure builds take; 0 without ray queries.</summary>
    internal readonly uint ScratchAlignment;

    /// <summary>Nanoseconds per timestamp tick; 0 without <see cref="GraphicsFeatures.Timestamps"/>.</summary>
    internal readonly float TimestampPeriod;

    /// <summary>The bits of a timestamp the queue writes; the rest are undefined.</summary>
    internal readonly ulong TimestampMask;

    private const uint NoMemoryType = uint.MaxValue;

    private readonly LogCategory _log;
    private readonly ExtDebugUtils? _debugUtils;
    private readonly DebugUtilsMessengerEXT _messenger;
    private readonly GCHandle _self;
    private readonly VkSemaphore _timeline;
    private readonly PhysicalDeviceMemoryProperties _memoryProperties;
    private readonly Dictionary<ulong, ulong> _allocations;
    private readonly VulkanReleases _releases;
    private readonly CommandList _uploadCommands;
    private readonly KhrAccelerationStructure? _accelerationStructures;
    private readonly GpuTexture _placeholderTexture;
    private readonly GpuBuffer _placeholderBuffer;
    private readonly GpuSampler _placeholderSampler;
    private readonly GpuAccelerationStructure? _placeholderScene;
    private readonly Dlss? _dlss;
    private readonly bool _standInUpscaler;

    /// <summary>For tests: what the stand-in for DLSS answers with (see <see cref="UpscalerAnswers"/>).</summary>
    internal UpscalerAnswers StandInAnswers;

    /// <summary>The one pipeline cache every pipeline is made with.</summary>
    internal readonly GpuPipelineCache Pipelines;
    private long _allocatedBytes;
    private ulong _submitted;
    private ulong _acquireValue;
    private bool _canPresent;
    private bool _canShare;
    private bool _disposed;
    private bool _reportsFaults;
    private readonly ExtDeviceFault? _faults;
    private volatile bool _lost;
    private string _lostReason = "";

    /// <summary>Opens the best GPU there is: a discrete one, else an integrated one; throws <see cref="GraphicsUnavailableException"/> when none can run the engine.</summary>
    public GraphicsDevice(GraphicsDeviceOptions options, LogCategory log)
    {
        _log = log;
        WaitTimeout = TimeSpan.FromSeconds(Math.Max(1, options.WaitSeconds));
        _allocations = new Dictionary<ulong, ulong>();
        _releases = new VulkanReleases(256);
        _self = GCHandle.Alloc(this, GCHandleType.Weak);
        Vk = LoadVulkan();

        bool validation = options.Validation && HasLayer(ValidationLayer);
        if (options.Validation && !validation)
        {
            _log.Write(LogLevel.Warning, "The Vulkan validation layer (VK_LAYER_KHRONOS_validation) is not installed; running without validation.");
        }

        Dlss? dlss = null;
        if ((options.Features & GraphicsFeatures.Dlss) != 0)
        {
            bool rayReconstruction = (options.Features & GraphicsFeatures.RayReconstruction) != 0;
            dlss = Dlss.TryLoad(Vk, _log, rayReconstruction);
        }

        string[] dlssInstanceExtensions = Array.Empty<string>();
        if (dlss != null)
        {
            dlssInstanceExtensions = dlss.InstanceExtensions;
        }

        Instance = CreateInstance(validation, dlssInstanceExtensions);
        try
        {
            ExtDebugUtils debugUtils;
            if (validation && Vk.TryGetInstanceExtension(Instance, out debugUtils))
            {
                _debugUtils = debugUtils;
                _messenger = CreateMessenger(debugUtils);
            }

            PhysicalDevice = SelectPhysicalDevice(options.Adapter, out QueueFamily);
            PhysicalDeviceProperties properties;
            Vk.GetPhysicalDeviceProperties(PhysicalDevice, out properties);
            AdapterName = SilkMarshal.PtrToString((nint)properties.DeviceName) ?? "Vulkan device";
            Vk.GetPhysicalDeviceMemoryProperties(PhysicalDevice, out _memoryProperties);
            StencilFormat = ChooseStencilFormat(PhysicalDevice);
            PhysicalDeviceFeatures has;
            Vk.GetPhysicalDeviceFeatures(PhysicalDevice, out has);
            if (has.SamplerAnisotropy && !options.WithoutAnisotropy)
            {
                MaxAnisotropy = Math.Max(properties.Limits.MaxSamplerAnisotropy, 1);
            }

            uint timestampBits = GetTimestampBits(PhysicalDevice, QueueFamily);
            if (timestampBits > 0 && properties.Limits.TimestampPeriod > 0)
            {
                Features |= GraphicsFeatures.Timestamps;
                TimestampPeriod = properties.Limits.TimestampPeriod;
                TimestampMask = ulong.MaxValue >> (64 - (int)Math.Min(timestampBits, 64));
            }

            if ((options.Features & GraphicsFeatures.RayQueries) != 0 && HasRayQueries(PhysicalDevice))
            {
                Features |= GraphicsFeatures.RayQueries;
            }

            bool rayQueries = (Features & GraphicsFeatures.RayQueries) != 0;
            string[]? dlssDeviceExtensions = null;
            if (dlss != null)
            {
                dlssDeviceExtensions = dlss.GetDeviceExtensions(Vk, Instance, PhysicalDevice);
            }

            string[] deviceExtensions = Array.Empty<string>();
            if (dlssDeviceExtensions != null)
            {
                deviceExtensions = dlssDeviceExtensions;
            }

            Handle = CreateDevice(rayQueries, deviceExtensions);
            if (dlss != null && dlssDeviceExtensions != null && dlss.Start(Vk, Instance, PhysicalDevice, Handle))
            {
                _dlss = dlss;
                Features |= GraphicsFeatures.Dlss;
                if (dlss.HasRayReconstruction)
                {
                    Features |= GraphicsFeatures.RayReconstruction;
                }
            }
            else if (dlss != null)
            {
                dlss.Dispose();
            }

            if (_dlss == null && options.StandInUpscaler)
            {
                _standInUpscaler = true;
                Features |= GraphicsFeatures.Dlss;
            }

            Vk.GetDeviceQueue(Handle, QueueFamily, 0, out Queue);
            _timeline = CreateTimeline();
            Pipelines = new GpuPipelineCache(Vk, Handle, properties, options.PipelineCacheFolder, options.StandInPipelineCache, _log);
            if (_reportsFaults)
            {
                Vk.TryGetDeviceExtension(Instance, Handle, out _faults);
            }

            PhysicalDeviceAccelerationStructurePropertiesKHR rayLimits;
            PhysicalDeviceVulkan12Properties limits = GetVulkan12Properties(rayQueries, out rayLimits);
            uint accelerationStructureSlots = 0;
            if (rayQueries)
            {
                Vk.TryGetDeviceExtension(Instance, Handle, out _accelerationStructures);
                ScratchAlignment = Math.Max(rayLimits.MinAccelerationStructureScratchOffsetAlignment, 1);
                accelerationStructureSlots = Math.Min(GraphicsLimits.BindlessAccelerationStructureCapacity, rayLimits.MaxDescriptorSetUpdateAfterBindAccelerationStructures);
            }

            Bindless = new VulkanBindlessTables(Vk, Handle, limits, accelerationStructureSlots);
            _uploadCommands = new CommandList(this);

            // Slot 0 of each bindless table, so shaders reading a missing resource get zeros.
            TextureDescription textureDescription = new TextureDescription(1, 1, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead);
            textureDescription.Name = "Bindless placeholder";
            _placeholderTexture = CreateTexture(textureDescription, new byte[4]);
            Bindless.WriteTexture(BindlessIndex.None, _placeholderTexture.View);
            BufferDescription bufferDescription = new BufferDescription(16, BufferUsage.ShaderRead);
            bufferDescription.Name = "Bindless placeholder";
            _placeholderBuffer = CreateBuffer(bufferDescription, new byte[16]);
            Bindless.WriteBuffer(BindlessIndex.None, _placeholderBuffer.Handle);
            SamplerDescription samplerDescription = new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Clamp);
            _placeholderSampler = CreateSampler(samplerDescription);
            Bindless.WriteSampler(BindlessIndex.None, _placeholderSampler.Handle);
            if (rayQueries)
            {
                _placeholderScene = CreateEmptyScene();
            }

            if (options.StandInFailure)
            {
                throw new GraphicsUnavailableException("The stand-in for a driver that fails late.");
            }

            if (_log.IsOn(LogLevel.Information))
            {
                LogOpened();
            }
        }
        catch
        {
            // A step that fails gives back what the steps before it made: the instance, the device and all on it.
            Dispose();
            throw;
        }
    }

    /// <summary>Whether the instance has a window surface extension and the device the swapchain extension.</summary>
    internal bool CanPresent => _canPresent;

    /// <summary>
    /// Whether the device exports memory and semaphores as the system's handles (NT handles on Windows, file descriptors elsewhere),
    /// which <see cref="CreateSharedTexture"/> needs.
    /// </summary>
    public bool CanShare
    {
        get { return _canShare; }
    }

    /// <summary>The timeline value of the last submission.</summary>
    internal ulong SubmittedValue => _submitted;

    /// <summary>The timeline value the GPU has finished.</summary>
    internal ulong CompletedValue
    {
        get
        {
            ulong completed;
            VulkanResult.Check(Vk.GetSemaphoreCounterValue(Handle, _timeline, out completed));
            return completed;
        }
    }

    /// <summary>A buffer, with its first bytes copied in when <paramref name="initialData"/> is given (through a staging buffer for GPU memory, waiting for the copy).</summary>
    public GpuBuffer CreateBuffer(in BufferDescription description, ReadOnlySpan<byte> initialData = default)
    {
        BufferUsageFlags extraUsage = 0;
        if (!initialData.IsEmpty && description.Memory == MemoryLocation.Gpu)
        {
            extraUsage = BufferUsageFlags.TransferDstBit;
        }

        GpuBuffer buffer = new GpuBuffer(this, description, extraUsage);
        if (initialData.IsEmpty)
        {
            return buffer;
        }

        if (description.Memory == MemoryLocation.Upload)
        {
            buffer.Write(initialData);
            return buffer;
        }

        if (description.Memory == MemoryLocation.Readback)
        {
            buffer.Dispose();
            throw new ArgumentException("Readback buffers can't take initial data.", nameof(initialData));
        }

        UploadBuffer(buffer, initialData);
        return buffer;
    }

    /// <summary>
    /// A texture, filled when <paramref name="initialData"/> is given: every mip level's tightly packed rows, or only the top level's,
    /// from which the device filters the others (block-compressed textures give every level).
    /// </summary>
    public GpuTexture CreateTexture(in TextureDescription description, ReadOnlySpan<byte> initialData = default)
    {
        bool fillsMipLevels = false;
        ImageUsageFlags extraUsage = 0;
        if (!initialData.IsEmpty)
        {
            fillsMipLevels = CheckInitialData(description, initialData.Length);
            extraUsage = ImageUsageFlags.TransferDstBit;
        }

        // Lower mip levels are blitted from the level above.
        if (fillsMipLevels)
        {
            extraUsage |= ImageUsageFlags.TransferSrcBit;
        }

        GpuTexture texture = new GpuTexture(this, description, extraUsage);
        if (!initialData.IsEmpty)
        {
            UploadTexture(texture, initialData, fillsMipLevels);
        }

        return texture;
    }

    /// <summary>A texture another graphics API shows, such as the editor's interface; see <see cref="SharedTexture"/>.</summary>
    public SharedTexture CreateSharedTexture(in TextureDescription description)
    {
        if (!_canShare)
        {
            throw new InvalidOperationException("The Vulkan driver can't export memory and semaphores.");
        }

        return new SharedTexture(this, description, _log);
    }

    public GpuSampler CreateSampler(in SamplerDescription description)
    {
        return new GpuSampler(this, description);
    }

    public GpuPipeline CreateGraphicsPipeline(GraphicsPipelineDescription description)
    {
        return new GpuPipeline(this, description);
    }

    public GpuPipeline CreateComputePipeline(ComputePipelineDescription description)
    {
        return new GpuPipeline(this, description);
    }

    /// <summary>A mesh's acceleration structure; throws <see cref="NotSupportedException"/> without <see cref="GraphicsFeatures.RayQueries"/>.</summary>
    public GpuAccelerationStructure CreateBottomLevel(in BottomLevelDescription description)
    {
        RequireAccelerationStructures();
        return GpuAccelerationStructure.CreateBottomLevel(this, description);
    }

    /// <summary>A scene's acceleration structure; throws <see cref="NotSupportedException"/> without <see cref="GraphicsFeatures.RayQueries"/>.</summary>
    public GpuAccelerationStructure CreateTopLevel(in TopLevelDescription description)
    {
        RequireAccelerationStructures();
        return GpuAccelerationStructure.CreateTopLevel(this, description);
    }

    /// <summary>A DLSS upscaler for the description, or null where DLSS cannot run or the mode is <see cref="UpscaleMode.Off"/>.</summary>
    public Upscaler? CreateUpscaler(in UpscalerDescription description)
    {
        if ((Features & GraphicsFeatures.Dlss) == 0 || description.Mode == UpscaleMode.Off)
        {
            return null;
        }

        if (description.Denoises && (Features & GraphicsFeatures.RayReconstruction) == 0)
        {
            throw new NotSupportedException(AdapterName + " has no Ray Reconstruction; check Features first.");
        }

        if (_dlss == null)
        {
            return new Upscaler(this, description);
        }

        return new Upscaler(this, _dlss, description);
    }

    public CommandList CreateCommandList()
    {
        return new CommandList(this);
    }

    /// <summary>The window's back buffers; throws <see cref="GraphicsUnavailableException"/> where the driver can't present to it.</summary>
    public Swapchain CreateSwapchain(in SwapchainDescription description)
    {
        return new Swapchain(this, description);
    }

    /// <summary>
    /// Whether the device is gone: Vulkan said so (a driver update or a GPU reset while playing), or the GPU did not finish within
    /// <see cref="WaitTimeout"/>. Nothing more can be drawn with it; it was logged once, with <see cref="LostReason"/>.
    /// </summary>
    public bool IsLost
    {
        get
        {
            return _lost;
        }
    }

    /// <summary>What was lost and while doing what, with the driver's fault report where it gives one; empty while the device lives.</summary>
    public string LostReason
    {
        get
        {
            return _lostReason;
        }
    }

    /// <summary>How long a wait for the GPU may take before the device is taken for lost.</summary>
    internal TimeSpan WaitTimeout { get; set; }

    /// <summary>
    /// Checks the result of a call through which a lost device shows (a submit, a wait, taking or showing a back buffer): a lost
    /// device is recorded and logged before the exception leaves.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void Check(Result result, string doing)
    {
        if (result != Result.Success)
        {
            Fail(result, doing);
        }
    }

    /// <summary>Records that the device is gone and logs it, once, with the driver's fault report.</summary>
    internal void MarkLost(string cause, string doing)
    {
        if (_lost)
        {
            return;
        }

        _lost = true;
        string fault = DescribeFault();
        _lostReason = "The graphics device was lost (" + cause + ") while " + doing + ". " + fault;
        _log.Write(LogLevel.Error, _lostReason);
    }

    /// <summary>Submits the command list after the last acquired swapchain image is free, so it may render to it.</summary>
    public void Submit(CommandList commandList)
    {
        _submitted++;
        CommandBufferSubmitInfo commandInfo = new CommandBufferSubmitInfo();
        commandInfo.SType = StructureType.CommandBufferSubmitInfo;
        commandInfo.CommandBuffer = commandList.Handle;
        SemaphoreSubmitInfo wait = TimelineInfo(_acquireValue);
        SemaphoreSubmitInfo signal = TimelineInfo(_submitted);
        SubmitInfo2 submit = new SubmitInfo2();
        submit.SType = StructureType.SubmitInfo2;
        submit.WaitSemaphoreInfoCount = 1;
        submit.PWaitSemaphoreInfos = &wait;
        submit.CommandBufferInfoCount = 1;
        submit.PCommandBufferInfos = &commandInfo;
        submit.SignalSemaphoreInfoCount = 1;
        submit.PSignalSemaphoreInfos = &signal;
        Check(Vk.QueueSubmit2(Queue, 1, &submit, default), "submitting a frame");
        commandList.SubmissionValue = _submitted;
        RunCompletedReleases();
        if (Pipelines.HasNew)
        {
            long now = Stopwatch.GetTimestamp();
            Pipelines.SaveWhenSettled(now);
        }
    }

    /// <summary>
    /// Writes the pipelines the driver compiled since the last write to the cache's file now, as after a loading screen; the device
    /// does it by itself two seconds after the last new pipeline and as it closes.
    /// </summary>
    public void SavePipelineCache()
    {
        if (!_lost)
        {
            Pipelines.Save();
        }
    }

    /// <summary>Blocks until the GPU has finished everything submitted, then lets go of what was waiting for it.</summary>
    public void WaitIdle()
    {
        WaitFor(_submitted);
        RunCompletedReleases();
    }

    public GraphicsInfo GetInfo()
    {
        long deviceMemory = 0;
        for (int index = 0; index < _memoryProperties.MemoryHeapCount; index++)
        {
            MemoryHeap heap = _memoryProperties.MemoryHeaps[index];
            if ((heap.Flags & MemoryHeapFlags.DeviceLocalBit) != 0)
            {
                deviceMemory += (long)heap.Size;
            }
        }

        long allocated;
        int count;
        lock (_allocations)
        {
            allocated = _allocatedBytes;
            count = _allocations.Count;
        }

        PhysicalDeviceProperties properties;
        Vk.GetPhysicalDeviceProperties(PhysicalDevice, out properties);
        uint packed = properties.ApiVersion;
        Span<char> buffer = stackalloc char[32];
        LogText version = new LogText(buffer);
        version.Append((int)((packed >> 22) & 0x7F));
        version.Append('.');
        version.Append((int)((packed >> 12) & 0x3FF));
        version.Append('.');
        version.Append((int)(packed & 0xFFF));
        string apiVersion = new string(version.AsSpan());
        return new GraphicsInfo(AdapterName, apiVersion, deviceMemory, allocated, count);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (Handle.Handle != 0)
        {
            DisposeDevice();
        }

        if (_debugUtils != null)
        {
            _debugUtils.DestroyDebugUtilsMessenger(Instance, _messenger, null);
            _debugUtils.Dispose();
        }

        Vk.DestroyInstance(Instance, null);
        Vk.Dispose();
        _self.Free();
    }

    /// <summary>Gives back the device and all made on it; each part only when it was made, as the constructor may have failed part way.</summary>
    private void DisposeDevice()
    {
        if (_placeholderTexture != null)
        {
            _placeholderTexture.Dispose();
        }

        if (_placeholderBuffer != null)
        {
            _placeholderBuffer.Dispose();
        }

        if (_placeholderSampler != null)
        {
            _placeholderSampler.Dispose();
        }

        if (_placeholderScene != null)
        {
            _placeholderScene.Dispose();
        }

        if (_uploadCommands != null)
        {
            _uploadCommands.Dispose();
        }

        Result idle = Vk.DeviceWaitIdle(Handle);
        if (!_lost)
        {
            Check(idle, "closing the device");
        }

        RunReleases(ulong.MaxValue);
        if (_dlss != null)
        {
            _dlss.Dispose();
        }

        if (Pipelines != null)
        {
            Pipelines.Dispose();
        }

        if (Bindless != null)
        {
            Bindless.Dispose();
        }

        if (_accelerationStructures != null)
        {
            _accelerationStructures.Dispose();
        }

        if (_timeline.Handle != 0)
        {
            Vk.DestroySemaphore(Handle, _timeline, null);
        }

        Vk.DestroyDevice(Handle, null);
    }

    /// <summary>The acceleration structure commands; throws <see cref="NotSupportedException"/> on a device without ray queries.</summary>
    internal KhrAccelerationStructure RequireAccelerationStructures()
    {
        if (_accelerationStructures == null)
        {
            throw new NotSupportedException(AdapterName + " was opened without ray queries; check Features first.");
        }

        return _accelerationStructures;
    }

    /// <summary>Lets go of the object or slot once the GPU has finished everything submitted so far.</summary>
    internal void ReleaseLater(ReleaseKind kind, ulong handle)
    {
        _releases.Add(_submitted, kind, handle);
    }

    /// <summary>Lets go of the object or slot once the GPU has also finished the next submission, which commands being recorded now may use.</summary>
    internal void ReleaseAfterNext(ReleaseKind kind, ulong handle)
    {
        _releases.Add(_submitted + 1, kind, handle);
    }

    /// <summary>
    /// Makes later submissions wait for the binary semaphore, such as a swapchain's image-acquired semaphore, and returns the
    /// timeline value after which the semaphore can be used again.
    /// </summary>
    internal ulong WaitOnGpu(VkSemaphore semaphore)
    {
        _submitted++;
        SemaphoreSubmitInfo wait = BinaryInfo(semaphore);
        SemaphoreSubmitInfo signal = TimelineInfo(_submitted);
        SubmitInfo2 submit = new SubmitInfo2();
        submit.SType = StructureType.SubmitInfo2;
        submit.WaitSemaphoreInfoCount = 1;
        submit.PWaitSemaphoreInfos = &wait;
        submit.SignalSemaphoreInfoCount = 1;
        submit.PSignalSemaphoreInfos = &signal;
        Check(Vk.QueueSubmit2(Queue, 1, &submit, default), "waiting for a back buffer");
        _acquireValue = _submitted;
        return _submitted;
    }

    /// <summary>Signals the binary semaphore, such as a swapchain's ready-to-present semaphore, once the GPU has finished everything submitted so far.</summary>
    internal void SignalOnGpu(VkSemaphore semaphore)
    {
        SemaphoreSubmitInfo wait = TimelineInfo(_submitted);
        SemaphoreSubmitInfo signal = BinaryInfo(semaphore);
        SubmitInfo2 submit = new SubmitInfo2();
        submit.SType = StructureType.SubmitInfo2;
        submit.WaitSemaphoreInfoCount = 1;
        submit.PWaitSemaphoreInfos = &wait;
        submit.SignalSemaphoreInfoCount = 1;
        submit.PSignalSemaphoreInfos = &signal;
        VulkanResult.Check(Vk.QueueSubmit2(Queue, 1, &submit, default));
    }

    /// <summary>Blocks until the queue has finished everything, presentation included, then lets go of what was waiting for it.</summary>
    internal void WaitQueueIdle()
    {
        if (!_lost)
        {
            Check(Vk.QueueWaitIdle(Queue), "waiting for the queue");
        }

        RunCompletedReleases();
    }

    /// <summary>
    /// Blocks until the GPU has finished the submission of that value, for <see cref="WaitTimeout"/> at most: a GPU that takes longer
    /// has hung, and the device is taken for lost. A lost device is not waited for.
    /// </summary>
    internal void WaitFor(ulong value)
    {
        if (value == 0 || _lost)
        {
            return;
        }

        VkSemaphore timeline = _timeline;
        SemaphoreWaitInfo info = new SemaphoreWaitInfo();
        info.SType = StructureType.SemaphoreWaitInfo;
        info.SemaphoreCount = 1;
        info.PSemaphores = &timeline;
        info.PValues = &value;
        TimeSpan timeout = WaitTimeout;
        ulong nanoseconds = (ulong)(timeout.Ticks * 100);
        Result result = Vk.WaitSemaphores(Handle, &info, nanoseconds);
        if (result == Result.Timeout)
        {
            string seconds = timeout.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
            MarkLost("the GPU did not finish in " + seconds + " s", "waiting for it");
            throw new GraphicsException((int)result, VulkanResult.Name(result), true, false, _lostReason);
        }

        Check(result, "waiting for the GPU");
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Fail(Result result, string doing)
    {
        if (result == Result.ErrorDeviceLost)
        {
            string name = VulkanResult.Name(result);
            MarkLost(name, doing);
            throw VulkanResult.ToException(result, _lostReason);
        }

        throw VulkanResult.ToException(result, null);
    }

    /// <summary>What the driver says went wrong, where it has VK_EXT_device_fault; read once, as the device is lost.</summary>
    private string DescribeFault()
    {
        ExtDeviceFault? faults = _faults;
        if (faults == null)
        {
            return "The driver gives no fault report (it has no VK_EXT_device_fault).";
        }

        DeviceFaultCountsEXT counts = new DeviceFaultCountsEXT();
        counts.SType = StructureType.DeviceFaultCountsExt;
        Result counted = faults.GetDeviceFaultInfo(Handle, &counts, null);
        if (counted != Result.Success && counted != Result.Incomplete)
        {
            return "The driver's fault report could not be read (" + VulkanResult.Name(counted) + ").";
        }

        // The vendor's binary dump is for its own tools; the texts and the addresses are what a log can show.
        counts.VendorBinarySize = 0;
        counts.AddressInfoCount = Math.Min(counts.AddressInfoCount, MostFaultEntries);
        counts.VendorInfoCount = Math.Min(counts.VendorInfoCount, MostFaultEntries);
        DeviceFaultAddressInfoEXT[] addresses = new DeviceFaultAddressInfoEXT[counts.AddressInfoCount];
        DeviceFaultVendorInfoEXT[] vendors = new DeviceFaultVendorInfoEXT[counts.VendorInfoCount];
        DeviceFaultInfoEXT info = new DeviceFaultInfoEXT();
        info.SType = StructureType.DeviceFaultInfoExt;
        Result read;
        fixed (DeviceFaultAddressInfoEXT* addressPointer = addresses)
        fixed (DeviceFaultVendorInfoEXT* vendorPointer = vendors)
        {
            info.PAddressInfos = addressPointer;
            info.PVendorInfos = vendorPointer;
            read = faults.GetDeviceFaultInfo(Handle, &counts, &info);
        }

        if (read != Result.Success && read != Result.Incomplete)
        {
            return "The driver's fault report could not be read (" + VulkanResult.Name(read) + ").";
        }

        int addressCount = (int)Math.Min(counts.AddressInfoCount, (uint)addresses.Length);
        int vendorCount = (int)Math.Min(counts.VendorInfoCount, (uint)vendors.Length);
        string[] vendorTexts = new string[vendorCount];
        ulong[] vendorCodes = new ulong[vendorCount];
        ulong[] vendorData = new ulong[vendorCount];
        for (int index = 0; index < vendorCount; index++)
        {
            DeviceFaultVendorInfoEXT vendor = vendors[index];
            string? vendorText = SilkMarshal.PtrToString((nint)vendor.Description);
            vendorTexts[index] = vendorText ?? "";
            vendorCodes[index] = vendor.VendorFaultCode;
            vendorData[index] = vendor.VendorFaultData;
        }

        string? description = SilkMarshal.PtrToString((nint)info.Description);
        ReadOnlySpan<DeviceFaultAddressInfoEXT> reported = new ReadOnlySpan<DeviceFaultAddressInfoEXT>(addresses, 0, addressCount);
        return DeviceFaultText.Describe(description ?? "", reported, vendorTexts, vendorCodes, vendorData);
    }

    /// <summary>
    /// Allocates memory with the properties, and with the preferred ones too where a memory type has both; <paramref name="next"/>
    /// chains allocation structures such as device address flags; <paramref name="taken"/> are the properties the memory has.
    /// </summary>
    internal DeviceMemory AllocateMemory(in MemoryRequirements requirements, MemoryPropertyFlags properties, MemoryPropertyFlags preferred, void* next, out MemoryPropertyFlags taken)
    {
        uint typeIndex = FindMemoryType(requirements.MemoryTypeBits, properties | preferred);
        if (typeIndex == NoMemoryType)
        {
            typeIndex = FindMemoryType(requirements.MemoryTypeBits, properties);
        }

        if (typeIndex == NoMemoryType)
        {
            throw new InvalidOperationException("No Vulkan memory type has the properties asked for.");
        }

        taken = _memoryProperties.MemoryTypes[(int)typeIndex].PropertyFlags;
        MemoryAllocateInfo info = new MemoryAllocateInfo();
        info.SType = StructureType.MemoryAllocateInfo;
        info.PNext = next;
        info.AllocationSize = requirements.Size;
        info.MemoryTypeIndex = typeIndex;
        DeviceMemory memory;
        VulkanResult.Check(Vk.AllocateMemory(Handle, &info, null, out memory));
        lock (_allocations)
        {
            _allocations[memory.Handle] = requirements.Size;
            _allocatedBytes += (long)requirements.Size;
        }

        return memory;
    }

    /// <summary>Frees memory from <see cref="AllocateMemory"/> now; GPU objects free theirs through <see cref="ReleaseLater"/>.</summary>
    internal void FreeMemory(DeviceMemory memory)
    {
        lock (_allocations)
        {
            ulong size;
            if (_allocations.Remove(memory.Handle, out size))
            {
                _allocatedBytes -= (long)size;
            }
        }

        Vk.FreeMemory(Handle, memory, null);
    }

    internal void SetName(ObjectType type, ulong handle, string? name)
    {
        if (_debugUtils == null || name == null)
        {
            return;
        }

        int length = Encoding.UTF8.GetByteCount(name);
        Span<byte> bytes = stackalloc byte[length + 1];
        Encoding.UTF8.GetBytes(name, bytes);
        bytes[length] = 0;
        fixed (byte* pointer = bytes)
        {
            DebugUtilsObjectNameInfoEXT info = new DebugUtilsObjectNameInfoEXT();
            info.SType = StructureType.DebugUtilsObjectNameInfoExt;
            info.ObjectType = type;
            info.ObjectHandle = handle;
            info.PObjectName = pointer;
            _debugUtils.SetDebugUtilsObjectName(Handle, &info);
        }
    }

    private static Vk LoadVulkan()
    {
        try
        {
            return Vk.GetApi();
        }
        catch (Exception exception) when (exception is DllNotFoundException || exception is FileNotFoundException || exception is EntryPointNotFoundException)
        {
            throw new GraphicsUnavailableException("The Vulkan loader is not installed: " + exception.Message);
        }
    }

    [UnmanagedCallersOnly(CallConvs = new Type[] { typeof(CallConvCdecl) })]
    private static Bool32 OnDebugMessage(DebugUtilsMessageSeverityFlagsEXT severity, DebugUtilsMessageTypeFlagsEXT types, DebugUtilsMessengerCallbackDataEXT* data, void* userData)
    {
        GCHandle handle = GCHandle.FromIntPtr((nint)userData);
        GraphicsDevice? device = handle.Target as GraphicsDevice;
        if (device != null)
        {
            device.LogDebugMessage(severity, data->PMessage);
        }

        return Vk.False;
    }

    /// <summary>Writes a validation message, turned from UTF-8 on the stack, as an error or a warning.</summary>
    private void LogDebugMessage(DebugUtilsMessageSeverityFlagsEXT severity, byte* message)
    {
        LogLevel level = LogLevel.Warning;
        if ((severity & DebugUtilsMessageSeverityFlagsEXT.ErrorBitExt) != 0)
        {
            level = LogLevel.Error;
        }

        if (!_log.IsOn(level))
        {
            return;
        }

        ReadOnlySpan<byte> bytes = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(message);
        if (bytes.Length > MessageCharacters)
        {
            bytes = bytes.Slice(0, MessageCharacters);
        }

        Span<char> buffer = stackalloc char[MessageCharacters + 8];
        LogText text = new LogText(buffer);
        text.Append("Vulkan: ");
        Span<char> characters = stackalloc char[MessageCharacters];
        int count = Encoding.UTF8.GetChars(bytes, characters);
        text.Append(characters.Slice(0, count));
        _log.Write(level, text.AsSpan());
    }

    private void LogOpened()
    {
        Span<char> buffer = stackalloc char[256];
        LogText text = new LogText(buffer);
        text.Append("Vulkan device on ");
        text.Append(AdapterName);
        if ((Features & GraphicsFeatures.RayQueries) != 0)
        {
            text.Append(", with ray queries");
        }

        if ((Features & GraphicsFeatures.Dlss) != 0)
        {
            text.Append(", DLSS");
        }

        if ((Features & GraphicsFeatures.RayReconstruction) != 0)
        {
            text.Append(", Ray Reconstruction");
        }

        _log.Write(LogLevel.Information, text.AsSpan());
    }

    private bool HasLayer(string name)
    {
        uint count = 0;
        VulkanResult.Check(Vk.EnumerateInstanceLayerProperties(&count, null));
        LayerProperties[] layers = new LayerProperties[count];
        fixed (LayerProperties* pointer = layers)
        {
            VulkanResult.Check(Vk.EnumerateInstanceLayerProperties(&count, pointer));
        }

        fixed (LayerProperties* first = layers)
        {
            for (int index = 0; index < layers.Length; index++)
            {
                string? layerName = SilkMarshal.PtrToString((nint)first[index].LayerName);
                if (layerName == name)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The instance, with every window surface extension the loader has, so the device presents to a window of any kind.</summary>
    private Instance CreateInstance(bool validation, string[] wanted)
    {
        List<string> layers = new List<string>();
        List<string> extensions = new List<string>();
        AddMissing(extensions, wanted);
        if (validation)
        {
            layers.Add(ValidationLayer);
            extensions.Add(ExtDebugUtils.ExtensionName);
        }

        bool surfaces = false;
        if (Vk.IsInstanceExtensionPresent(KhrSurface.ExtensionName))
        {
            surfaces |= AddIfPresent(extensions, KhrWin32Surface.ExtensionName);
            surfaces |= AddIfPresent(extensions, KhrXlibSurface.ExtensionName);
            surfaces |= AddIfPresent(extensions, WaylandSurfaceExtension);
            if (surfaces)
            {
                AddMissing(extensions, KhrSurface.ExtensionName);
            }
        }

        _canPresent = surfaces;
        ReadOnlySpan<byte> engineName = "Straylight\0"u8;
        nint layerNames = SilkMarshal.StringArrayToPtr(layers);
        nint extensionNames = SilkMarshal.StringArrayToPtr(extensions);
        try
        {
            fixed (byte* engine = engineName)
            {
                ApplicationInfo application = new ApplicationInfo();
                application.SType = StructureType.ApplicationInfo;
                application.PEngineName = engine;
                application.ApiVersion = Vk.Version13;
                InstanceCreateInfo info = new InstanceCreateInfo();
                info.SType = StructureType.InstanceCreateInfo;
                info.PApplicationInfo = &application;
                info.EnabledLayerCount = (uint)layers.Count;
                info.PpEnabledLayerNames = (byte**)layerNames;
                info.EnabledExtensionCount = (uint)extensions.Count;
                info.PpEnabledExtensionNames = (byte**)extensionNames;
                Instance instance;
                Result result = Vk.CreateInstance(&info, null, out instance);
                if (result != Result.Success)
                {
                    throw new GraphicsUnavailableException("Vulkan 1.3 instance creation failed: " + VulkanResult.Name(result) + ".");
                }

                return instance;
            }
        }
        finally
        {
            SilkMarshal.Free(layerNames);
            SilkMarshal.Free(extensionNames);
        }
    }

    private static void AddMissing(List<string> extensions, string extension)
    {
        if (!extensions.Contains(extension))
        {
            extensions.Add(extension);
        }
    }

    private static void AddMissing(List<string> extensions, string[] wanted)
    {
        for (int index = 0; index < wanted.Length; index++)
        {
            AddMissing(extensions, wanted[index]);
        }
    }

    private bool AddIfPresent(List<string> extensions, string extension)
    {
        if (!Vk.IsInstanceExtensionPresent(extension))
        {
            return false;
        }

        AddMissing(extensions, extension);
        return true;
    }

    private DebugUtilsMessengerEXT CreateMessenger(ExtDebugUtils debugUtils)
    {
        DebugUtilsMessengerCreateInfoEXT info = new DebugUtilsMessengerCreateInfoEXT();
        info.SType = StructureType.DebugUtilsMessengerCreateInfoExt;
        info.MessageSeverity = DebugUtilsMessageSeverityFlagsEXT.WarningBitExt | DebugUtilsMessageSeverityFlagsEXT.ErrorBitExt;
        info.MessageType = DebugUtilsMessageTypeFlagsEXT.GeneralBitExt | DebugUtilsMessageTypeFlagsEXT.ValidationBitExt | DebugUtilsMessageTypeFlagsEXT.PerformanceBitExt;
        info.PfnUserCallback = new PfnDebugUtilsMessengerCallbackEXT(&OnDebugMessage);
        info.PUserData = (void*)GCHandle.ToIntPtr(_self);
        DebugUtilsMessengerEXT messenger;
        VulkanResult.Check(debugUtils.CreateDebugUtilsMessenger(Instance, &info, null, out messenger));
        return messenger;
    }

    /// <summary>Picks a Vulkan 1.3 GPU with the features the engine needs and a graphics queue, preferring discrete, then integrated GPUs.</summary>
    /// <summary>The best GPU that can run the engine: a discrete one before an integrated one, and one whose name holds the name asked for before any other.</summary>
    private PhysicalDevice SelectPhysicalDevice(string asked, out uint queueFamily)
    {
        uint count = 0;
        VulkanResult.Check(Vk.EnumeratePhysicalDevices(Instance, &count, null));
        PhysicalDevice[] devices = new PhysicalDevice[count];
        fixed (PhysicalDevice* pointer = devices)
        {
            VulkanResult.Check(Vk.EnumeratePhysicalDevices(Instance, &count, pointer));
        }

        PhysicalDevice best = default;
        queueFamily = 0;
        int bestScore = -1;
        string found = "";
        for (int index = 0; index < devices.Length; index++)
        {
            PhysicalDevice device = devices[index];
            uint family;
            if (!IsSuitable(device, out family))
            {
                continue;
            }

            PhysicalDeviceProperties properties;
            Vk.GetPhysicalDeviceProperties(device, out properties);
            int score = GetTypeScore(properties.DeviceType);
            string name = SilkMarshal.PtrToString((nint)properties.DeviceName) ?? "";
            if (found.Length > 0)
            {
                found += ", ";
            }

            found += name;
            if (asked.Length > 0 && name.Contains(asked, StringComparison.OrdinalIgnoreCase))
            {
                score += AskedForScore;
            }

            if (score > bestScore)
            {
                best = device;
                queueFamily = family;
                bestScore = score;
            }
        }

        if (bestScore < 0)
        {
            throw new GraphicsUnavailableException("No GPU supports Vulkan 1.3 with dynamic rendering, synchronization2, timeline semaphores and bindless descriptor indexing.");
        }

        if (asked.Length > 0 && bestScore < AskedForScore)
        {
            _log.Write(LogLevel.Warning, "No GPU that can run the engine is named like \"" + asked + "\", so the best of these is opened: " + found + ".");
        }

        return best;
    }

    private const int AskedForScore = 10;

    private static int GetTypeScore(PhysicalDeviceType type)
    {
        switch (type)
        {
            case PhysicalDeviceType.DiscreteGpu:
                return 3;
            case PhysicalDeviceType.IntegratedGpu:
                return 2;
            case PhysicalDeviceType.VirtualGpu:
                return 1;
            default:
                return 0;
        }
    }

    private bool IsSuitable(PhysicalDevice device, out uint queueFamily)
    {
        queueFamily = 0;
        PhysicalDeviceProperties properties;
        Vk.GetPhysicalDeviceProperties(device, out properties);
        if (properties.ApiVersion < Vk.Version13)
        {
            return false;
        }

        PhysicalDeviceVulkan13Features features13 = new PhysicalDeviceVulkan13Features();
        features13.SType = StructureType.PhysicalDeviceVulkan13Features;
        PhysicalDeviceVulkan12Features features12 = new PhysicalDeviceVulkan12Features();
        features12.SType = StructureType.PhysicalDeviceVulkan12Features;
        features12.PNext = &features13;
        PhysicalDeviceFeatures2 features = new PhysicalDeviceFeatures2();
        features.SType = StructureType.PhysicalDeviceFeatures2;
        features.PNext = &features12;
        Vk.GetPhysicalDeviceFeatures2(device, &features);
        bool supported = features13.DynamicRendering && features13.Synchronization2
            && features12.TimelineSemaphore && features12.DescriptorIndexing && features12.RuntimeDescriptorArray
            && features12.DescriptorBindingPartiallyBound && features12.DescriptorBindingUpdateUnusedWhilePending
            && features12.DescriptorBindingSampledImageUpdateAfterBind && features12.DescriptorBindingStorageBufferUpdateAfterBind
            && features12.DescriptorBindingStorageImageUpdateAfterBind
            && features12.ShaderSampledImageArrayNonUniformIndexing && features12.ShaderStorageBufferArrayNonUniformIndexing
            && features12.ShaderStorageImageArrayNonUniformIndexing && features.Features.ShaderStorageImageWriteWithoutFormat
            && features.Features.TextureCompressionBC;
        if (!supported)
        {
            return false;
        }

        return TryFindGraphicsQueue(device, out queueFamily);
    }

    /// <summary>How many bits of the timestamps the queue family writes are valid; 0 when it writes none.</summary>
    private uint GetTimestampBits(PhysicalDevice device, uint queueFamily)
    {
        uint count = 0;
        Vk.GetPhysicalDeviceQueueFamilyProperties(device, &count, null);
        QueueFamilyProperties[] families = new QueueFamilyProperties[count];
        fixed (QueueFamilyProperties* pointer = families)
        {
            Vk.GetPhysicalDeviceQueueFamilyProperties(device, &count, pointer);
        }

        return families[queueFamily].TimestampValidBits;
    }

    private bool TryFindGraphicsQueue(PhysicalDevice device, out uint queueFamily)
    {
        uint count = 0;
        Vk.GetPhysicalDeviceQueueFamilyProperties(device, &count, null);
        QueueFamilyProperties[] families = new QueueFamilyProperties[count];
        fixed (QueueFamilyProperties* pointer = families)
        {
            Vk.GetPhysicalDeviceQueueFamilyProperties(device, &count, pointer);
        }

        for (uint index = 0; index < count; index++)
        {
            if ((families[index].QueueFlags & QueueFlags.GraphicsBit) != 0)
            {
                queueFamily = index;
                return true;
            }
        }

        queueFamily = 0;
        return false;
    }

    /// <summary>Whether the GPU builds acceleration structures and its shaders trace rays against them, from a bindless table.</summary>
    private bool HasRayQueries(PhysicalDevice device)
    {
        bool present = Vk.IsDeviceExtensionPresent(device, KhrAccelerationStructure.ExtensionName)
            && Vk.IsDeviceExtensionPresent(device, RayQueryExtension)
            && Vk.IsDeviceExtensionPresent(device, KhrDeferredHostOperations.ExtensionName);
        if (!present)
        {
            return false;
        }

        PhysicalDeviceRayQueryFeaturesKHR rayQuery = new PhysicalDeviceRayQueryFeaturesKHR();
        rayQuery.SType = StructureType.PhysicalDeviceRayQueryFeaturesKhr;
        PhysicalDeviceAccelerationStructureFeaturesKHR structures = new PhysicalDeviceAccelerationStructureFeaturesKHR();
        structures.SType = StructureType.PhysicalDeviceAccelerationStructureFeaturesKhr;
        structures.PNext = &rayQuery;
        PhysicalDeviceVulkan12Features features12 = new PhysicalDeviceVulkan12Features();
        features12.SType = StructureType.PhysicalDeviceVulkan12Features;
        features12.PNext = &structures;
        PhysicalDeviceFeatures2 features = new PhysicalDeviceFeatures2();
        features.SType = StructureType.PhysicalDeviceFeatures2;
        features.PNext = &features12;
        Vk.GetPhysicalDeviceFeatures2(device, &features);
        return features12.BufferDeviceAddress && structures.AccelerationStructure && structures.DescriptorBindingAccelerationStructureUpdateAfterBind && rayQuery.RayQuery;
    }

    /// <summary>Creates the device with the features and extensions the engine uses.</summary>
    private Device CreateDevice(bool rayQueries, string[] wanted)
    {
        float priority = 1;
        DeviceQueueCreateInfo queue = new DeviceQueueCreateInfo();
        queue.SType = StructureType.DeviceQueueCreateInfo;
        queue.QueueFamilyIndex = QueueFamily;
        queue.QueueCount = 1;
        queue.PQueuePriorities = &priority;

        PhysicalDeviceVulkan13Features features13 = new PhysicalDeviceVulkan13Features();
        features13.SType = StructureType.PhysicalDeviceVulkan13Features;
        features13.DynamicRendering = true;
        features13.Synchronization2 = true;

        // HLSL's discard and clip() compile to demoting the pixel to a helper; every Vulkan 1.3 device supports it.
        features13.ShaderDemoteToHelperInvocation = true;

        PhysicalDeviceVulkan12Features features12 = new PhysicalDeviceVulkan12Features();
        features12.SType = StructureType.PhysicalDeviceVulkan12Features;
        features12.PNext = &features13;
        features12.TimelineSemaphore = true;
        features12.DescriptorIndexing = true;
        features12.RuntimeDescriptorArray = true;
        features12.DescriptorBindingPartiallyBound = true;
        features12.DescriptorBindingUpdateUnusedWhilePending = true;
        features12.DescriptorBindingSampledImageUpdateAfterBind = true;
        features12.DescriptorBindingStorageBufferUpdateAfterBind = true;
        features12.DescriptorBindingStorageImageUpdateAfterBind = true;
        features12.ShaderSampledImageArrayNonUniformIndexing = true;
        features12.ShaderStorageBufferArrayNonUniformIndexing = true;
        features12.ShaderStorageImageArrayNonUniformIndexing = true;

        PhysicalDeviceFeatures2 features = new PhysicalDeviceFeatures2();
        features.SType = StructureType.PhysicalDeviceFeatures2;
        features.PNext = &features12;
        features.Features.ShaderStorageImageWriteWithoutFormat = true;
        features.Features.TextureCompressionBC = true;

        // Lines as polygons, which UI libraries make wireframe pipelines with, where the GPU has them.
        PhysicalDeviceFeatures has;
        Vk.GetPhysicalDeviceFeatures(PhysicalDevice, out has);
        features.Features.FillModeNonSolid = has.FillModeNonSolid;

        // Found, not asked for: samplers filter along a slant only where the GPU can.
        features.Features.SamplerAnisotropy = MaxAnisotropy > 1;

        List<string> extensions = new List<string>();
        PhysicalDeviceRayQueryFeaturesKHR rayQuery = new PhysicalDeviceRayQueryFeaturesKHR();
        rayQuery.SType = StructureType.PhysicalDeviceRayQueryFeaturesKhr;
        rayQuery.RayQuery = true;
        PhysicalDeviceAccelerationStructureFeaturesKHR structures = new PhysicalDeviceAccelerationStructureFeaturesKHR();
        structures.SType = StructureType.PhysicalDeviceAccelerationStructureFeaturesKhr;
        structures.PNext = &rayQuery;
        structures.AccelerationStructure = true;
        structures.DescriptorBindingAccelerationStructureUpdateAfterBind = true;
        if (rayQueries)
        {
            features13.PNext = &structures;
            features12.BufferDeviceAddress = true;
            AddMissing(extensions, KhrAccelerationStructure.ExtensionName);
            AddMissing(extensions, RayQueryExtension);
            AddMissing(extensions, KhrDeferredHostOperations.ExtensionName);
        }

        // The driver's own account of a lost device, where it has one (GPUs of the last years on Windows; lavapipe has none).
        PhysicalDeviceFaultFeaturesEXT faults = new PhysicalDeviceFaultFeaturesEXT();
        faults.SType = StructureType.PhysicalDeviceFaultFeaturesExt;
        faults.DeviceFault = true;
        _reportsFaults = HasFaultReports(PhysicalDevice);
        if (_reportsFaults)
        {
            if (rayQueries)
            {
                rayQuery.PNext = &faults;
            }
            else
            {
                features13.PNext = &faults;
            }

            AddMissing(extensions, ExtDeviceFault.ExtensionName);
        }

        // NGX asks for buffer device addresses; Vulkan 1.2 has them.
        if (wanted.Length > 0)
        {
            features12.BufferDeviceAddress = true;
        }

        AddMissing(extensions, wanted);

        _canPresent = _canPresent && Vk.IsDeviceExtensionPresent(PhysicalDevice, KhrSwapchain.ExtensionName);
        if (_canPresent)
        {
            AddMissing(extensions, KhrSwapchain.ExtensionName);
        }

        string memoryExtension = KhrExternalMemoryFd.ExtensionName;
        string semaphoreExtension = KhrExternalSemaphoreFd.ExtensionName;
        if (OperatingSystem.IsWindows())
        {
            memoryExtension = KhrExternalMemoryWin32.ExtensionName;
            semaphoreExtension = KhrExternalSemaphoreWin32.ExtensionName;
        }

        bool memoryPresent = Vk.IsDeviceExtensionPresent(PhysicalDevice, memoryExtension);
        bool semaphorePresent = Vk.IsDeviceExtensionPresent(PhysicalDevice, semaphoreExtension);
        _canShare = memoryPresent && semaphorePresent && ExportsSemaphores();
        if (_canShare)
        {
            AddMissing(extensions, memoryExtension);
            AddMissing(extensions, semaphoreExtension);
        }

        nint extensionNames = SilkMarshal.StringArrayToPtr(extensions);
        try
        {
            DeviceCreateInfo info = new DeviceCreateInfo();
            info.SType = StructureType.DeviceCreateInfo;
            info.PNext = &features;
            info.QueueCreateInfoCount = 1;
            info.PQueueCreateInfos = &queue;
            info.EnabledExtensionCount = (uint)extensions.Count;
            info.PpEnabledExtensionNames = (byte**)extensionNames;
            Device device;
            VulkanResult.Check(Vk.CreateDevice(PhysicalDevice, &info, null, out device));
            return device;
        }
        finally
        {
            SilkMarshal.Free(extensionNames);
        }
    }

    private bool HasFaultReports(PhysicalDevice device)
    {
        if (!Vk.IsDeviceExtensionPresent(device, ExtDeviceFault.ExtensionName))
        {
            return false;
        }

        PhysicalDeviceFaultFeaturesEXT faults = new PhysicalDeviceFaultFeaturesEXT();
        faults.SType = StructureType.PhysicalDeviceFaultFeaturesExt;
        PhysicalDeviceFeatures2 features = new PhysicalDeviceFeatures2();
        features.SType = StructureType.PhysicalDeviceFeatures2;
        features.PNext = &faults;
        Vk.GetPhysicalDeviceFeatures2(device, &features);
        return faults.DeviceFault;
    }

    private VkSemaphore CreateTimeline()
    {
        SemaphoreTypeCreateInfo type = new SemaphoreTypeCreateInfo();
        type.SType = StructureType.SemaphoreTypeCreateInfo;
        type.SemaphoreType = SemaphoreType.Timeline;
        type.InitialValue = 0;
        SemaphoreCreateInfo info = new SemaphoreCreateInfo();
        info.SType = StructureType.SemaphoreCreateInfo;
        info.PNext = &type;
        VkSemaphore semaphore;
        VulkanResult.Check(Vk.CreateSemaphore(Handle, &info, null, out semaphore));
        return semaphore;
    }

    /// <summary>The descriptor limits, and with ray queries the acceleration structure limits.</summary>
    private PhysicalDeviceVulkan12Properties GetVulkan12Properties(bool rayQueries, out PhysicalDeviceAccelerationStructurePropertiesKHR rayLimits)
    {
        PhysicalDeviceAccelerationStructurePropertiesKHR structures = new PhysicalDeviceAccelerationStructurePropertiesKHR();
        structures.SType = StructureType.PhysicalDeviceAccelerationStructurePropertiesKhr;
        PhysicalDeviceVulkan12Properties properties12 = new PhysicalDeviceVulkan12Properties();
        properties12.SType = StructureType.PhysicalDeviceVulkan12Properties;
        if (rayQueries)
        {
            properties12.PNext = &structures;
        }

        PhysicalDeviceProperties2 properties = new PhysicalDeviceProperties2();
        properties.SType = StructureType.PhysicalDeviceProperties2;
        properties.PNext = &properties12;
        Vk.GetPhysicalDeviceProperties2(PhysicalDevice, &properties);
        rayLimits = structures;
        return properties12;
    }

    /// <summary>Whether any memory type has all the properties.</summary>
    internal bool HasMemoryType(MemoryPropertyFlags properties)
    {
        uint index = FindMemoryType(uint.MaxValue, properties);
        return index != NoMemoryType;
    }

    /// <summary>
    /// Whether the driver exports a semaphore as the system's handle: a driver may have the extension and still not export that kind
    /// (lavapipe 26.2 exports sync files only).
    /// </summary>
    private bool ExportsSemaphores()
    {
        PhysicalDeviceExternalSemaphoreInfo info = new PhysicalDeviceExternalSemaphoreInfo();
        info.SType = StructureType.PhysicalDeviceExternalSemaphoreInfo;
        info.HandleType = SharedTexture.SemaphoreHandleType;
        ExternalSemaphoreProperties properties = new ExternalSemaphoreProperties();
        properties.SType = StructureType.ExternalSemaphoreProperties;
        Vk.GetPhysicalDeviceExternalSemaphoreProperties(PhysicalDevice, &info, &properties);
        return (properties.ExternalSemaphoreFeatures & ExternalSemaphoreFeatureFlags.ExportableBit) != 0;
    }

    private uint FindMemoryType(uint typeBits, MemoryPropertyFlags properties)
    {
        for (uint index = 0; index < _memoryProperties.MemoryTypeCount; index++)
        {
            bool allowed = (typeBits & (1u << (int)index)) != 0;
            MemoryPropertyFlags flags = _memoryProperties.MemoryTypes[(int)index].PropertyFlags;
            if (allowed && (flags & properties) == properties)
            {
                return index;
            }
        }

        return NoMemoryType;
    }

    private SemaphoreSubmitInfo TimelineInfo(ulong value)
    {
        SemaphoreSubmitInfo info = new SemaphoreSubmitInfo();
        info.SType = StructureType.SemaphoreSubmitInfo;
        info.Semaphore = _timeline;
        info.Value = value;
        info.StageMask = PipelineStageFlags2.AllCommandsBit;
        return info;
    }

    private static SemaphoreSubmitInfo BinaryInfo(VkSemaphore semaphore)
    {
        SemaphoreSubmitInfo info = new SemaphoreSubmitInfo();
        info.SType = StructureType.SemaphoreSubmitInfo;
        info.Semaphore = semaphore;
        info.StageMask = PipelineStageFlags2.AllCommandsBit;
        return info;
    }

    private void RunCompletedReleases()
    {
        if (_releases.Count == 0)
        {
            return;
        }

        // A lost device finishes nothing more, and Vulkan lets its objects be destroyed as they are.
        if (_lost)
        {
            RunReleases(ulong.MaxValue);
            return;
        }

        ulong completed;
        VulkanResult.Check(Vk.GetSemaphoreCounterValue(Handle, _timeline, out completed));
        RunReleases(completed);
    }

    private void RunReleases(ulong completed)
    {
        PendingRelease release;
        while (_releases.TryTake(completed, out release))
        {
            Release(release);
        }
    }

    private PixelFormat ChooseStencilFormat(PhysicalDevice device)
    {
        FormatProperties properties;
        Vk.GetPhysicalDeviceFormatProperties(device, Format.D24UnormS8Uint, out properties);
        if ((properties.OptimalTilingFeatures & FormatFeatureFlags.DepthStencilAttachmentBit) != 0)
        {
            return PixelFormat.Depth24UNormStencil8;
        }

        return PixelFormat.Depth32FloatStencil8;
    }

    private void Release(in PendingRelease release)
    {
        ulong handle = release.Handle;
        switch (release.Kind)
        {
            case ReleaseKind.Buffer:
                Vk.DestroyBuffer(Handle, new VkBuffer(handle), null);
                break;
            case ReleaseKind.Image:
                Vk.DestroyImage(Handle, new Image(handle), null);
                break;
            case ReleaseKind.ImageView:
                Vk.DestroyImageView(Handle, new ImageView(handle), null);
                break;
            case ReleaseKind.Memory:
                FreeMemory(new DeviceMemory(handle));
                break;
            case ReleaseKind.Sampler:
                Vk.DestroySampler(Handle, new Sampler(handle), null);
                break;
            case ReleaseKind.Pipeline:
                Vk.DestroyPipeline(Handle, new Pipeline(handle), null);
                break;
            case ReleaseKind.CommandPool:
                Vk.DestroyCommandPool(Handle, new CommandPool(handle), null);
                break;
            case ReleaseKind.QueryPool:
                Vk.DestroyQueryPool(Handle, new QueryPool(handle), null);
                break;
            case ReleaseKind.AccelerationStructure:
                RequireAccelerationStructures().DestroyAccelerationStructure(Handle, new AccelerationStructureKHR(handle), null);
                break;
            case ReleaseKind.ResourceSlot:
                Bindless.Resources.Free((int)handle);
                break;
            case ReleaseKind.SamplerSlot:
                Bindless.Samplers.Free((int)handle);
                break;
            case ReleaseKind.DlssFeature:
                _dlss!.ReleaseFeature((nint)handle);
                break;
            case ReleaseKind.AccelerationStructureSlot:
                Bindless.AccelerationStructures!.Free((int)handle);
                break;
            case ReleaseKind.RenderPass:
                Vk.DestroyRenderPass(Handle, new RenderPass(handle), null);
                break;
            case ReleaseKind.Framebuffer:
                Vk.DestroyFramebuffer(Handle, new Framebuffer(handle), null);
                break;
            case ReleaseKind.Semaphore:
                Vk.DestroySemaphore(Handle, new VkSemaphore(handle), null);
                break;
        }
    }

    /// <summary>Copies the data through a staging buffer and waits, leaving the buffer in the state its usage reads it in.</summary>
    private void UploadBuffer(GpuBuffer buffer, ReadOnlySpan<byte> data)
    {
        BufferDescription stagingDescription = new BufferDescription(data.Length, BufferUsage.CopySource, MemoryLocation.Upload);
        using GpuBuffer staging = new GpuBuffer(this, stagingDescription, 0);
        staging.Write(data);

        _uploadCommands.Begin();
        _uploadCommands.Barrier(buffer, ResourceState.CopyDestination);
        _uploadCommands.CopyBuffer(staging, 0, buffer, 0, data.Length);
        ResourceState final = GetReadState(buffer.Description.Usage);
        if (final != ResourceState.CopyDestination)
        {
            _uploadCommands.Barrier(buffer, final);
        }

        _uploadCommands.End();
        Submit(_uploadCommands);
        WaitIdle();
    }

    /// <summary>
    /// Initial data holds every mip level's tightly packed rows, or only the top level's, from which the device filters the
    /// others; block-compressed textures must give every level. Returns whether the device fills the lower levels.
    /// </summary>
    private static bool CheckInitialData(in TextureDescription description, int length)
    {
        int allLevels = description.GetDataSize();
        if (length == allLevels)
        {
            return false;
        }

        int topLevel = description.GetLevelSize(0);
        if (length == topLevel && !description.Format.IsBlockCompressed())
        {
            return true;
        }

        throw new ArgumentException("Expected " + allLevels + " bytes of tightly packed rows for every level, or " + topLevel + " for the top level of an uncompressed texture, got " + length + ".", "initialData");
    }

    /// <summary>
    /// Copies each given level's tightly packed rows through a staging buffer with padded rows, filters the other levels
    /// from the top one when only it was given, and waits, leaving shader-readable textures in ShaderRead.
    /// </summary>
    private void UploadTexture(GpuTexture texture, ReadOnlySpan<byte> data, bool fillsMipLevels)
    {
        TextureDescription description = texture.Description;
        int levels = description.MipLevels;
        if (fillsMipLevels)
        {
            levels = 1;
        }

        long stagingSize = 0;
        for (int level = 0; level < levels; level++)
        {
            TextureDescription mip = description.GetMipDescription(level);
            stagingSize += (long)description.Format.GetCopyRowPitch(mip.Width) * description.Format.GetRowCount(mip.Height);
        }

        BufferDescription stagingDescription = new BufferDescription(stagingSize, BufferUsage.CopySource, MemoryLocation.Upload);
        using GpuBuffer staging = new GpuBuffer(this, stagingDescription, 0);
        _uploadCommands.Begin();
        _uploadCommands.Barrier(texture, ResourceState.CopyDestination);
        int dataOffset = 0;
        long stagingOffset = 0;
        for (int level = 0; level < levels; level++)
        {
            TextureDescription mip = description.GetMipDescription(level);
            int rowSize = description.Format.GetRowSize(mip.Width);
            int rowCount = description.Format.GetRowCount(mip.Height);
            int pitch = description.Format.GetCopyRowPitch(mip.Width);
            for (int row = 0; row < rowCount; row++)
            {
                ReadOnlySpan<byte> rowData = data.Slice(dataOffset + row * rowSize, rowSize);
                staging.Write(rowData, stagingOffset + (long)row * pitch);
            }

            _uploadCommands.CopyBufferToTexture(staging, stagingOffset, texture, level);
            dataOffset += rowSize * rowCount;
            stagingOffset += (long)pitch * rowCount;
        }

        if (fillsMipLevels)
        {
            _uploadCommands.FillMipLevels(texture);
        }

        if ((description.Usage & TextureUsage.ShaderRead) != 0)
        {
            _uploadCommands.Barrier(texture, ResourceState.ShaderRead);
        }

        _uploadCommands.End();
        Submit(_uploadCommands);
        WaitIdle();
    }

    private static ResourceState GetReadState(BufferUsage usage)
    {
        if ((usage & BufferUsage.ShaderRead) != 0)
        {
            return ResourceState.ShaderRead;
        }

        if ((usage & BufferUsage.Index) != 0)
        {
            return ResourceState.IndexBuffer;
        }

        if ((usage & BufferUsage.Indirect) != 0)
        {
            return ResourceState.IndirectArgument;
        }

        return ResourceState.CopyDestination;
    }

    /// <summary>A top-level structure of no instances for slot 0 of the acceleration structure table, which rays pass through.</summary>
    private GpuAccelerationStructure CreateEmptyScene()
    {
        BufferDescription instancesDescription = new BufferDescription(Unsafe.SizeOf<AccelerationStructureInstance>(), BufferUsage.AccelerationStructureInput, MemoryLocation.Upload);
        instancesDescription.Name = "Bindless placeholder instances";
        using GpuBuffer instances = CreateBuffer(instancesDescription);
        TopLevelDescription sceneDescription = new TopLevelDescription(1);
        sceneDescription.Name = "Bindless placeholder";
        GpuAccelerationStructure scene = GpuAccelerationStructure.CreateTopLevel(this, sceneDescription);
        _uploadCommands.Begin();
        _uploadCommands.BuildTopLevel(scene, instances, 0);
        _uploadCommands.End();
        Submit(_uploadCommands);
        WaitIdle();
        Bindless.WriteAccelerationStructure(BindlessIndex.None, scene.Handle);
        return scene;
    }
}
