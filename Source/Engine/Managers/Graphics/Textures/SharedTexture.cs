using System;

using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Vulkan;

using VkSemaphore = Silk.NET.Vulkan.Semaphore;

namespace Straylight.Engine.Managers.Graphics.Textures;

/// <summary>
/// A texture another graphics API shows, such as the editor's interface, with two binary semaphores: Ready, signalled when a frame is
/// done, and Released, signalled by the importer when it has finished reading. Each frame: <see cref="BeginFrame"/>, record into
/// <see cref="Texture"/> and move it to the CopySource state, submit, <see cref="EndFrame"/>; the importer waits on Ready, reads the
/// texture in the transfer source layout and signals Released before the next <see cref="BeginFrame"/>.
/// </summary>
public sealed unsafe class SharedTexture : IDisposable
{
    /// <summary>The Vulkan image layout the texture is in when the importer reads it (transfer source), as importers ask for it.</summary>
    public const int ImportLayout = (int)ImageLayout.TransferSrcOptimal;

    /// <summary>The kind of handle memory is exported as: an NT handle on Windows, a file descriptor elsewhere.</summary>
    internal static readonly ExternalMemoryHandleTypeFlags MemoryHandleType = GetMemoryHandleType();

    internal static readonly ExternalSemaphoreHandleTypeFlags SemaphoreHandleType = GetSemaphoreHandleType();

    private readonly GraphicsDevice _device;
    private readonly GpuTexture _texture;
    private readonly VkSemaphore _ready;
    private readonly VkSemaphore _released;
    private bool _handedOver;
    private bool _begun;
    private bool _disposed;

    internal SharedTexture(GraphicsDevice device, in TextureDescription description)
    {
        _device = device;
        _texture = new GpuTexture(device, description, ImageUsageFlags.TransferSrcBit | ImageUsageFlags.TransferDstBit, MemoryHandleType);
        _ready = CreateSemaphore();
        _released = CreateSemaphore();
    }

    public GpuTexture Texture
    {
        get { return _texture; }
    }

    /// <summary>Exports new handles for the memory and both semaphores; whoever imports them owns them.</summary>
    public SharedHandles Export()
    {
        nint memory = ExportMemory();
        nint ready = ExportSemaphore(_ready);
        nint released = ExportSemaphore(_released);
        return new SharedHandles(memory, _texture.MemorySize, ready, released);
    }

    /// <summary>Makes later submissions wait until the importer has released the frame it was handed last.</summary>
    public void BeginFrame()
    {
        if (_begun)
        {
            throw new InvalidOperationException("End the frame before beginning another.");
        }

        if (_handedOver)
        {
            _device.WaitOnGpu(_released);
        }

        _begun = true;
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
            vk.TryGetDeviceExtension(_device.Instance, _device.Handle, out win32);
            MemoryGetWin32HandleInfoKHR win32Info = new MemoryGetWin32HandleInfoKHR();
            win32Info.SType = StructureType.MemoryGetWin32HandleInfoKhr;
            win32Info.Memory = _texture.Memory;
            win32Info.HandleType = MemoryHandleType;
            nint handle = 0;
            VulkanResult.Check(win32.GetMemoryWin32Handle(_device.Handle, &win32Info, &handle));
            return handle;
        }

        KhrExternalMemoryFd fd;
        vk.TryGetDeviceExtension(_device.Instance, _device.Handle, out fd);
        MemoryGetFdInfoKHR fdInfo = new MemoryGetFdInfoKHR();
        fdInfo.SType = StructureType.MemoryGetFDInfoKhr;
        fdInfo.Memory = _texture.Memory;
        fdInfo.HandleType = MemoryHandleType;
        int descriptor = 0;
        VulkanResult.Check(fd.GetMemoryF(_device.Handle, &fdInfo, &descriptor));
        return descriptor;
    }

    private nint ExportSemaphore(VkSemaphore semaphore)
    {
        Vk vk = _device.Vk;
        if (OperatingSystem.IsWindows())
        {
            KhrExternalSemaphoreWin32 win32;
            vk.TryGetDeviceExtension(_device.Instance, _device.Handle, out win32);
            SemaphoreGetWin32HandleInfoKHR win32Info = new SemaphoreGetWin32HandleInfoKHR();
            win32Info.SType = StructureType.SemaphoreGetWin32HandleInfoKhr;
            win32Info.Semaphore = semaphore;
            win32Info.HandleType = SemaphoreHandleType;
            nint handle = 0;
            VulkanResult.Check(win32.GetSemaphoreWin32Handle(_device.Handle, &win32Info, &handle));
            return handle;
        }

        KhrExternalSemaphoreFd fd;
        vk.TryGetDeviceExtension(_device.Instance, _device.Handle, out fd);
        SemaphoreGetFdInfoKHR fdInfo = new SemaphoreGetFdInfoKHR();
        fdInfo.SType = StructureType.SemaphoreGetFDInfoKhr;
        fdInfo.Semaphore = semaphore;
        fdInfo.HandleType = SemaphoreHandleType;
        int descriptor = 0;
        VulkanResult.Check(fd.GetSemaphoreF(_device.Handle, &fdInfo, &descriptor));
        return descriptor;
    }
}
