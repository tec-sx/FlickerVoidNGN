using System.Numerics;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Presentation;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Tests;

public sealed class SwapchainTests : IDisposable
{
    private SwapchainTestsBuilder? _builder;

    public void Dispose()

    {

        _builder?.Dispose();

    }

    [Fact]
    public void RendersAndPresentsMoreFramesThanItHasBackBuffers()
    {
        using GraphicsDevice device = CreateDevice();
        using Swapchain swapchain = _builder!.CreateSwapchain(device);
        Vector4[] colors = new Vector4[] { new Vector4(1, 0, 0, 1), new Vector4(0, 1, 0, 1), new Vector4(0, 0, 1, 1), new Vector4(1, 1, 1, 1), new Vector4(0, 0, 0, 1) };

        foreach (Vector4 color in colors)
        {
            uint[] pixels = _builder.RenderFrame(device, swapchain, color);

            uint expected = SwapchainTestsBuilder.Bgra(color);
            pixels.Should().HaveCount(SwapchainTestsBuilder.WindowWidth * SwapchainTestsBuilder.WindowHeight).And.AllBeEquivalentTo(expected);
        }
    }

    [Fact]
    public void DescribesItsBackBuffers()
    {
        using GraphicsDevice device = CreateDevice();
        using Swapchain swapchain = _builder!.CreateSwapchain(device);

        GpuTexture backBuffer = swapchain.AcquireNextTexture();

        swapchain.Width.Should().Be(SwapchainTestsBuilder.WindowWidth);
        swapchain.Height.Should().Be(SwapchainTestsBuilder.WindowHeight);
        swapchain.Format.Should().Be(PixelFormat.Bgra8UNormSrgb, "shaders write linear light, which the back buffer encodes for the display");
        TextureDescription description = backBuffer.Description;
        description.Width.Should().Be(swapchain.Width);
        description.Height.Should().Be(swapchain.Height);
        description.Format.Should().Be(swapchain.Format);
        description.Usage.Should().Be(TextureUsage.RenderTarget | TextureUsage.CopySource);
        description.MipLevels.Should().Be(1);
    }

    [Fact]
    public void ResizesItsBackBuffersWithTheWindow()
    {
        using GraphicsDevice device = CreateDevice();
        using Swapchain swapchain = _builder!.CreateSwapchain(device);
        _builder.RenderFrame(device, swapchain, Vector4.One);

        _builder.ResizeWindow(48, 16);
        swapchain.Resize(48, 16);
        uint[] pixels = _builder.RenderFrame(device, swapchain, Vector4.One);

        swapchain.Width.Should().Be(48);
        swapchain.Height.Should().Be(16);
        pixels.Should().HaveCount(48 * 16);
    }

    [Fact]
    public void PresentsWithVSyncSwitchedOnAndOff()
    {
        using GraphicsDevice device = CreateDevice();
        using Swapchain swapchain = _builder!.CreateSwapchain(device);
        bool startsOff = swapchain.VSync;

        swapchain.VSync = true;
        uint[] synced = _builder.RenderFrame(device, swapchain, Vector4.One);
        swapchain.VSync = false;
        uint[] unsynced = _builder.RenderFrame(device, swapchain, Vector4.UnitX);

        startsOff.Should().BeFalse("vsync is off unless asked for");
        swapchain.VSync.Should().BeFalse();
        synced.Should().AllBeEquivalentTo(SwapchainTestsBuilder.Bgra(Vector4.One));
        unsynced.Should().AllBeEquivalentTo(SwapchainTestsBuilder.Bgra(Vector4.UnitX));
    }

    [Fact]
    public void RefusesToPresentABackBufferThatIsNotInThePresentState()
    {
        using GraphicsDevice device = CreateDevice();
        using Swapchain swapchain = _builder!.CreateSwapchain(device);
        using CommandList commands = device.CreateCommandList();
        GpuTexture backBuffer = swapchain.AcquireNextTexture();
        commands.Begin();
        commands.Barrier(backBuffer, ResourceState.RenderTarget);
        commands.End();
        device.Submit(commands);

        Action present = swapchain.Present;

        present.Should().Throw<InvalidOperationException>();
        device.WaitIdle();
    }

    [Fact]
    public void RefusesToPresentBeforeABackBufferIsAcquired()
    {
        using GraphicsDevice device = CreateDevice();
        using Swapchain swapchain = _builder!.CreateSwapchain(device);

        Action present = swapchain.Present;

        present.Should().Throw<InvalidOperationException>();
    }

    private GraphicsDevice CreateDevice()
    {
        _builder = new SwapchainTestsBuilder();
        return _builder.Build();
    }
}
