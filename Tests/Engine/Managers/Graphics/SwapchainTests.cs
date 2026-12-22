using System.Numerics;

using Silk.NET.Vulkan;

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

        GpuTexture backBuffer = swapchain.AcquireNextTexture()!;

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
    public void TakesTheFirstFormatItKnowsThatTheWindowOffers()
    {
        SurfaceFormatKHR blueFirst = new SurfaceFormatKHR(Format.B8G8R8A8Srgb, ColorSpaceKHR.SpaceSrgbNonlinearKhr);
        SurfaceFormatKHR redFirst = new SurfaceFormatKHR(Format.R8G8B8A8Srgb, ColorSpaceKHR.SpaceSrgbNonlinearKhr);
        SurfaceFormatKHR plain = new SurfaceFormatKHR(Format.B8G8R8A8Unorm, ColorSpaceKHR.SpaceSrgbNonlinearKhr);
        SurfaceFormatKHR wide = new SurfaceFormatKHR(Format.B8G8R8A8Srgb, ColorSpaceKHR.SpaceDisplayP3NonlinearExt);

        Swapchain.ChooseFormat(new SurfaceFormatKHR[] { plain, redFirst, blueFirst }).Should().Be(PixelFormat.Bgra8UNormSrgb);
        Swapchain.ChooseFormat(new SurfaceFormatKHR[] { plain, wide, redFirst }).Should().Be(PixelFormat.Rgba8UNormSrgb);
        Swapchain.ChooseFormat(new SurfaceFormatKHR[] { plain, wide }).Should().Be(PixelFormat.None);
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
    public void GivesNoBackBufferWhileItStaysOutOfDateAndOneOnceItIsNot()
    {
        using GraphicsDevice device = CreateDevice();
        using Swapchain swapchain = _builder!.CreateSwapchain(device);
        _builder.RenderFrame(device, swapchain, Vector4.One);

        swapchain.AnswerAcquire(Result.ErrorOutOfDateKhr, 2);
        GpuTexture? dragged = swapchain.AcquireNextTexture();
        swapchain.AnswerAcquire(Result.ErrorOutOfDateKhr, 3);
        GpuTexture? stillDragged = swapchain.AcquireNextTexture();
        uint[] pixels = _builder.RenderFrame(device, swapchain, Vector4.UnitX);

        dragged.Should().BeNull("out of date again right after it was made anew: the window is still changing");
        stillDragged.Should().BeNull();
        swapchain.IsSurfaceLost.Should().BeFalse();
        swapchain.SurfacesMade.Should().Be(1);
        pixels.Should().AllBeEquivalentTo(SwapchainTestsBuilder.Bgra(Vector4.UnitX), "the frame after has a back buffer and is shown");
    }

    [Fact]
    public void MakesItsSurfaceAnewWhenTakingABackBufferFindsItLost()
    {
        using GraphicsDevice device = CreateDevice();
        using Swapchain swapchain = _builder!.CreateSwapchain(device);
        _builder.RenderFrame(device, swapchain, Vector4.One);

        swapchain.AnswerAcquire(Result.ErrorSurfaceLostKhr, 1);
        GpuTexture? lost = swapchain.AcquireNextTexture();
        bool wasLost = swapchain.IsSurfaceLost;
        uint[] pixels = _builder.RenderFrame(device, swapchain, Vector4.UnitX);

        lost.Should().BeNull("the frame that finds the surface lost has no back buffer");
        wasLost.Should().BeTrue();
        swapchain.IsSurfaceLost.Should().BeFalse();
        swapchain.SurfacesMade.Should().Be(2);
        swapchain.Width.Should().Be(SwapchainTestsBuilder.WindowWidth);
        pixels.Should().AllBeEquivalentTo(SwapchainTestsBuilder.Bgra(Vector4.UnitX));
    }

    [Fact]
    public void MakesItsSurfaceAnewWhenShowingAFrameFindsItLost()
    {
        using GraphicsDevice device = CreateDevice();
        using Swapchain swapchain = _builder!.CreateSwapchain(device);

        swapchain.AnswerPresent(Result.ErrorSurfaceLostKhr);
        _builder.RenderFrame(device, swapchain, Vector4.One);
        bool wasLost = swapchain.IsSurfaceLost;
        uint[] pixels = _builder.RenderFrame(device, swapchain, Vector4.UnitX);
        uint[] after = _builder.RenderFrame(device, swapchain, Vector4.One);

        wasLost.Should().BeTrue();
        swapchain.SurfacesMade.Should().Be(2);
        pixels.Should().AllBeEquivalentTo(SwapchainTestsBuilder.Bgra(Vector4.UnitX));
        after.Should().AllBeEquivalentTo(SwapchainTestsBuilder.Bgra(Vector4.One));
    }

    [Fact]
    public void KeepsTheSizeAskedForWhileItsSurfaceIsLost()
    {
        using GraphicsDevice device = CreateDevice();
        using Swapchain swapchain = _builder!.CreateSwapchain(device);
        swapchain.AnswerAcquire(Result.ErrorSurfaceLostKhr, 1);
        swapchain.AcquireNextTexture();

        _builder.ResizeWindow(48, 16);
        swapchain.Resize(48, 16);
        uint[] pixels = _builder.RenderFrame(device, swapchain, Vector4.One);

        swapchain.Width.Should().Be(48);
        swapchain.Height.Should().Be(16);
        pixels.Should().HaveCount(48 * 16);
    }

    [Fact]
    public void AFrameIsOneSubmission()
    {
        using GraphicsDevice device = CreateDevice();
        using Swapchain swapchain = _builder!.CreateSwapchain(device);
        device.WaitIdle();
        ulong before = device.SubmittedValue;

        _builder.RenderFrame(device, swapchain, new Vector4(1, 0, 0, 1));
        _builder.RenderFrame(device, swapchain, new Vector4(0, 1, 0, 1));

        device.SubmittedValue.Should().Be(before + 2, "the wait for the back buffer and the signal to show it go with the frame's list");
    }

    [Fact]
    public void ABackBufferTakenAndNeverDrawnHoldsUpNoLaterFrame()
    {
        using GraphicsDevice device = CreateDevice();
        using Swapchain swapchain = _builder!.CreateSwapchain(device);
        swapchain.AcquireNextTexture();

        uint[] pixels = _builder.RenderFrame(device, swapchain, new Vector4(1, 0, 0, 1));

        pixels.Should().OnlyContain(pixel => pixel == SwapchainTestsBuilder.Bgra(new Vector4(1, 0, 0, 1)));
    }

    [Fact]
    public void RefusesToPresentABackBufferThatIsNotInThePresentState()
    {
        using GraphicsDevice device = CreateDevice();
        using Swapchain swapchain = _builder!.CreateSwapchain(device);
        using CommandList commands = device.CreateCommandList();
        GpuTexture backBuffer = swapchain.AcquireNextTexture()!;
        commands.Begin();
        commands.Barrier(backBuffer, ResourceState.RenderTarget);
        commands.End();

        Action present = () => swapchain.Present(commands);

        present.Should().Throw<InvalidOperationException>();
        device.WaitIdle();
    }

    [Fact]
    public void RefusesToPresentBeforeABackBufferIsAcquired()
    {
        using GraphicsDevice device = CreateDevice();
        using Swapchain swapchain = _builder!.CreateSwapchain(device);
        using CommandList commands = device.CreateCommandList();

        Action present = () => swapchain.Present(commands);

        present.Should().Throw<InvalidOperationException>();
    }

    private GraphicsDevice CreateDevice()
    {
        _builder = new SwapchainTestsBuilder();
        return _builder.Build();
    }
}
