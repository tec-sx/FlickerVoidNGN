using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Frame;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Graphics.Upscaling;

namespace Straylight.Engine.Graphics.Tests.Rendering;

public sealed class RendererUpscalingTests : IDisposable
{
    private const int Size = RendererTestsBuilder.Size;
    private const int Middle = Size / 2;
    private const int Corner = 4;

    /// <summary>Two thirds of the output, which the stand-in draws Quality frames at.</summary>
    private const int RenderSize = 43;

    /// <summary>An NGX result that says a call failed.</summary>
    private const uint Refused = 0xBAD00001;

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
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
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
    public void SamplesSharperMipsForTheUpscalerAndStillAlongTheSlant()
    {
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        float most = _builder.Graphics.Device.MaxAnisotropy;

        _builder.Render();
        float upscaledBias = renderer.Context.MaterialSampler.Description.MipBias;
        float upscaledSlant = renderer.Context.MaterialSampler.Anisotropy;
        renderer.AntiAliasing = AntiAliasing.Off;
        _builder.Render();

        upscaledBias.Should().BeLessThan(-1, "a frame drawn smaller samples the mips of the output's size and one sharper");
        upscaledSlant.Should().Be(Math.Min(8, most));
        renderer.Context.MaterialSampler.Description.MipBias.Should().Be(0);
        renderer.Context.MaterialSampler.Anisotropy.Should().Be(Math.Min(8, most));
    }

    [Fact]
    public void DrawsWithCmaa2WhereTheDeviceHasNoDlss()
    {
        Renderer renderer = _builder.Build();
        if ((_builder.Graphics.Device.Features & GraphicsFeatures.Dlss) != 0)
        {
            Assert.Skip("The device has DLSS.");
        }

        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        renderer.AntiAliasing = AntiAliasing.Cmaa2;
        uint[] expected = _builder.Render();

        renderer.AntiAliasing = AntiAliasing.DlssQuality;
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
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
        _builder.Render();
        Upscaler first = renderer.ActiveUpscaler!;

        renderer.AntiAliasing = AntiAliasing.Off;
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
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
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
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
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
        renderer.AntiAliasing = AntiAliasing.DlssQuality;

        _builder.Render();

        TextureUsage usage = renderer.ActiveUpscaler!.LastInputs.Output.Description.Usage;
        (usage & TextureUsage.ShaderWrite).Should().Be(TextureUsage.ShaderWrite);
        (usage & TextureUsage.CopyDestination).Should().Be(TextureUsage.CopyDestination, "DLSS clears its output, which Vulkan allows only on images made to be copied to");
    }

    [Fact]
    public void SmoothsAFrameDrawnAtTheOutputsSizeForDlaa()
    {
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        renderer.AntiAliasing = AntiAliasing.Dlaa;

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
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        _builder.RenderFrames(3);

        long allocated = _builder.MeasureRender();

        allocated.Should().Be(0);
    }

    [Fact]
    public void DrawsAtTheOutputsSizeAndSaysSoOnceWhenDlssFindsNoSizeToDrawAt()
    {
        using RendererTestsBuilder plain = new RendererTestsBuilder();
        Renderer smoothed = plain.Build();
        smoothed.AntiAliasing = AntiAliasing.Cmaa2;
        MeshHandle plainFloor = plain.AddFloorMesh("Floor", false);
        plain.Place(plainFloor, 1, Vector3.Zero);
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        _builder.ExpectError("DLSS could not");
        _builder.Graphics.Device.StandInAnswers.RenderSize = Refused;
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);

        uint[] expected = plain.Render();
        uint[] pixels = _builder.RenderFrames(3);

        pixels.Should().Equal(expected, "the view is drawn at the output's size and smoothed by CMAA2");
        renderer.ActiveUpscaler.Should().BeNull();
        renderer.Statistics.Upscaled.Should().BeFalse();
        renderer.Statistics.RenderWidth.Should().Be(Size);
        _builder.CountLogged(LogLevel.Error, "DLSS could not find the size to draw at (NGX result 0xBAD00001)").Should().Be(1);
    }

    [Fact]
    public void GoesOnWithoutDlssWhenItCannotMakeItsFeature()
    {
        using RendererTestsBuilder plain = new RendererTestsBuilder();
        Renderer smoothed = plain.Build();
        smoothed.AntiAliasing = AntiAliasing.Cmaa2;
        MeshHandle plainFloor = plain.AddFloorMesh("Floor", false);
        plain.Place(plainFloor, 1, Vector3.Zero);
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        _builder.ExpectError("DLSS could not");
        _builder.Graphics.Device.StandInAnswers.Feature = Refused;
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        uint[] expected = plain.Render();

        uint[] failing = _builder.Render();
        Upscaler failed = renderer.ActiveUpscaler!;
        uint[] after = _builder.RenderFrames(3);

        failed.Failed.Should().BeTrue();
        ShouldMatch(RendererTestsBuilder.Pixel(failing, Middle, Middle), RendererTestsBuilder.Pixel(expected, Middle, Middle), "the frame DLSS failed in still has its picture");
        after.Should().Equal(expected, "the frames after are drawn at the output's size and smoothed by CMAA2");
        renderer.ActiveUpscaler.Should().BeNull();
        renderer.Statistics.Upscaled.Should().BeFalse();
        _builder.CountLogged(LogLevel.Error, "DLSS could not make its feature").Should().Be(1);
    }

    [Fact]
    public void GoesOnWithoutDlssWhenAFrameCannotBeUpscaled()
    {
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        _builder.ExpectError("DLSS could not");
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        uint[] upscaled = _builder.RenderFrames(2);

        _builder.Graphics.Device.StandInAnswers.Evaluate = Refused;
        uint[] failing = _builder.Render();
        bool stillUpscaled = renderer.Statistics.Upscaled;
        _builder.RenderFrames(3);

        ShouldMatch(RendererTestsBuilder.Pixel(failing, Middle, Middle), RendererTestsBuilder.Pixel(upscaled, Middle, Middle), "the frame DLSS failed in still has its picture");
        stillUpscaled.Should().BeTrue("the failing frame was drawn at the upscaler's size already");
        renderer.ActiveUpscaler.Should().BeNull();
        renderer.Statistics.Upscaled.Should().BeFalse();
        renderer.Statistics.RenderWidth.Should().Be(Size);
        _builder.CountLogged(LogLevel.Error, "DLSS could not upscale a frame").Should().Be(1);
    }

    [Fact]
    public void AsksDlssAgainOnlyWhenWhatIsAskedOfItChanges()
    {
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        _builder.ExpectError("DLSS could not");
        _builder.Graphics.Device.StandInAnswers.RenderSize = Refused;
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
        _builder.Render();

        _builder.Graphics.Device.StandInAnswers.RenderSize = 0;
        _builder.Render();
        bool same = renderer.Statistics.Upscaled;
        renderer.AntiAliasing = AntiAliasing.Dlaa;
        _builder.Render();
        bool changed = renderer.Statistics.Upscaled;
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
        _builder.Render();

        same.Should().BeFalse("DLSS refused this mode at this size, and is not asked the same again");
        changed.Should().BeTrue("another mode is another question");
        renderer.Statistics.Upscaled.Should().BeTrue("and going back asks the first one anew");
        renderer.Statistics.RenderWidth.Should().Be(RenderSize);
    }

    [Fact]
    public void SaysAgainThatDlssFailedOnceItWorkedInBetween()
    {
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        _builder.ExpectError("DLSS could not");
        GraphicsDevice device = _builder.Graphics.Device;
        device.StandInAnswers.RenderSize = Refused;
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
        _builder.Render();
        renderer.AntiAliasing = AntiAliasing.Dlaa;
        _builder.Render();
        int whileFailing = _builder.CountLogged(LogLevel.Error, "DLSS could not");

        device.StandInAnswers.RenderSize = 0;
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
        _builder.RenderFrames(2);
        device.StandInAnswers.Evaluate = Refused;
        _builder.RenderFrames(2);

        whileFailing.Should().Be(1, "one line for a run of failures, as while a window is dragged through sizes DLSS refuses");
        _builder.CountLogged(LogLevel.Error, "DLSS could not").Should().Be(2);
    }

    [Fact]
    public void DrawsWithoutDlssAfterAFailureWithoutAllocating()
    {
        Renderer renderer = _builder.WithStandInUpscaler().Build();
        _builder.ExpectError("DLSS could not");
        _builder.Graphics.Device.StandInAnswers.Feature = Refused;
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        _builder.RenderFrames(4);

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
