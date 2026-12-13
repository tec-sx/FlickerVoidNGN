using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.Commands;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.Devices;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.Textures;

using Silk.NET.Vulkan;

namespace FlickerVoid.EngineLegacy.Graphics.Vulkan.External;

/// <summary>
/// A render pass over a colour and a stencil texture that a library records its own Vulkan commands into, inside the engine's command
/// list: the engine draws with dynamic rendering, and libraries such as Noesis ask for a render pass object. The colour is kept and
/// the stencil cleared at the start; both stay in their attachment layouts. Commands the library records before the pass (such as
/// its offscreen work) go between <see cref="Begin"/>'s caller and the pass; <see cref="End"/> puts the engine's bindings back.
/// </summary>
public sealed unsafe class VulkanExternalPass : IDisposable
{
    private readonly VulkanGraphicsDevice _device;
    private Framebuffer _framebuffer;
    private ITexture? _color;
    private ITexture? _stencil;

    public VulkanExternalPass(IGraphicsDevice device, PixelFormat color, PixelFormat stencil)
    {
        _device = (VulkanGraphicsDevice)device;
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
        AttachmentReference colorReference = new(0, ImageLayout.ColorAttachmentOptimal);
        AttachmentReference stencilReference = new(1, ImageLayout.DepthStencilAttachmentOptimal);
        SubpassDescription subpass = new()
        {
            PipelineBindPoint = PipelineBindPoint.Graphics,
            ColorAttachmentCount = 1,
            PColorAttachments = &colorReference,
            PDepthStencilAttachment = &stencilReference,
        };
        RenderPassCreateInfo info = new()
        {
            SType = StructureType.RenderPassCreateInfo,
            AttachmentCount = 2,
            PAttachments = attachments,
            SubpassCount = 1,
            PSubpasses = &subpass,
        };
        VulkanResult.Check(_device.Vk.CreateRenderPass(_device.Handle, &info, null, out Silk.NET.Vulkan.RenderPass renderPass));
        RenderPass = (nint)renderPass.Handle;
    }

    /// <summary>The VkRenderPass handle.</summary>
    public nint RenderPass { get; }

    /// <summary>The timeline value the commands recorded now are submitted with.</summary>
    public ulong NextSubmission => _device.SubmittedValue + 1;

    /// <summary>The timeline value the GPU has finished, after which what earlier submissions used may be reused.</summary>
    public ulong CompletedSubmission => _device.CompletedValue;

    public static VulkanNativeDevice GetDevice(IGraphicsDevice device)
    {
        VulkanGraphicsDevice vulkan = (VulkanGraphicsDevice)device;
        nint getInstanceProcAddr = vulkan.Vk.Context.GetProcAddress("vkGetInstanceProcAddr");
        return new VulkanNativeDevice(vulkan.Instance.Handle, vulkan.PhysicalDevice.Handle, vulkan.Handle.Handle, vulkan.QueueFamily, getInstanceProcAddr);
    }

    /// <summary>The VkCommandBuffer handle the command list records into.</summary>
    public static nint GetCommandBuffer(ICommandList commands) => ((VulkanCommandList)commands).Handle.Handle;

    /// <summary>Moves both textures into their attachment layouts and begins the pass over them.</summary>
    public void Begin(ICommandList commands, ITexture color, ITexture stencil)
    {
        commands.Barrier(color, ResourceState.RenderTarget);
        commands.Barrier(stencil, ResourceState.DepthWrite);
        if (!ReferenceEquals(color, _color) || !ReferenceEquals(stencil, _stencil))
        {
            CreateFramebuffer(color, stencil);
        }

        ClearValue* clears = stackalloc ClearValue[2];
        clears[0] = default;
        clears[1] = new ClearValue(depthStencil: new ClearDepthStencilValue(1, 0));
        RenderPassBeginInfo info = new()
        {
            SType = StructureType.RenderPassBeginInfo,
            RenderPass = new Silk.NET.Vulkan.RenderPass((ulong)RenderPass),
            Framebuffer = _framebuffer,
            RenderArea = new Rect2D(new Offset2D(0, 0), new Extent2D((uint)color.Description.Width, (uint)color.Description.Height)),
            ClearValueCount = 2,
            PClearValues = clears,
        };
        VulkanCommandList vulkanCommands = (VulkanCommandList)commands;
        _device.Vk.CmdBeginRenderPass(vulkanCommands.Handle, &info, SubpassContents.Inline);
        Silk.NET.Vulkan.Viewport viewport = new(0, 0, color.Description.Width, color.Description.Height, 0, 1);
        _device.Vk.CmdSetViewport(vulkanCommands.Handle, 0, 1, &viewport);
        Rect2D scissor = info.RenderArea;
        _device.Vk.CmdSetScissor(vulkanCommands.Handle, 0, 1, &scissor);
    }

    /// <summary>Ends the pass and binds the engine's descriptor sets again, which the library's commands replaced.</summary>
    public void End(ICommandList commands)
    {
        VulkanCommandList vulkanCommands = (VulkanCommandList)commands;
        _device.Vk.CmdEndRenderPass(vulkanCommands.Handle);
        _device.Bindless.Bind(vulkanCommands.Handle, PipelineBindPoint.Graphics);
        _device.Bindless.Bind(vulkanCommands.Handle, PipelineBindPoint.Compute);
    }

    public void Dispose()
    {
        ReleaseFramebuffer();
        Silk.NET.Vulkan.RenderPass renderPass = new((ulong)RenderPass);
        VulkanGraphicsDevice device = _device;
        device.ReleaseLater(() => device.Vk.DestroyRenderPass(device.Handle, renderPass, null));
    }

    private void CreateFramebuffer(ITexture color, ITexture stencil)
    {
        ReleaseFramebuffer();
        ImageView* views = stackalloc ImageView[2];
        views[0] = ((VulkanTexture)color).View;
        views[1] = ((VulkanTexture)stencil).View;
        FramebufferCreateInfo info = new()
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

        Framebuffer framebuffer = _framebuffer;
        VulkanGraphicsDevice device = _device;
        device.ReleaseLater(() => device.Vk.DestroyFramebuffer(device.Handle, framebuffer, null));
        _framebuffer = default;
        _color = null;
        _stencil = null;
    }
}
