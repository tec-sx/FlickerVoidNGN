using System.Numerics;

using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Upscaling;

namespace Straylight.Engine.Managers.Graphics.Tests.Upscaling;

public sealed class UpscalerTests : IDisposable
{
    private static readonly Vector4 Flat = new Vector4(0.5f, 0.25f, 0.125f, 1);

    private readonly UpscalerTestsBuilder _builder = new UpscalerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void MakesNoUpscalerOnADeviceWithoutDlss()
    {
        GraphicsDevice device = _builder.WithoutDlss().Build();

        Upscaler? upscaler = _builder.CreateUpscaler(UpscaleMode.Quality, 64, 64);

        (device.Features & GraphicsFeatures.Dlss).Should().Be(GraphicsFeatures.None);
        upscaler.Should().BeNull("frames are then drawn at the output's size");
    }

    [Fact]
    public void MakesNoUpscalerThatUpscalesNothing()
    {
        _builder.WithStandIn();

        Upscaler? upscaler = _builder.CreateUpscaler(UpscaleMode.Off, 64, 64);

        upscaler.Should().BeNull();
    }

    [Fact]
    public void DrawsTheSceneAtTwoThirdsOfTheOutputsSizeForQuality()
    {
        Upscaler upscaler = _builder.CreateUpscaler(UpscaleMode.Quality, 1920, 1080)!;

        upscaler.RenderWidth.Should().BeCloseTo(1280, 1);
        upscaler.RenderHeight.Should().BeCloseTo(720, 1);
    }

    [Fact]
    public void DrawsTheSceneAtTheOutputsSizeForDlaa()
    {
        Upscaler upscaler = _builder.CreateUpscaler(UpscaleMode.Dlaa, 1920, 1080)!;

        upscaler.RenderWidth.Should().Be(1920);
        upscaler.RenderHeight.Should().Be(1080);
    }

    [Theory]
    [InlineData(UpscaleMode.Quality)]
    [InlineData(UpscaleMode.Dlaa)]
    public void FillsTheOutputWithAFlatFramesColor(UpscaleMode mode)
    {
        Upscaler upscaler = _builder.CreateUpscaler(mode, 640, 360)!;

        Vector4[] output = _builder.UpscaleFlat(upscaler, Flat);

        output.Should().HaveCount(640 * 360);
        CountFlat(output).Should().BeGreaterThanOrEqualTo(output.Length * 95 / 100, "all but the strip DLSS's development runtime draws its watermark over holds the color");
    }

    [Fact]
    public void StandsInForDlssAtTwoThirdsOfTheOutputsSizeWhereTheDeviceHasNone()
    {
        GraphicsDevice device = _builder.WithStandIn().Build();

        Upscaler upscaler = _builder.CreateUpscaler(UpscaleMode.Quality, 96, 48)!;
        Vector4[] output = _builder.UpscaleFlat(upscaler, Flat);

        (device.Features & GraphicsFeatures.Dlss).Should().Be(GraphicsFeatures.Dlss);
        upscaler.RenderWidth.Should().Be(64);
        upscaler.RenderHeight.Should().Be(32);
        CountFlat(output).Should().Be(output.Length, "the stand-in fills every output pixel from the nearest drawn one");
        upscaler.Frames.Should().Be(1);
        upscaler.LastInputs.Reset.Should().BeTrue();
    }

    [Fact]
    public void SaysWhatFailedAndStillFillsTheOutputWhenAFrameCannotBeUpscaled()
    {
        GraphicsDevice device = _builder.WithStandIn().Build();
        Upscaler upscaler = _builder.CreateUpscaler(UpscaleMode.Quality, 96, 48)!;
        _builder.UpscaleFlat(upscaler, Flat);
        bool failedBefore = upscaler.Failed;

        device.StandInAnswers.Evaluate = 0xBAD00003;
        Vector4[] output = _builder.UpscaleFlat(upscaler, Flat);

        failedBefore.Should().BeFalse();
        upscaler.Failed.Should().BeTrue();
        upscaler.Failure.Should().Be("DLSS could not upscale a frame (NGX result 0xBAD00003).");
        CountFlat(output).Should().Be(output.Length, "the frame keeps a picture, filled from the nearest drawn pixel");
    }

    [Fact]
    public void DrawsAtTheOutputsSizeWhenDlssFindsNoSizeToDrawAt()
    {
        GraphicsDevice device = _builder.WithStandIn().Build();
        device.StandInAnswers.RenderSize = 0xBAD00005;

        Upscaler upscaler = _builder.CreateUpscaler(UpscaleMode.Quality, 96, 48)!;

        upscaler.Failed.Should().BeTrue();
        upscaler.Failure.Should().Contain("find the size to draw at").And.Contain("0xBAD00005");
        upscaler.RenderWidth.Should().Be(96);
        upscaler.RenderHeight.Should().Be(48);
    }

    [Fact]
    public void RefusesToDenoiseOnADeviceWithoutRayReconstruction()
    {
        GraphicsDevice device = _builder.WithStandIn().Build();
        UpscalerDescription description = new UpscalerDescription(UpscaleMode.Quality, 64, 64);
        description.Denoises = true;

        Action create = () => device.CreateUpscaler(description);

        (device.Features & GraphicsFeatures.RayReconstruction).Should().Be(GraphicsFeatures.None, "the device was made without asking for it");
        create.Should().Throw<NotSupportedException>();
    }

    [Theory]
    [InlineData(UpscaleMode.Quality)]
    [InlineData(UpscaleMode.Dlaa)]
    public void DenoisesAFlatFrameIntoItsColor(UpscaleMode mode)
    {
        UpscalerDescription description = new UpscalerDescription(mode, 640, 360);
        description.Denoises = true;
        Upscaler upscaler = _builder.WithRayReconstruction().CreateUpscaler(description)!;

        Vector4[] output = _builder.UpscaleFlat(upscaler, Flat);

        CountFlat(output).Should().BeGreaterThanOrEqualTo(output.Length * 95 / 100, "all but the strip the development runtime draws its watermark over holds the color");
    }

    private static int CountFlat(Vector4[] output)
    {
        int flat = 0;
        for (int index = 0; index < output.Length; index++)
        {
            Vector4 difference = Vector4.Abs(output[index] - Flat);
            if (difference.X <= 0.05f && difference.Y <= 0.05f && difference.Z <= 0.05f)
            {
                flat++;
            }
        }

        return flat;
    }
}
