using System.Numerics;
using System.Text;

using Silk.NET.Vulkan;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Tests.Commands;

/// <summary>
/// Builds the pass under test on a device with validation on, with colour and stencil textures to draw into, and stands in for a
/// library that records its own Vulkan commands: it finds Vulkan's functions only through the handles the pass hands out.
/// </summary>
internal sealed unsafe class ExternalPassTestsBuilder : IDisposable
{
    public const PixelFormat ColorFormat = PixelFormat.Rgba8UNorm;

    private readonly GraphicsDeviceTestsBuilder _devices = new GraphicsDeviceTestsBuilder();
    private GraphicsDevice? _device;

    public GraphicsDevice Device
    {
        get
        {
            if (_device == null)
            {
                _device = _devices.Build();
            }

            return _device;
        }
    }

    public ExternalPass Build()
    {
        return new ExternalPass(Device, ColorFormat, Device.StencilFormat);
    }

    public GpuTexture CreateColor(int width, int height)
    {
        TextureUsage usage = TextureUsage.RenderTarget | TextureUsage.ShaderRead | TextureUsage.CopySource;
        TextureDescription description = new TextureDescription(width, height, ColorFormat, usage);
        return Device.CreateTexture(description);
    }

    public GpuTexture CreateStencil(int width, int height)
    {
        TextureDescription description = new TextureDescription(width, height, Device.StencilFormat, TextureUsage.DepthStencil);
        return Device.CreateTexture(description);
    }

    /// <summary>Clears the whole texture to the color with the Engine's own rendering.</summary>
    public static void Clear(CommandList commands, GpuTexture texture, Vector4 color)
    {
        commands.Barrier(texture, ResourceState.RenderTarget);
        ColorTarget[] colors = new ColorTarget[] { new ColorTarget(texture, LoadAction.Clear, color) };
        commands.BeginRendering(colors);
        commands.EndRendering();
    }

    /// <summary>The address of a Vulkan function, found as a library finds it, through the device's vkGetInstanceProcAddr.</summary>
    public static nint FindFunction(in NativeDevice native, string name)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(name + "\0");
        fixed (byte* pointer = bytes)
        {
            delegate* unmanaged<nint, byte*, nint> getInstanceProcAddr = (delegate* unmanaged<nint, byte*, nint>)native.GetInstanceProcAddr;
            return getInstanceProcAddr(native.Instance, pointer);
        }
    }

    /// <summary>Clears a rectangle of the pass's color attachment to the color, as a library drawing inside the pass would.</summary>
    public void DrawLikeALibrary(CommandList commands, int x, int y, int width, int height, Vector4 color)
    {
        NativeDevice native = ExternalPass.GetDevice(Device);
        nint function = FindFunction(native, "vkCmdClearAttachments");
        ClearAttachment attachment = new ClearAttachment(ImageAspectFlags.ColorBit, 0, new ClearValue(new ClearColorValue(color.X, color.Y, color.Z, color.W)));
        ClearRect rect = new ClearRect(new Rect2D(new Offset2D(x, y), new Extent2D((uint)width, (uint)height)), 0, 1);
        nint commandBuffer = ExternalPass.GetCommandBuffer(commands);
        delegate* unmanaged<nint, uint, ClearAttachment*, uint, ClearRect*, void> clear = (delegate* unmanaged<nint, uint, ClearAttachment*, uint, ClearRect*, void>)function;
        clear(commandBuffer, 1, &attachment, 1, &rect);
    }

    public void Submit(CommandList commands)
    {
        commands.End();
        Device.Submit(commands);
        Device.WaitIdle();
    }

    public uint[] Read(GpuTexture texture)
    {
        return GraphicsDeviceTestsBuilder.ReadPixels(Device, texture);
    }

    public void Dispose()
    {
        if (_device != null)
        {
            _device.Dispose();
        }

        _devices.Dispose();
    }
}
