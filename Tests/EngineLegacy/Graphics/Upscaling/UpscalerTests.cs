using System.Numerics;

using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Upscaling;

namespace FlickerVoid.EngineLegacy.Graphics.Tests.Upscaling;

public sealed class UpscalerTests : IDisposable
{
    private readonly UpscalerTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void RefusesToUpscaleOnADeviceWithoutDlss()
    {
        IGraphicsDevice device = _builder.WithoutDlss().Build();
        UpscalerDescription description = new(UpscaleMode.Quality, 64, 64);

        Action create = () => device.CreateUpscaler(description);

        device.Features.Should().NotHaveFlag(GraphicsFeatures.Dlss);
        create.Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void KeepsDlssOnADeviceMadeAfterAnotherIsGone()
    {
        _builder.Build();

        IGraphicsDevice later = _builder.Remake();

        later.Features.Should().HaveFlag(GraphicsFeatures.Dlss, "NGX starts again on a device made after it shut down on another");
    }

    [Fact]
    public void DrawsTheSceneAtTwoThirdsOfTheOutputsSizeForQuality()
    {
        IUpscaler upscaler = _builder.CreateUpscaler(UpscaleMode.Quality, 1920, 1080);

        upscaler.RenderWidth.Should().BeCloseTo(1280, 1);
        upscaler.RenderHeight.Should().BeCloseTo(720, 1);
    }

    [Fact]
    public void DrawsTheSceneAtTheOutputsSizeForDlaa()
    {
        IUpscaler upscaler = _builder.CreateUpscaler(UpscaleMode.Dlaa, 1920, 1080);

        upscaler.RenderWidth.Should().Be(1920);
        upscaler.RenderHeight.Should().Be(1080);
    }

    [Fact]
    public void RefusesToMakeAnUpscalerThatUpscalesNothing()
    {
        IGraphicsDevice device = _builder.Build();
        UpscalerDescription description = new(UpscaleMode.Off, 64, 64);

        Action create = () => device.CreateUpscaler(description);

        create.Should().Throw<NotSupportedException>();
    }

    [Theory]
    [InlineData(UpscaleMode.Quality)]
    [InlineData(UpscaleMode.Dlaa)]
    public void FillsTheOutputWithAFlatFramesColor(UpscaleMode mode)
    {
        IUpscaler upscaler = _builder.CreateUpscaler(mode, 640, 360);
        Vector4 color = new(0.5f, 0.25f, 0.125f, 1);

        Vector4[] output = _builder.UpscaleFlat(upscaler, color);

        output.Should().HaveCount(640 * 360);
        int flat = output.Count(pixel => HoldsColor(pixel, color));
        flat.Should().BeGreaterThanOrEqualTo(output.Length * 95 / 100, "all but the strip DLSS's development runtime draws its watermark over holds the color");
    }

    [Fact]
    public void RefusesToDenoiseOnADeviceWithoutRayReconstruction()
    {
        IGraphicsDevice device = _builder.Build();
        UpscalerDescription description = new(UpscaleMode.Quality, 64, 64) { Denoises = true };

        Action create = () => device.CreateUpscaler(description);

        device.Features.Should().NotHaveFlag(GraphicsFeatures.RayReconstruction, "the device was made without asking for it");
        create.Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void FindsRayReconstructionOnADeviceMadeAfterOneThatDidNotAskForItIsGone()
    {
        _builder.Build();

        IGraphicsDevice later = _builder.WithRayReconstruction().Remake();

        later.Features.Should().HaveFlag(GraphicsFeatures.RayReconstruction, "NGX was asked about Ray Reconstruction before it shut down on the first device");
    }

    [Fact]
    public void DrawsTheSceneAtTwoThirdsOfTheOutputsSizeForQualityWhileDenoising()
    {
        UpscalerDescription description = new(UpscaleMode.Quality, 1920, 1080) { Denoises = true };

        IUpscaler upscaler = _builder.WithRayReconstruction().CreateUpscaler(description);

        upscaler.RenderWidth.Should().BeCloseTo(1280, 1);
        upscaler.RenderHeight.Should().BeCloseTo(720, 1);
    }

    [Theory]
    [InlineData(UpscaleMode.Quality)]
    [InlineData(UpscaleMode.Dlaa)]
    public void DenoisesAFlatFrameIntoItsColor(UpscaleMode mode)
    {
        UpscalerDescription description = new(mode, 640, 360) { Denoises = true };
        IUpscaler upscaler = _builder.WithRayReconstruction().CreateUpscaler(description);
        Vector4 color = new(0.5f, 0.25f, 0.125f, 1);

        Vector4[] output = _builder.UpscaleFlat(upscaler, color);

        int flat = output.Count(pixel => HoldsColor(pixel, color));
        flat.Should().BeGreaterThanOrEqualTo(output.Length * 95 / 100, "all but the strip the development runtime draws its watermark over holds the color");
    }

    private static bool HoldsColor(Vector4 pixel, Vector4 color)
    {
        Vector4 difference = Vector4.Abs(pixel - color);
        return difference.X <= 0.05f && difference.Y <= 0.05f && difference.Z <= 0.05f;
    }
}
