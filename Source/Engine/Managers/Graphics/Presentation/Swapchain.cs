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
/// A swapchain that is out of date is made anew; while it stays so, or its surface is lost and has to be made anew first, a frame
/// gets no back buffer and nothing throws.
/// </summary>
public sealed unsafe class Swapchain : IDisposable
{
    private const uint PreferredImageCount = 3;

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
    private readonly WindowHandles _window;
    private readonly string? _name;
    private SurfaceKHR _surface;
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
    private bool _surfaceLost;
    private bool _vsync;
    private bool _disposed;
    private Result _acquireAnswer;
    private int _acquireAnswers;
    private Result _presentAnswer;
    private int _presentAnswers;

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
        _window = description.Window;
        _name = description.Name;
        Vk vk = device.Vk;
        if (!vk.TryGetInstanceExtension(device.Instance, out _surfaceApi) || !vk.TryGetDeviceExtension(device.Instance, device.Handle, out _swapchainApi))
        {
            throw new GraphicsUnavailableException("The Vulkan surface and swapchain functions could not be loaded.");
        }

        _surface = CreateSurface(description.Window);
        SurfacesMade = 1;
        Bool32 supported = false;
        VulkanResult.Check(_surfaceApi.GetPhysicalDeviceSurfaceSupport(device.PhysicalDevice, device.QueueFamily, _surface, &supported));
        if (!supported)
        {
            _surfaceApi.DestroySurface(device.Instance, _surface, null);
            throw new GraphicsUnavailableException("The Vulkan graphics queue can't present to this window.");
        }

        SurfaceFormatKHR[] formats = ReadFormats();
        Format = ChooseFormat(formats);
        if (Format == PixelFormat.None)
        {
            _surfaceApi.DestroySurface(device.Instance, _surface, null);
            throw new GraphicsUnavailableException("The window's surface offers no 8-bit sRGB format.");
        }

        _vsync = description.VSync;
        Create(description.Width, description.Height);
    }

    /// <summary>The back buffers' width in pixels; it follows the window when the surface fixes it.</summary>
    public int Width => _width;

    public int Height => _height;

    /// <summary>The back buffers' format: 8-bit written as sRGB, blue or red first as the window offers.</summary>
    public readonly PixelFormat Format;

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

    /// <summary>Whether the window's surface was lost and is not made anew yet; the next <see cref="AcquireNextTexture"/> tries.</summary>
    public bool IsSurfaceLost => _surfaceLost;

    /// <summary>How many surfaces it made for its window: one, and one more for each that was lost.</summary>
    internal int SurfacesMade;

    /// <summary>
    /// The back buffer to draw the next frame into, in <see cref="ResourceState.Undefined"/>; null when this frame has none, because
    /// the swapchain was out of date again right after it was made anew (a window still being dragged) or its surface was lost.
    /// The next call makes anew what it must and asks again.
    /// </summary>
    public GpuTexture? AcquireNextTexture()
    {
        if (_surfaceLost && !TryRemakeSurface())
        {
            return null;
        }

        if (_outOfDate && !TryRecreate(_width, _height))
        {
            return null;
        }

        int slot = _frame % _acquireSemaphores.Length;
        _device.WaitFor(_acquireReleaseValues[slot]);
        uint index = 0;
        Result result = Acquire(slot, &index);
        if (result == Result.ErrorOutOfDateKhr)
        {
            if (!TryRecreate(_width, _height))
            {
                return null;
            }

            slot = 0;
            result = Acquire(slot, &index);
        }

        if (result == Result.ErrorOutOfDateKhr)
        {
            _outOfDate = true;
            return null;
        }

        if (result == Result.ErrorSurfaceLostKhr)
        {
            _surfaceLost = true;
            return null;
        }

        if (result != Result.SuboptimalKhr)
        {
            _device.Check(result, "taking the next back buffer");
        }

        VkSemaphore acquired = _acquireSemaphores[slot];
        _acquireReleaseValues[slot] = _device.AwaitWithNext(acquired);
        _frame = slot + 1;
        _imageIndex = index;
        _acquired = true;
        GpuTexture texture = _textures[index];
        texture.State = ResourceState.Undefined;
        return texture;
    }

    /// <summary>
    /// Submits the frame's command list and shows the acquired back buffer once the GPU has run it; the list must leave the back
    /// buffer in <see cref="ResourceState.Present"/>.
    /// </summary>
    public void Present(CommandList commands)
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
        _device.Submit(commands, ready);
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
        Result result;
        if (_presentAnswers > 0)
        {
            _presentAnswers--;
            result = _presentAnswer;
        }
        else
        {
            result = _swapchainApi.QueuePresent(_device.Queue, &info);
        }

        _acquired = false;
        if (result == Result.ErrorOutOfDateKhr || result == Result.SuboptimalKhr)
        {
            _outOfDate = true;
            return;
        }

        if (result == Result.ErrorSurfaceLostKhr)
        {
            _surfaceLost = true;
            return;
        }

        _device.Check(result, "showing a frame");
    }

    /// <summary>
    /// Makes the back buffers again at the size, as after the window changed size. With its surface lost it only keeps the size,
    /// for the next <see cref="AcquireNextTexture"/>.
    /// </summary>
    public void Resize(int width, int height)
    {
        if (_surfaceLost)
        {
            _width = width;
            _height = height;
            return;
        }

        TryRecreate(width, height);
    }

    /// <summary>For tests: the next calls that take a back buffer get this answer in the driver's place, which is not asked.</summary>
    internal void AnswerAcquire(Result answer, int times)
    {
        _acquireAnswer = answer;
        _acquireAnswers = times;
    }

    /// <summary>For tests: the next call that shows a frame gets this answer in the driver's place, which is not asked.</summary>
    internal void AnswerPresent(Result answer)
    {
        _presentAnswer = answer;
        _presentAnswers = 1;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Destroy();
        DestroySurface();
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
                KhrWin32Surface win32;
                if (vk.TryGetInstanceExtension(_device.Instance, out win32))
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
                KhrXlibSurface xlib;
                if (vk.TryGetInstanceExtension(_device.Instance, out xlib))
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
                KhrWaylandSurface wayland;
                if (vk.TryGetInstanceExtension(_device.Instance, out wayland))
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
            ImageFormat = Format.ToVulkan(),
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
        SwapchainKHR made;
        VulkanResult.Check(_swapchainApi.CreateSwapchain(_device.Handle, &info, null, &made));
        _handle = made;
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

    private SurfaceFormatKHR[] ReadFormats()
    {
        uint count = 0;
        VulkanResult.Check(_surfaceApi.GetPhysicalDeviceSurfaceFormats(_device.PhysicalDevice, _surface, &count, null));
        SurfaceFormatKHR[] formats = new SurfaceFormatKHR[count];
        fixed (SurfaceFormatKHR* pointer = formats)
        {
            VulkanResult.Check(_surfaceApi.GetPhysicalDeviceSurfaceFormats(_device.PhysicalDevice, _surface, &count, pointer));
        }

        return formats;
    }

    /// <summary>Blue first, as desktops keep their pictures, else red first, both encoding linear light for the display; none when neither is offered.</summary>
    internal static PixelFormat ChooseFormat(ReadOnlySpan<SurfaceFormatKHR> offered)
    {
        PixelFormat chosen = PixelFormat.None;
        for (int index = 0; index < offered.Length; index++)
        {
            if (offered[index].ColorSpace != ColorSpaceKHR.SpaceSrgbNonlinearKhr)
            {
                continue;
            }

            if (offered[index].Format == Silk.NET.Vulkan.Format.B8G8R8A8Srgb)
            {
                return PixelFormat.Bgra8UNormSrgb;
            }

            if (offered[index].Format == Silk.NET.Vulkan.Format.R8G8B8A8Srgb)
            {
                chosen = PixelFormat.Rgba8UNormSrgb;
            }
        }

        return chosen;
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
        VkSemaphore semaphore;
        VulkanResult.Check(_device.Vk.CreateSemaphore(_device.Handle, &info, null, out semaphore));
        return semaphore;
    }

    private Result Acquire(int slot, uint* index)
    {
        if (_acquireAnswers > 0)
        {
            _acquireAnswers--;
            return _acquireAnswer;
        }

        VkSemaphore acquired = _acquireSemaphores[slot];
        return _swapchainApi.AcquireNextImage(_device.Handle, _handle, ulong.MaxValue, acquired, default, index);
    }

    /// <summary>Makes the back buffers anew at the size; false, with the surface marked lost, when the driver says it is.</summary>
    private bool TryRecreate(int width, int height)
    {
        Destroy();
        try
        {
            Create(width, height);
            return true;
        }
        catch (GraphicsException exception) when (exception.Code == (int)Result.ErrorSurfaceLostKhr)
        {
            _width = width;
            _height = height;
            _outOfDate = true;
            _surfaceLost = true;
            return false;
        }
    }

    /// <summary>Makes a surface for the window in the lost one's place, and the swapchain on it; false while the driver makes none.</summary>
    private bool TryRemakeSurface()
    {
        Destroy();
        DestroySurface();
        try
        {
            _surface = CreateSurface(_window);
            SurfacesMade++;
            Create(_width, _height);
        }
        catch (GraphicsException exception) when (!exception.IsDeviceLost)
        {
            _outOfDate = true;
            return false;
        }

        _surfaceLost = false;
        return true;
    }

    /// <summary>Destroys the swapchain and then its surface, where there is one.</summary>
    private void DestroySurface()
    {
        if (_handle.Handle != 0)
        {
            _swapchainApi.DestroySwapchain(_device.Handle, _handle, null);
            _handle = default;
        }

        if (_surface.Handle != 0)
        {
            _surfaceApi.DestroySurface(_device.Instance, _surface, null);
            _surface = default;
        }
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

        _textures = Array.Empty<GpuTexture>();
        _acquireSemaphores = Array.Empty<VkSemaphore>();
        _acquireReleaseValues = Array.Empty<ulong>();
        _presentSemaphores = Array.Empty<VkSemaphore>();
        _acquired = false;
    }
}

