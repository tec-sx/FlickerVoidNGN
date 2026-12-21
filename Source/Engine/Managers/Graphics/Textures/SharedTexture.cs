using System;
using System.Diagnostics;
using System.Globalization;

using Microsoft.Extensions.Logging;

using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Vulkan;
using Straylight.Engine.Services.Logging;

using LogCategory = Straylight.Engine.Services.Logging.LogCategory;
using VkSemaphore = Silk.NET.Vulkan.Semaphore;

namespace Straylight.Engine.Managers.Graphics.Textures;

/// <summary>
/// A texture another graphics API shows, such as the editor's interface, with two binary semaphores: Ready, signalled when a frame is
/// done, and Released, signalled by the importer when it has finished reading. Each frame: <see cref="BeginFrame"/>, record into
/// <see cref="Texture"/> and move it to the CopySource state, submit, <see cref="EndFrame"/>; the importer waits on Ready, reads the
/// texture in the transfer source layout and signals Released before the next <see cref="BeginFrame"/>. The wait for Released is
/// the GPU queue's, not the caller's; an importer that has held a frame for longer than <see cref="ReleaseLimit"/> gets no further
/// frame until it lets go (<see cref="BeginFrame"/> returns false), which the log tells once.
/// </summary>
public sealed unsafe class SharedTexture : IDisposable
{
    /// <summary>The Vulkan image layout the texture is in when the importer reads it (transfer source), as importers ask for it.</summary>
    public const int ImportLayout = (int)ImageLayout.TransferSrcOptimal;

    /// <summary>The kind of handle memory is exported as: an NT handle on Windows, a file descriptor elsewhere.</summary>
    internal static readonly ExternalMemoryHandleTypeFlags MemoryHandleType = GetMemoryHandleType();

    internal static readonly ExternalSemaphoreHandleTypeFlags SemaphoreHandleType = GetSemaphoreHandleType();

    private const string NoExport = "The Vulkan driver's functions that export memory and semaphores could not be loaded.";

    private readonly GraphicsDevice _device;
    private readonly LogCategory _log;
    private readonly GpuTexture _texture;
    private readonly VkSemaphore _ready;
    private readonly VkSemaphore _released;
    private ReleaseWatch _watch;
    private bool _handedOver;
    private bool _begun;
    private bool _disposed;

    internal SharedTexture(GraphicsDevice device, in TextureDescription description, LogCategory log)
    {
        _device = device;
        _log = log;
        _texture = new GpuTexture(device, description, ImageUsageFlags.TransferSrcBit | ImageUsageFlags.TransferDstBit, MemoryHandleType);
        _ready = CreateSemaphore();
        _released = CreateSemaphore();
    }

    public GpuTexture Texture
    {
        get { return _texture; }
    }

    /// <summary>How long the importer may hold a frame before it is taken to have stopped releasing.</summary>
    public TimeSpan ReleaseLimit { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>Exports new handles for the memory and both semaphores; whoever imports them owns them.</summary>
    public SharedHandles Export()
    {
        nint memory = ExportMemory();
        nint ready = ExportSemaphore(_ready);
        nint released = ExportSemaphore(_released);
        return new SharedHandles(memory, _texture.MemorySize, ready, released);
    }

    /// <summary>
    /// Makes later submissions wait until the importer has released the frame it was handed last. False, with no frame begun and
    /// nothing to record or end, while the importer has held an earlier frame for longer than <see cref="ReleaseLimit"/> or the
    /// device is lost; the GPU's queue waits behind that frame, so nothing more is put behind it for this texture.
    /// </summary>
    public bool BeginFrame()
    {
        if (_begun)
        {
            throw new InvalidOperationException("End the frame before beginning another.");
        }

        if (_handedOver)
        {
            if (_device.IsLost)
            {
                return false;
            }

            long now = Stopwatch.GetTimestamp();
            if (_watch.IsWatching)
            {
                ulong completed = _device.CompletedValue;
                TimeSpan limit = ReleaseLimit;
                long ticks = (long)(limit.TotalSeconds * Stopwatch.Frequency);
                if (_watch.IsHeld(completed, now, ticks))
                {
                    TellHeld(limit);
                    return false;
                }
            }

            ulong value = _device.WaitOnGpu(_released);
            _watch.Watch(value, now);
        }

        _begun = true;
        return true;
    }

    /// <summary>Signals Ready once the GPU has finished everything submitted so far; the texture must be in the CopySource state.</summary>
    public void EndFrame()
    {
        if (!_begun)
        {
            throw new InvalidOperationException("Begin a frame before ending it.");
        }

        if (_texture.State != ResourceState.CopySource)
        {
            throw new InvalidOperationException("The shared texture must be moved to the CopySource state before the frame ends.");
        }

        _device.SignalOnGpu(_ready);
        _begun = false;
        _handedOver = true;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _texture.Dispose();
        _device.ReleaseLater(ReleaseKind.Semaphore, _ready.Handle);
        _device.ReleaseLater(ReleaseKind.Semaphore, _released.Handle);
    }

    private void TellHeld(TimeSpan limit)
    {
        if (!_watch.TakeTold())
        {
            return;
        }

        string name = "A shared texture";
        if (_texture.Description.Name != null)
        {
            name = "The shared texture '" + _texture.Description.Name + "'";
        }

        string seconds = limit.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
        string text = name + " was not released by its importer for " + seconds + " s, so it is handed no frame until it is; the GPU's queue waits for that release too.";
        _log.Write(LogLevel.Error, text);
    }

    private static ExternalMemoryHandleTypeFlags GetMemoryHandleType()
    {
        if (OperatingSystem.IsWindows())
        {
            return ExternalMemoryHandleTypeFlags.OpaqueWin32Bit;
        }

        return ExternalMemoryHandleTypeFlags.OpaqueFDBit;
    }

    private static ExternalSemaphoreHandleTypeFlags GetSemaphoreHandleType()
    {
        if (OperatingSystem.IsWindows())
        {
            return ExternalSemaphoreHandleTypeFlags.OpaqueWin32Bit;
        }

        return ExternalSemaphoreHandleTypeFlags.OpaqueFDBit;
    }

    private VkSemaphore CreateSemaphore()
    {
        ExportSemaphoreCreateInfo export = new ExportSemaphoreCreateInfo();
        export.SType = StructureType.ExportSemaphoreCreateInfo;
        export.HandleTypes = SemaphoreHandleType;
        SemaphoreCreateInfo info = new SemaphoreCreateInfo();
        info.SType = StructureType.SemaphoreCreateInfo;
        info.PNext = &export;
        VkSemaphore semaphore;
        VulkanResult.Check(_device.Vk.CreateSemaphore(_device.Handle, &info, null, &semaphore));
        return semaphore;
    }

    private nint ExportMemory()
    {
        Vk vk = _device.Vk;
        if (OperatingSystem.IsWindows())
        {
            KhrExternalMemoryWin32 win32;
            if (!vk.TryGetDeviceExtension(_device.Instance, _device.Handle, out win32))
            {
                throw new GraphicsUnavailableException(NoExport);
            }

            MemoryGetWin32HandleInfoKHR win32Info = new MemoryGetWin32HandleInfoKHR();
            win32Info.SType = StructureType.MemoryGetWin32HandleInfoKhr;
            win32Info.Memory = _texture.Memory;
            win32Info.HandleType = MemoryHandleType;
            nint handle = 0;
            Result win32Result = win32.GetMemoryWin32Handle(_device.Handle, &win32Info, &handle);
            win32.Dispose();
            VulkanResult.Check(win32Result);
            return handle;
        }

        KhrExternalMemoryFd fd;
        if (!vk.TryGetDeviceExtension(_device.Instance, _device.Handle, out fd))
        {
            throw new GraphicsUnavailableException(NoExport);
        }

        MemoryGetFdInfoKHR fdInfo = new MemoryGetFdInfoKHR();
        fdInfo.SType = StructureType.MemoryGetFDInfoKhr;
        fdInfo.Memory = _texture.Memory;
        fdInfo.HandleType = MemoryHandleType;
        int descriptor = 0;
        Result result = fd.GetMemoryF(_device.Handle, &fdInfo, &descriptor);
        fd.Dispose();
        VulkanResult.Check(result);
        return descriptor;
    }

    private nint ExportSemaphore(VkSemaphore semaphore)
    {
        Vk vk = _device.Vk;
        if (OperatingSystem.IsWindows())
        {
            KhrExternalSemaphoreWin32 win32;
            if (!vk.TryGetDeviceExtension(_device.Instance, _device.Handle, out win32))
            {
                throw new GraphicsUnavailableException(NoExport);
            }

            SemaphoreGetWin32HandleInfoKHR win32Info = new SemaphoreGetWin32HandleInfoKHR();
            win32Info.SType = StructureType.SemaphoreGetWin32HandleInfoKhr;
            win32Info.Semaphore = semaphore;
            win32Info.HandleType = SemaphoreHandleType;
            nint handle = 0;
            Result win32Result = win32.GetSemaphoreWin32Handle(_device.Handle, &win32Info, &handle);
            win32.Dispose();
            VulkanResult.Check(win32Result);
            return handle;
        }

        KhrExternalSemaphoreFd fd;
        if (!vk.TryGetDeviceExtension(_device.Instance, _device.Handle, out fd))
        {
            throw new GraphicsUnavailableException(NoExport);
        }

        SemaphoreGetFdInfoKHR fdInfo = new SemaphoreGetFdInfoKHR();
        fdInfo.SType = StructureType.SemaphoreGetFDInfoKhr;
        fdInfo.Semaphore = semaphore;
        fdInfo.HandleType = SemaphoreHandleType;
        int descriptor = 0;
        Result result = fd.GetSemaphoreF(_device.Handle, &fdInfo, &descriptor);
        fd.Dispose();
        VulkanResult.Check(result);
        return descriptor;
    }
}
