using System;

using Silk.NET.Vulkan;

using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Managers.Graphics.Vulkan;

namespace Straylight.Engine.Managers.Graphics.Commands;

/// <summary>
/// The one opening for a library that draws with its own Vulkan code, such as NoesisGUI: the Engine's handles, and a render pass
/// object over a color and a stencil texture for the library to record into, inside the Engine's command list. The Engine itself
/// draws with dynamic rendering. The color is kept and the stencil cleared at the start; both stay in their attachment layouts.
/// What the library records before the pass (its offscreen work) goes between the caller and <see cref="Begin"/>, and
/// <see cref="End"/> binds the Engine's tables again, which the library's commands replaced.
/// </summary>
public sealed unsafe class ExternalPass : IDisposable
{
    /// <summary>The VkRenderPass handle.</summary>
    public readonly nint RenderPass;

    private readonly GraphicsDevice _device;
    private readonly PixelFormat _colorFormat;
    private readonly PixelFormat _stencilFormat;
    private Framebuffer _framebuffer;
    private GpuTexture? _color;
    private GpuTexture? _stencil;
    private bool _disposed;

    public ExternalPass(GraphicsDevice device, PixelFormat color, PixelFormat stencil)
    {
        if (!stencil.HasStencil())
        {
            throw new ArgumentException(stencil + " has no stencil.", nameof(stencil));
        }

        _device = device;
        _colorFormat = color;
        _stencilFormat = stencil;
        AttachmentDescription* attachments = stackalloc AttachmentDescription[2];
        attachments[0] = new AttachmentDescription
        {
            Format = color.ToVulkan(),
            Samples = SampleCountFlags.Count1Bit,
            LoadOp = AttachmentLoadOp.Load,
            StoreOp = AttachmentStoreOp.Store,
            StencilLoadOp = AttachmentLoadOp.DontCare,
            StencilStoreOp = AttachmentStoreOp.DontCare,
            InitialLayout = ImageLayout.ColorAttachmentOptimal,
            FinalLayout = ImageLayout.ColorAttachmentOptimal,
        };
        attachments[1] = new AttachmentDescription
        {
            Format = stencil.ToVulkan(),
            Samples = SampleCountFlags.Count1Bit,
            LoadOp = AttachmentLoadOp.DontCare,
            StoreOp = AttachmentStoreOp.DontCare,
            StencilLoadOp = AttachmentLoadOp.Clear,
            StencilStoreOp = AttachmentStoreOp.DontCare,
            InitialLayout = ImageLayout.DepthStencilAttachmentOptimal,
            FinalLayout = ImageLayout.DepthStencilAttachmentOptimal,
        };
        AttachmentReference colorReference = new AttachmentReference(0, ImageLayout.ColorAttachmentOptimal);
        AttachmentReference stencilReference = new AttachmentReference(1, ImageLayout.DepthStencilAttachmentOptimal);
        SubpassDescription subpass = new SubpassDescription
        {
            PipelineBindPoint = PipelineBindPoint.Graphics,
            ColorAttachmentCount = 1,
            PColorAttachments = &colorReference,
            PDepthStencilAttachment = &stencilReference,
        };
        RenderPassCreateInfo info = new RenderPassCreateInfo
        {
            SType = StructureType.RenderPassCreateInfo,
            AttachmentCount = 2,
            PAttachments = attachments,
            SubpassCount = 1,
            PSubpasses = &subpass,
        };
        Silk.NET.Vulkan.RenderPass renderPass;
        VulkanResult.Check(device.Vk.CreateRenderPass(device.Handle, &info, null, out renderPass));
        RenderPass = (nint)renderPass.Handle;
    }

    /// <summary>The number up to which every command list has run on the GPU, after which what they used may be used again.</summary>
    public ulong FinishedLists
    {
        get { return _device.FinishedLists; }
    }

    /// <summary>The number of the command list being recorded, higher than that of any begun before it.</summary>
    public static ulong GetNumber(CommandList commands)
    {
        return commands.Number;
    }

    public static NativeDevice GetDevice(GraphicsDevice device)
    {
        nint getInstanceProcAddr = device.Vk.Context.GetProcAddress("vkGetInstanceProcAddr");
        nint instance = (nint)device.Instance.Handle;
        nint physicalDevice = (nint)device.PhysicalDevice.Handle;
        nint handle = (nint)device.Handle.Handle;
        return new NativeDevice(instance, physicalDevice, handle, device.QueueFamily, getInstanceProcAddr);
    }

    /// <summary>The VkCommandBuffer handle the command list records into.</summary>
    public static nint GetCommandBuffer(CommandList commands)
    {
        return (nint)commands.Handle.Handle;
    }

    /// <summary>Moves both textures into their attachment layouts and begins the pass over them, with the viewport and scissor covering them.</summary>
    public void Begin(CommandList commands, GpuTexture color, GpuTexture stencil)
    {
        if (color.Description.Format != _colorFormat || stencil.Description.Format != _stencilFormat)
        {
            throw new ArgumentException("The pass was made for " + _colorFormat + " and " + _stencilFormat + ".", nameof(color));
        }

        commands.Barrier(color, ResourceState.RenderTarget);
        commands.Barrier(stencil, ResourceState.DepthWrite);
        if (!ReferenceEquals(color, _color) || !ReferenceEquals(stencil, _stencil))
        {
            CreateFramebuffer(color, stencil);
        }

        ClearValue* clears = stackalloc ClearValue[2];
        clears[0] = default;
        clears[1] = new ClearValue(depthStencil: new ClearDepthStencilValue(1, 0));
        uint width = (uint)color.Description.Width;
        uint height = (uint)color.Description.Height;
        RenderPassBeginInfo info = new RenderPassBeginInfo
        {
            SType = StructureType.RenderPassBeginInfo,
            RenderPass = new Silk.NET.Vulkan.RenderPass((ulong)RenderPass),
            Framebuffer = _framebuffer,
            RenderArea = new Rect2D(new Offset2D(0, 0), new Extent2D(width, height)),
            ClearValueCount = 2,
            PClearValues = clears,
        };
        Vk vk = _device.Vk;
        vk.CmdBeginRenderPass(commands.Handle, &info, SubpassContents.Inline);
        Silk.NET.Vulkan.Viewport viewport = new Silk.NET.Vulkan.Viewport(0, 0, width, height, 0, 1);
        vk.CmdSetViewport(commands.Handle, 0, 1, &viewport);
        Rect2D scissor = info.RenderArea;
        vk.CmdSetScissor(commands.Handle, 0, 1, &scissor);
    }

    /// <summary>Ends the pass and binds the Engine's tables again for drawing and compute.</summary>
    public void End(CommandList commands)
    {
        _device.Vk.CmdEndRenderPass(commands.Handle);
        _device.Bindless.Bind(commands.Handle, PipelineBindPoint.Graphics);
        _device.Bindless.Bind(commands.Handle, PipelineBindPoint.Compute);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ReleaseFramebuffer();
        _device.ReleaseLater(ReleaseKind.RenderPass, (ulong)RenderPass);
    }

    private void CreateFramebuffer(GpuTexture color, GpuTexture stencil)
    {
        ReleaseFramebuffer();
        ImageView* views = stackalloc ImageView[2];
        views[0] = color.View;
        views[1] = stencil.View;
        FramebufferCreateInfo info = new FramebufferCreateInfo
        {
            SType = StructureType.FramebufferCreateInfo,
            RenderPass = new Silk.NET.Vulkan.RenderPass((ulong)RenderPass),
            AttachmentCount = 2,
            PAttachments = views,
            Width = (uint)color.Description.Width,
            Height = (uint)color.Description.Height,
            Layers = 1,
        };
        VulkanResult.Check(_device.Vk.CreateFramebuffer(_device.Handle, &info, null, out _framebuffer));
        _color = color;
        _stencil = stencil;
    }

    private void ReleaseFramebuffer()
    {
        if (_framebuffer.Handle == 0)
        {
            return;
        }

        _device.ReleaseLater(ReleaseKind.Framebuffer, _framebuffer.Handle);
        _framebuffer = default;
        _color = null;
        _stencil = null;
    }
}
