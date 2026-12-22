using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Debug;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Debug;

/// <summary>A texture made on the GPU is drawn over a target where it lies, alpha premultiplied in display colours.</summary>
public sealed class TextureOverlayTests
{
    private static readonly Vector4 Blue = new Vector4(0, 0, 1, 1);

    [Fact]
    public void ALayerIsBlendedOverTheTargetWithItsAlphaPremultiplied()
    {
        using TextureOverlayTestsBuilder builder = new TextureOverlayTestsBuilder();
        using TextureOverlay overlay = builder.Build();
        using GpuTexture target = builder.CreateTarget(4, 4, Blue);
        using GpuTexture layer = builder.CreateLayer(2, 2, PixelFormat.Rgba8UNorm, 128, 128, 128, 128);

        builder.Draw(overlay, target, layer, 1, 1);

        uint[] pixels = builder.Read(target);
        uint blue = GraphicsDeviceTestsBuilder.Rgba(0, 0, 255, 255);
        uint blended = GraphicsDeviceTestsBuilder.Rgba(128, 128, 255, 255);
        pixels[0].Should().Be(blue);
        pixels[(1 * 4) + 1].Should().Be(blended);
        pixels[(2 * 4) + 2].Should().Be(blended);
        pixels[(3 * 4) + 3].Should().Be(blue);
        pixels[(1 * 4) + 3].Should().Be(blue);
    }

    [Fact]
    public void OnlyWhereTheLayerLiesOnTheTargetIsDrawn()
    {
        using TextureOverlayTestsBuilder builder = new TextureOverlayTestsBuilder();
        using TextureOverlay overlay = builder.Build();
        using GpuTexture target = builder.CreateTarget(4, 4, Blue);
        using GpuTexture layer = builder.CreateLayer(2, 2, PixelFormat.Rgba8UNorm, 255, 0, 0, 255);

        builder.Draw(overlay, target, layer, -1, 3);

        uint[] pixels = builder.Read(target);
        uint red = GraphicsDeviceTestsBuilder.Rgba(255, 0, 0, 255);
        uint blue = GraphicsDeviceTestsBuilder.Rgba(0, 0, 255, 255);
        pixels[3 * 4].Should().Be(red);
        pixels[(3 * 4) + 1].Should().Be(blue);
        pixels[2 * 4].Should().Be(blue);
    }

    [Fact]
    public void ALayerWhollyOffTheTargetDrawsNothing()
    {
        using TextureOverlayTestsBuilder builder = new TextureOverlayTestsBuilder();
        using TextureOverlay overlay = builder.Build();
        using GpuTexture target = builder.CreateTarget(4, 4, Blue);
        using GpuTexture layer = builder.CreateLayer(2, 2, PixelFormat.Rgba8UNorm, 255, 0, 0, 255);

        builder.Draw(overlay, target, layer, 4, 0);
        builder.Draw(overlay, target, layer, -2, -2);

        uint[] pixels = builder.Read(target);
        uint blue = GraphicsDeviceTestsBuilder.Rgba(0, 0, 255, 255);
        pixels.Should().AllBeEquivalentTo(blue);
    }

    [Fact]
    public void OnAnSrgbTargetTheLayersDisplayColoursAreKept()
    {
        using TextureOverlayTestsBuilder builder = new TextureOverlayTestsBuilder();
        builder.WithTargetFormat(PixelFormat.Rgba8UNormSrgb);
        using TextureOverlay overlay = builder.Build();
        using GpuTexture target = builder.CreateTarget(2, 2, Blue);
        using GpuTexture layer = builder.CreateLayer(2, 2, PixelFormat.Rgba8UNorm, 188, 188, 188, 255);

        builder.Draw(overlay, target, layer, 0, 0);

        uint pixel = builder.Read(target)[0];
        byte red = (byte)(pixel & 0xFF);
        red.Should().BeInRange(187, 189, "the target stores the display colour the layer holds, not the colour made brighter");
    }

    [Fact]
    public void AnSrgbLayerIsReadAsItsDisplayColours()
    {
        using TextureOverlayTestsBuilder builder = new TextureOverlayTestsBuilder();
        using TextureOverlay overlay = builder.Build();
        using GpuTexture target = builder.CreateTarget(2, 2, Blue);
        using GpuTexture layer = builder.CreateLayer(2, 2, PixelFormat.Rgba8UNormSrgb, 188, 188, 188, 255);

        builder.Draw(overlay, target, layer, 0, 0);

        uint pixel = builder.Read(target)[0];
        byte red = (byte)(pixel & 0xFF);
        red.Should().BeInRange(187, 189);
    }

    [Fact]
    public void ATargetOfAnotherFormatIsRefused()
    {
        using TextureOverlayTestsBuilder builder = new TextureOverlayTestsBuilder();
        using TextureOverlay overlay = builder.Build();
        builder.WithTargetFormat(PixelFormat.Rgba16Float);
        using GpuTexture target = builder.CreateTarget(2, 2, Blue);
        using GpuTexture layer = builder.CreateLayer(2, 2, PixelFormat.Rgba8UNorm, 255, 0, 0, 255);

        Action draw = () => builder.Draw(overlay, target, layer, 0, 0);

        draw.Should().Throw<ArgumentException>();
    }
}
