using System.Numerics;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Rendering.Debug;
using Straylight.Engine.Managers.Graphics.Tests.Rendering.Debug;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Tests.Commands;

/// <summary>A library with its own Vulkan code finds the device through the pass and draws inside the Engine's commands, which go on after it.</summary>
public sealed class ExternalPassTests
{
    private static readonly Vector4 Red = new Vector4(1, 0, 0, 1);
    private static readonly Vector4 Green = new Vector4(0, 1, 0, 1);
    private static readonly Vector4 Blue = new Vector4(0, 0, 1, 1);

    [Fact]
    public void TheDevicesHandlesFindVulkansFunctions()
    {
        using ExternalPassTestsBuilder builder = new ExternalPassTestsBuilder();

        NativeDevice native = ExternalPass.GetDevice(builder.Device);

        native.Instance.Should().NotBe(0);
        native.PhysicalDevice.Should().NotBe(0);
        native.Device.Should().NotBe(0);
        native.QueueFamily.Should().Be(builder.Device.QueueFamily);
        ExternalPassTestsBuilder.FindFunction(native, "vkGetPhysicalDeviceMemoryProperties").Should().NotBe(0);
        ExternalPassTestsBuilder.FindFunction(native, "vkCmdClearAttachments").Should().NotBe(0);
    }

    [Fact]
    public void TheStencilFormatIsOneTheGpuDrawsInto()
    {
        using ExternalPassTestsBuilder builder = new ExternalPassTestsBuilder();

        PixelFormat format = builder.Device.StencilFormat;

        format.HasStencil().Should().BeTrue();
        using GpuTexture stencil = builder.CreateStencil(4, 4);
        stencil.Description.Format.Should().Be(format);
    }

    [Fact]
    public void WhatTheLibraryDrawsLandsOnTheColorKeptFromBefore()
    {
        using ExternalPassTestsBuilder builder = new ExternalPassTestsBuilder();
        using ExternalPass pass = builder.Build();
        using GpuTexture color = builder.CreateColor(4, 4);
        using GpuTexture stencil = builder.CreateStencil(4, 4);
        using CommandList commands = builder.Device.CreateCommandList();

        commands.Begin();
        ExternalPassTestsBuilder.Clear(commands, color, Red);
        pass.Begin(commands, color, stencil);
        builder.DrawLikeALibrary(commands, 1, 1, 2, 2, Green);
        pass.End(commands);
        builder.Submit(commands);

        uint[] pixels = builder.Read(color);
        uint red = GraphicsDeviceTestsBuilder.Rgba(255, 0, 0, 255);
        uint green = GraphicsDeviceTestsBuilder.Rgba(0, 255, 0, 255);
        pixels[0].Should().Be(red);
        pixels[(1 * 4) + 1].Should().Be(green);
        pixels[(2 * 4) + 2].Should().Be(green);
        pixels[(3 * 4) + 3].Should().Be(red);
    }

    [Fact]
    public void ThePassDrawsIntoOtherTexturesItIsGiven()
    {
        using ExternalPassTestsBuilder builder = new ExternalPassTestsBuilder();
        using ExternalPass pass = builder.Build();
        using GpuTexture small = builder.CreateColor(4, 4);
        using GpuTexture smallStencil = builder.CreateStencil(4, 4);
        using GpuTexture large = builder.CreateColor(8, 8);
        using GpuTexture largeStencil = builder.CreateStencil(8, 8);
        using CommandList commands = builder.Device.CreateCommandList();

        commands.Begin();
        pass.Begin(commands, small, smallStencil);
        builder.DrawLikeALibrary(commands, 0, 0, 4, 4, Green);
        pass.End(commands);
        pass.Begin(commands, large, largeStencil);
        builder.DrawLikeALibrary(commands, 0, 0, 8, 8, Blue);
        pass.End(commands);
        builder.Submit(commands);

        uint green = GraphicsDeviceTestsBuilder.Rgba(0, 255, 0, 255);
        uint blue = GraphicsDeviceTestsBuilder.Rgba(0, 0, 255, 255);
        builder.Read(small).Should().AllBeEquivalentTo(green);
        builder.Read(large).Should().AllBeEquivalentTo(blue);
    }

    [Fact]
    public void TheEnginesDrawsReadTheirTablesAgainAfterThePass()
    {
        using TextureOverlayTestsBuilder overlays = new TextureOverlayTestsBuilder();
        using TextureOverlay overlay = overlays.Build();
        using GpuTexture layer = overlays.CreateLayer(2, 2, PixelFormat.Rgba8UNorm, 0, 0, 255, 255);
        using GpuTexture target = overlays.CreateTarget(4, 4, Red);
        using ExternalPass pass = new ExternalPass(overlays.Device, PixelFormat.Rgba8UNorm, overlays.Device.StencilFormat);
        TextureDescription stencilDescription = new TextureDescription(4, 4, overlays.Device.StencilFormat, TextureUsage.DepthStencil);
        using GpuTexture stencil = overlays.Device.CreateTexture(stencilDescription);
        using CommandList commands = overlays.Device.CreateCommandList();

        commands.Begin();
        pass.Begin(commands, target, stencil);
        pass.End(commands);
        overlay.Draw(commands, target, layer, 0, 0);
        commands.End();
        overlays.Device.Submit(commands);
        overlays.Device.WaitIdle();

        uint[] pixels = overlays.Read(target);
        pixels[0].Should().Be(GraphicsDeviceTestsBuilder.Rgba(0, 0, 255, 255));
        pixels[3].Should().Be(GraphicsDeviceTestsBuilder.Rgba(255, 0, 0, 255));
    }

    [Fact]
    public void AListIsFinishedOnceTheGpuHasRunIt()
    {
        using ExternalPassTestsBuilder builder = new ExternalPassTestsBuilder();
        using ExternalPass pass = builder.Build();
        using CommandList commands = builder.Device.CreateCommandList();

        commands.Begin();
        ulong number = ExternalPass.GetNumber(commands);
        ulong finishedBefore = pass.FinishedLists;
        builder.Submit(commands);

        finishedBefore.Should().BeLessThan(number);
        pass.FinishedLists.Should().BeGreaterThanOrEqualTo(number);
    }

    [Fact]
    public void TexturesOfOtherFormatsAreRefused()
    {
        using ExternalPassTestsBuilder builder = new ExternalPassTestsBuilder();
        using ExternalPass pass = builder.Build();
        TextureDescription description = new TextureDescription(4, 4, PixelFormat.Rgba16Float, TextureUsage.RenderTarget);
        using GpuTexture color = builder.Device.CreateTexture(description);
        using GpuTexture stencil = builder.CreateStencil(4, 4);
        using CommandList commands = builder.Device.CreateCommandList();
        commands.Begin();

        Action begin = () => pass.Begin(commands, color, stencil);

        begin.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AFormatWithNoStencilIsRefused()
    {
        using ExternalPassTestsBuilder builder = new ExternalPassTestsBuilder();

        Action create = () => new ExternalPass(builder.Device, PixelFormat.Rgba8UNorm, PixelFormat.Depth32Float);

        create.Should().Throw<ArgumentException>();
    }
}
