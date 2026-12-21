using System;

using Silk.NET.Core;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Managers.Graphics.Vulkan;
using Straylight.Engine.Managers.Graphics.Windowing;

using VkSemaphore = Silk.NET.Vulkan.Semaphore;

namespace Straylight.Engine.Managers.Graphics.Presentation;

/// <summary>
/// A Vulkan swapchain, presenting FIFO with vsync, otherwise mailbox or immediate as the surface offers. Each acquired image's semaphore is waited on by an empty submission that
/// later submissions wait for on the device's timeline; each image has its own semaphore that tells presentation the GPU is done.
/// </summary>
public sealed unsafe class Swapchain : IDisposable
{
    private const uint PreferredImageCount = 3;
    private const Silk.NET.Vulkan.Format SurfaceFormat = Silk.NET.Vulkan.Format.B8G8R8A8Srgb;

    private static readonly CompositeAlphaFlagsKHR[] CompositeAlphaPreference = new CompositeAlphaFlagsKHR[]
    {
        CompositeAlphaFlagsKHR.OpaqueBitKhr,
        CompositeAlphaFlagsKHR.InheritBitKhr,
        CompositeAlphaFlagsKHR.PreMultipliedBitKhr,
        CompositeAlphaFlagsKHR.PostMultipliedBitKhr,
    };

    private readonly GraphicsDevice _device;
    private readonly KhrSurface _surfaceApi;
    private readonly KhrSwapchain _swapchainApi;
    private readonly SurfaceKHR _surface;
    private readonly string? _name;
    private SwapchainKHR _handle;
    private GpuTexture[] _textures;
    private VkSemaphore[] _acquireSemaphores;
    private ulong[] _acquireReleaseValues;
    private VkSemaphore[] _presentSemaphores;
    private int _width;
    private int _height;
    private int _frame;
    private uint _imageIndex;
    private bool _acquired;
    private bool _outOfDate;
    private bool _vsync;
    private bool _disposed;

    internal Swapchain(GraphicsDevice device, in SwapchainDescription description)
    {
        _textures = Array.Empty<GpuTexture>();
        _acquireSemaphores = Array.Empty<VkSemaphore>();
        _acquireReleaseValues = Array.Empty<ulong>();
        _presentSemaphores = Array.Empty<VkSemaphore>();
        if (!device.CanPresent)
        {
            throw new GraphicsUnavailableException("The Vulkan driver has no window surface or swapchain extension.");
        }

        _device = device;
        _name = description.Name;
        Vk vk = device.Vk;
        if (!vk.TryGetInstanceExtension(device.Instance, out _surfaceApi) || !vk.TryGetDeviceExtension(device.Instance, device.Handle, out _swapchainApi))
        {
            throw new GraphicsUnavailableException("The Vulkan surface and swapchain functions could not be loaded.");
        }

        _surface = CreateSurface(description.Window);
        Bool32 supported = false;
        VulkanResult.Check(_surfaceApi.GetPhysicalDeviceSurfaceSupport(device.PhysicalDevice, device.QueueFamily, _surface, &supported));
        if (!supported)
        {
            _surfaceApi.DestroySurface(device.Instance, _surface, null);
            throw new GraphicsUnavailableException("The Vulkan graphics queue can't present to this window.");
        }

        _vsync = description.VSync;
        Create(description.Width, description.Height);
    }

    /// <summary>The back buffers' width in pixels; it follows the window when the surface fixes it.</summary>
    public int Width => _width;

    public int Height => _height;

    /// <summary>The back buffers' format: 8-bit BGRA written as sRGB.</summary>
    public readonly PixelFormat Format = PixelFormat.Bgra8UNormSrgb;

    /// <summary>Whether presenting waits for the display's refresh (FIFO); without, mailbox or else immediate. A change takes effect at the next acquire.</summary>
    public bool VSync
    {
        get
        {
            return _vsync;
        }

        set
        {
            if (value == _vsync)
            {
                return;
            }

            _vsync = value;
            _outOfDate = true;
        }
    }

    /// <summary>The back buffer to draw the next frame into, in <see cref="ResourceState.Undefined"/>.</summary>
    public GpuTexture AcquireNextTexture()
    {
        if (_outOfDate)
        {
            Recreate(_width, _height);
        }

        int slot = _frame % _acquireSemaphores.Length;
        _device.WaitFor(_acquireReleaseValues[slot]);
        VkSemaphore acquired = _acquireSemaphores[slot];
        uint index = 0;
        Result result = _swapchainApi.AcquireNextImage(_device.Handle, _handle, ulong.MaxValue, acquired, default, &index);
        if (result == Result.ErrorOutOfDateKhr)
        {
            Recreate(_width, _height);
            slot = 0;
            acquired = _acquireSemaphores[slot];
            result = _swapchainApi.AcquireNextImage(_device.Handle, _handle, ulong.MaxValue, acquired, default, &index);
        }

        if (result != Result.SuboptimalKhr)
        {
            _device.Check(result, "taking the next back buffer");
        }

        _acquireReleaseValues[slot] = _device.WaitOnGpu(acquired);
        _frame = slot + 1;
        _imageIndex = index;
        _acquired = true;
        GpuTexture texture = _textures[index];
        texture.State = ResourceState.Undefined;
        return texture;
    }

    /// <summary>Shows the acquired back buffer once the GPU has finished what was submitted; it must be in <see cref="ResourceState.Present"/>.</summary>
    public void Present()
    {
        if (!_acquired)
        {
            throw new InvalidOperationException("Acquire a back buffer before presenting.");
        }

        GpuTexture texture = _textures[_imageIndex];
        if (texture.State != ResourceState.Present)
        {
            throw new InvalidOperationException("The back buffer must be moved to the Present state before presenting.");
        }

        VkSemaphore ready = _presentSemaphores[_imageIndex];
        _device.SignalOnGpu(ready);
        SwapchainKHR handle = _handle;
        uint index = _imageIndex;
        PresentInfoKHR info = new PresentInfoKHR
        {
            SType = StructureType.PresentInfoKhr,
            WaitSemaphoreCount = 1,
            PWaitSemaphores = &ready,
            SwapchainCount = 1,
            PSwapchains = &handle,
            PImageIndices = &index,
        };
        Result result = _swapchainApi.QueuePresent(_device.Queue, &info);
        _acquired = false;
        if (result == Result.ErrorOutOfDateKhr || result == Result.SuboptimalKhr)
        {
            _outOfDate = true;
            return;
        }

        _device.Check(result, "showing a frame");
    }

    /// <summary>Makes the back buffers again at the size, as after the window changed size.</summary>
    public void Resize(int width, int height)
    {
        Recreate(width, height);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Destroy();
        _swapchainApi.DestroySwapchain(_device.Handle, _handle, null);
        _surfaceApi.DestroySurface(_device.Instance, _surface, null);
        _swapchainApi.Dispose();
        _surfaceApi.Dispose();
    }

    private SurfaceKHR CreateSurface(in WindowHandles window)
    {
        Vk vk = _device.Vk;
        SurfaceKHR surface;
        switch (window.System)
        {
            case WindowSystem.Win32:
                if (vk.TryGetInstanceExtension(_device.Instance, out KhrWin32Surface win32))
                {
                    Win32SurfaceCreateInfoKHR info = new Win32SurfaceCreateInfoKHR
                    {
                        SType = StructureType.Win32SurfaceCreateInfoKhr,
                        Hinstance = window.Display,
                        Hwnd = window.Window,
                    };
                    VulkanResult.Check(win32.CreateWin32Surface(_device.Instance, &info, null, &surface));
                    win32.Dispose();
                    return surface;
                }

                break;
            case WindowSystem.X11:
                if (vk.TryGetInstanceExtension(_device.Instance, out KhrXlibSurface xlib))
                {
                    XlibSurfaceCreateInfoKHR info = new XlibSurfaceCreateInfoKHR
                    {
                        SType = StructureType.XlibSurfaceCreateInfoKhr,
                        Dpy = (nint*)window.Display,
                        Window = window.Window,
                    };
                    VulkanResult.Check(xlib.CreateXlibSurface(_device.Instance, &info, null, &surface));
                    xlib.Dispose();
                    return surface;
                }

                break;
            case WindowSystem.Wayland:
                if (vk.TryGetInstanceExtension(_device.Instance, out KhrWaylandSurface wayland))
                {
                    WaylandSurfaceCreateInfoKHR info = new WaylandSurfaceCreateInfoKHR
                    {
                        SType = StructureType.WaylandSurfaceCreateInfoKhr,
                        Display = (nint*)window.Display,
                        Surface = (nint*)window.Window,
                    };
                    VulkanResult.Check(wayland.CreateWaylandSurface(_device.Instance, &info, null, &surface));
                    wayland.Dispose();
                    return surface;
                }

                break;
        }

        throw new GraphicsUnavailableException("Vulkan can't present to this window: its windowing system has no surface extension here.");
    }

    /// <summary>Creates the swapchain, its back buffers and semaphores; the size follows the window when the surface fixes it.</summary>
    private void Create(int width, int height)
    {
        SurfaceCapabilitiesKHR capabilities;
        VulkanResult.Check(_surfaceApi.GetPhysicalDeviceSurfaceCapabilities(_device.PhysicalDevice, _surface, &capabilities));
        CheckFormat();

        Extent2D extent = capabilities.CurrentExtent;
        if (extent.Width == uint.MaxValue)
        {
            uint clampedWidth = Math.Clamp((uint)width, capabilities.MinImageExtent.Width, capabilities.MaxImageExtent.Width);
            uint clampedHeight = Math.Clamp((uint)height, capabilities.MinImageExtent.Height, capabilities.MaxImageExtent.Height);
            extent = new Extent2D(clampedWidth, clampedHeight);
        }

        uint imageCount = Math.Max(PreferredImageCount, capabilities.MinImageCount);
        if (capabilities.MaxImageCount > 0)
        {
            imageCount = Math.Min(imageCount, capabilities.MaxImageCount);
        }

        ImageUsageFlags usage = ImageUsageFlags.ColorAttachmentBit | ImageUsageFlags.TransferSrcBit;
        SwapchainCreateInfoKHR info = new SwapchainCreateInfoKHR
        {
            SType = StructureType.SwapchainCreateInfoKhr,
            Surface = _surface,
            MinImageCount = imageCount,
            ImageFormat = SurfaceFormat,
            ImageColorSpace = ColorSpaceKHR.SpaceSrgbNonlinearKhr,
            ImageExtent = extent,
            ImageArrayLayers = 1,
            ImageUsage = usage,
            ImageSharingMode = SharingMode.Exclusive,
            PreTransform = capabilities.CurrentTransform,
            CompositeAlpha = ChooseCompositeAlpha(capabilities.SupportedCompositeAlpha),
            PresentMode = ChoosePresentMode(),
            Clipped = true,
            OldSwapchain = _handle,
        };
        SwapchainKHR old = _handle;
        VulkanResult.Check(_swapchainApi.CreateSwapchain(_device.Handle, &info, null, out _handle));
        if (old.Handle != 0)
        {
            _swapchainApi.DestroySwapchain(_device.Handle, old, null);
        }

        _width = (int)extent.Width;
        _height = (int)extent.Height;
        _device.SetName(ObjectType.SwapchainKhr, _handle.Handle, _name);
        CreateImages();
        _outOfDate = false;
    }

    private void CheckFormat()
    {
        uint count = 0;
        VulkanResult.Check(_surfaceApi.GetPhysicalDeviceSurfaceFormats(_device.PhysicalDevice, _surface, &count, null));
        SurfaceFormatKHR[] formats = new SurfaceFormatKHR[count];
        fixed (SurfaceFormatKHR* pointer = formats)
        {
            VulkanResult.Check(_surfaceApi.GetPhysicalDeviceSurfaceFormats(_device.PhysicalDevice, _surface, &count, pointer));
        }

        foreach (SurfaceFormatKHR format in formats)
        {
            if (format.Format == SurfaceFormat && format.ColorSpace == ColorSpaceKHR.SpaceSrgbNonlinearKhr)
            {
                return;
            }
        }

        throw new GraphicsUnavailableException("The window surface doesn't support B8G8R8A8_SRGB.");
    }

    /// <summary>FIFO with vsync, which every surface offers; without, mailbox (no tearing) or else immediate.</summary>
    private PresentModeKHR ChoosePresentMode()
    {
        if (_vsync)
        {
            return PresentModeKHR.FifoKhr;
        }

        uint count = 0;
        VulkanResult.Check(_surfaceApi.GetPhysicalDeviceSurfacePresentModes(_device.PhysicalDevice, _surface, &count, null));
        PresentModeKHR[] modes = new PresentModeKHR[count];
        fixed (PresentModeKHR* pointer = modes)
        {
            VulkanResult.Check(_surfaceApi.GetPhysicalDeviceSurfacePresentModes(_device.PhysicalDevice, _surface, &count, pointer));
        }

        if (Array.IndexOf(modes, PresentModeKHR.MailboxKhr) >= 0)
        {
            return PresentModeKHR.MailboxKhr;
        }

        if (Array.IndexOf(modes, PresentModeKHR.ImmediateKhr) >= 0)
        {
            return PresentModeKHR.ImmediateKhr;
        }

        return PresentModeKHR.FifoKhr;
    }

    private static CompositeAlphaFlagsKHR ChooseCompositeAlpha(CompositeAlphaFlagsKHR supported)
    {
        foreach (CompositeAlphaFlagsKHR mode in CompositeAlphaPreference)
        {
            if ((supported & mode) != 0)
            {
                return mode;
            }
        }

        return CompositeAlphaFlagsKHR.OpaqueBitKhr;
    }

    private void CreateImages()
    {
        uint count = 0;
        VulkanResult.Check(_swapchainApi.GetSwapchainImages(_device.Handle, _handle, &count, null));
        Image[] images = new Image[count];
        fixed (Image* pointer = images)
        {
            VulkanResult.Check(_swapchainApi.GetSwapchainImages(_device.Handle, _handle, &count, pointer));
        }

        TextureDescription description = new TextureDescription(_width, _height, Format, TextureUsage.RenderTarget | TextureUsage.CopySource);
        description.Name = _name;
        _textures = new GpuTexture[count];
        _acquireSemaphores = new VkSemaphore[count];
        _acquireReleaseValues = new ulong[count];
        _presentSemaphores = new VkSemaphore[count];
        for (int index = 0; index < count; index++)
        {
            _textures[index] = new GpuTexture(_device, description, images[index]);
            _acquireSemaphores[index] = CreateSemaphore();
            _presentSemaphores[index] = CreateSemaphore();
        }

        _frame = 0;
    }

    private VkSemaphore CreateSemaphore()
    {
        SemaphoreCreateInfo info = new SemaphoreCreateInfo { SType = StructureType.SemaphoreCreateInfo };
        VulkanResult.Check(_device.Vk.CreateSemaphore(_device.Handle, &info, null, out VkSemaphore semaphore));
        return semaphore;
    }

    private void Recreate(int width, int height)
    {
        Destroy();
        Create(width, height);
    }

    /// <summary>Waits for the queue, presentation included, then destroys the back buffer views and semaphores.</summary>
    private void Destroy()
    {
        _device.WaitQueueIdle();
        foreach (GpuTexture texture in _textures)
        {
            texture.Dispose();
        }

        _device.WaitQueueIdle();
        foreach (VkSemaphore semaphore in _acquireSemaphores)
        {
            _device.Vk.DestroySemaphore(_device.Handle, semaphore, null);
        }

        foreach (VkSemaphore semaphore in _presentSemaphores)
        {
            _device.Vk.DestroySemaphore(_device.Handle, semaphore, null);
        }

        _acquired = false;
    }
}

