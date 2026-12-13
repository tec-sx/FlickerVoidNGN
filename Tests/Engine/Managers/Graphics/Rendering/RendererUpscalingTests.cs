using System;
using System.Numerics;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Managers.Graphics.Upscaling;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering;

public sealed class RendererUpscalingTests : IDisposable
{
    private const int Size = RendererTestsBuilder.Size;
    private const int Middle = Size / 2;
    private const int Corner = 4;

    /// <summary>Two thirds of the output, which the stand-in draws Quality frames at.</summary>
    private const int RenderSize = 43;

    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void DrawsAtTheUpscalersSizeAndFillsTheOutputFromIt()
    {
        using RendererTestsBuilder plain = new RendererTestsBuilder();
        plain.Build();
        MeshHandle plainFloor = plain.AddFloorMesh("Floor", false);
        plain.Place(plainFloor, 1, Vector3.Zero);
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        renderer.Upscaling = UpscaleMode.Quality;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);

        uint[] expected = plain.Render();
        uint[] pixels = _builder.Render();

        RenderStatistics statistics = renderer.Statistics;
        statistics.Upscaled.Should().BeTrue();
        statistics.RenderWidth.Should().Be(RenderSize);
        statistics.RenderHeight.Should().Be(RenderSize);
        statistics.OutputWidth.Should().Be(Size);
        Upscaler upscaler = renderer.ActiveUpscaler!;
        upscaler.Description.Should().Be(new UpscalerDescription(UpscaleMode.Quality, Size, Size));
        UpscaleInputs frame = upscaler.LastInputs;
        frame.Color.Description.Width.Should().Be(RenderSize);
        frame.Depth.Description.Width.Should().Be(RenderSize);
        frame.Motion.Description.Width.Should().Be(RenderSize);
        frame.Output.Description.Width.Should().Be(Size);
        frame.Output.Description.Height.Should().Be(Size);
        ShouldMatch(RendererTestsBuilder.Pixel(pixels, Middle, Middle), RendererTestsBuilder.Pixel(expected, Middle, Middle), "the floor's middle looks as without upscaling");
        ShouldMatch(RendererTestsBuilder.Pixel(pixels, Corner, Corner), RendererTestsBuilder.Pixel(expected, Corner, Corner), "and so does the empty corner");
    }

    [Fact]
    public void DrawsAsBeforeWhereTheDeviceHasNoDlss()
    {
        Renderer renderer = _builder.Build();
        if ((_builder.Graphics.Device.Features & GraphicsFeatures.Dlss) != 0)
        {
            Assert.Skip("The device has DLSS.");
        }

        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        uint[] expected = _builder.Render();

        renderer.Upscaling = UpscaleMode.Quality;
        uint[] pixels = _builder.Render();

        pixels.Should().Equal(expected);
        renderer.Statistics.Upscaled.Should().BeFalse();
        renderer.Statistics.RenderWidth.Should().Be(Size);
        renderer.ActiveUpscaler.Should().BeNull();
    }

    [Fact]
    public void UpscalesNothingWhileSwitchedOff()
    {
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        renderer.Upscaling = UpscaleMode.Quality;
        _builder.Render();
        Upscaler first = renderer.ActiveUpscaler!;

        renderer.Upscaling = UpscaleMode.Off;
        _builder.Render();

        first.Frames.Should().Be(1, "the second frame was drawn without it");
        renderer.ActiveUpscaler.Should().BeNull();
        renderer.Statistics.Upscaled.Should().BeFalse();
        renderer.Statistics.RenderWidth.Should().Be(Size);
    }

    [Fact]
    public void JittersEveryFrameThroughTheHaltonSequence()
    {
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        renderer.Upscaling = UpscaleMode.Quality;
        Vector2[] jitters = new Vector2[3];

        for (int frame = 0; frame < jitters.Length; frame++)
        {
            _builder.Render();
            jitters[frame] = renderer.ActiveUpscaler!.LastInputs.Jitter;
        }

        JitterSequence sequence = new JitterSequence();
        int phases = JitterSequence.Phases(RenderSize, Size, false);
        for (int frame = 0; frame < jitters.Length; frame++)
        {
            Vector2 expected = sequence.Next(phases);
            jitters[frame].Should().Be(expected);
        }
    }

    [Fact]
    public void StartsTheUpscalersHistoryAfreshOnTheFirstFrameAndAfterACut()
    {
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        renderer.Upscaling = UpscaleMode.Quality;
        bool[] resets = new bool[4];

        for (int frame = 0; frame < resets.Length; frame++)
        {
            if (frame == 2)
            {
                _builder.Scene.Cuts++;
            }

            _builder.Render();
            resets[frame] = renderer.ActiveUpscaler!.LastInputs.Reset;
        }

        resets.Should().Equal(true, false, true, false);
    }

    [Fact]
    public void GivesTheUpscalerAnOutputItCanWriteAndClear()
    {
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        renderer.Upscaling = UpscaleMode.Quality;

        _builder.Render();

        TextureUsage usage = renderer.ActiveUpscaler!.LastInputs.Output.Description.Usage;
        (usage & TextureUsage.ShaderWrite).Should().Be(TextureUsage.ShaderWrite);
        (usage & TextureUsage.CopyDestination).Should().Be(TextureUsage.CopyDestination, "DLSS clears its output, which Vulkan allows only on images made to be copied to");
    }

    [Fact]
    public void SmoothsAFrameDrawnAtTheOutputsSizeForDlaa()
    {
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        renderer.Upscaling = UpscaleMode.Dlaa;

        _builder.Render();

        UpscaleInputs frame = renderer.ActiveUpscaler!.LastInputs;
        frame.Color.Description.Width.Should().Be(Size);
        frame.Output.Should().NotBeSameAs(frame.Color, "DLSS writes a target of its own");
        frame.Jitter.Should().NotBe(Vector2.Zero);
    }

    [Fact]
    public void DrawsAnUpscaledFrameLikeTheLastWithoutAllocating()
    {
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        renderer.Upscaling = UpscaleMode.Quality;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        _builder.RenderFrames(3);

        long allocated = _builder.MeasureRender();

        allocated.Should().Be(0);
    }

    private static void ShouldMatch(uint actual, uint expected, string because)
    {
        RendererTestsBuilder.Red(actual).Should().BeCloseTo(RendererTestsBuilder.Red(expected), 2, because);
        RendererTestsBuilder.Green(actual).Should().BeCloseTo(RendererTestsBuilder.Green(expected), 2, because);
        RendererTestsBuilder.Blue(actual).Should().BeCloseTo(RendererTestsBuilder.Blue(expected), 2, because);
    }
}
