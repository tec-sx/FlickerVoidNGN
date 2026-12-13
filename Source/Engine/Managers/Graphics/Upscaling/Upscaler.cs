using System;
using System.Numerics;

using Silk.NET.Vulkan;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Managers.Graphics.Vulkan;

namespace Straylight.Engine.Managers.Graphics.Upscaling;

/// <summary>
/// DLSS upscaling to one output size, or Ray Reconstruction denoising as it upscales, made by
/// <see cref="GraphicsDevice.CreateUpscaler"/>: its feature is made in the command list of the first frame it upscales. Plain DLSS
/// reads the exposure the tonemapper multiplies by, cleared into a 1 by 1 image each frame; Ray Reconstruction takes none, and
/// reads the frame's guides instead. On a device made with a stand-in for DLSS, for tests, it fills the output from the nearest
/// drawn pixel.
/// </summary>
public sealed unsafe class Upscaler : IDisposable
{
    public readonly UpscalerDescription Description;

    /// <summary>The size frames are drawn at for it.</summary>
    public readonly int RenderWidth;
    public readonly int RenderHeight;

    /// <summary>How many frames it upscaled, and what the last one gave it.</summary>
    internal int Frames;
    internal UpscaleInputs LastInputs;

    private readonly GraphicsDevice _device;
    private readonly Dlss? _dlss;
    private readonly GpuTexture? _exposure;
    private nint _feature;
    private bool _disposed;

    internal Upscaler(GraphicsDevice device, Dlss dlss, in UpscalerDescription description)
    {
        _device = device;
        _dlss = dlss;
        Description = description;
        dlss.GetRenderSize(description.Mode, description.Denoises, description.OutputWidth, description.OutputHeight, out RenderWidth, out RenderHeight);
        if (!description.Denoises)
        {
            TextureDescription exposure = new TextureDescription(1, 1, PixelFormat.R16Float, TextureUsage.ShaderRead | TextureUsage.CopyDestination);
            exposure.Name = "DLSS exposure";
            _exposure = device.CreateTexture(exposure);
        }
    }

    /// <summary>The stand-in for DLSS: frames at two thirds of the output's size for Quality, at its size for DLAA.</summary>
    internal Upscaler(GraphicsDevice device, in UpscalerDescription description)
    {
        _device = device;
        Description = description;
        RenderWidth = description.OutputWidth;
        RenderHeight = description.OutputHeight;
        if (description.Mode == UpscaleMode.Quality)
        {
            RenderWidth = (int)MathF.Round(description.OutputWidth * 2f / 3);
            RenderHeight = (int)MathF.Round(description.OutputHeight * 2f / 3);
        }
    }

    /// <summary>
    /// Records the upscale into the output, which must be made for ShaderWrite and CopyDestination, as DLSS clears it; the inputs
    /// must be in the ShaderRead state and the output in ShaderWrite, and are left so.
    /// </summary>
    public void Upscale(CommandList commands, in UpscaleInputs inputs)
    {
        Frames++;
        LastInputs = inputs;
        Dlss? dlss = _dlss;
        if (dlss == null)
        {
            StandIn(commands, inputs);
            return;
        }

        CommandBuffer buffer = commands.Handle;
        if (_feature == 0)
        {
            _feature = dlss.CreateFeature(buffer, Description.Mode, Description.Denoises, RenderWidth, RenderHeight, Description.OutputWidth, Description.OutputHeight);
        }

        DlssFrame frame = new DlssFrame();
        frame.Color = GetImage(inputs.Color);
        frame.Depth = GetImage(inputs.Depth);
        frame.Motion = GetImage(inputs.Motion);
        frame.Output = GetImage(inputs.Output);
        frame.JitterX = inputs.Jitter.X;
        frame.JitterY = inputs.Jitter.Y;
        frame.RenderWidth = (uint)RenderWidth;
        frame.RenderHeight = (uint)RenderHeight;
        frame.Reset = 0;
        if (inputs.Reset)
        {
            frame.Reset = 1;
        }

        if (_exposure == null)
        {
            if (!inputs.HasGuides)
            {
                throw new ArgumentException("An upscaler that denoises reads the frame's guides beside it.", nameof(inputs));
            }

            frame.Guides = GetGuides(inputs.Guides);
        }
        else
        {
            WriteExposure(commands, _exposure, inputs.Exposure);
            frame.Exposure = GetImage(_exposure);
        }

        dlss.Evaluate(buffer, _feature, frame);

        // NGX leaves its own pipeline and descriptor sets bound; the passes after it bind their pipelines and push their constants.
        _device.Bindless.Bind(buffer, PipelineBindPoint.Compute);
        _device.Bindless.Bind(buffer, PipelineBindPoint.Graphics);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_exposure != null)
        {
            _exposure.Dispose();
        }

        if (_feature != 0)
        {
            _device.ReleaseLater(ReleaseKind.DlssFeature, (ulong)_feature);
            _feature = 0;
        }
    }

    private static void StandIn(CommandList commands, in UpscaleInputs inputs)
    {
        commands.Barrier(inputs.Color, ResourceState.CopySource);
        commands.Barrier(inputs.Output, ResourceState.CopyDestination);
        commands.BlitNearest(inputs.Color, inputs.Output);
        commands.Barrier(inputs.Color, ResourceState.ShaderRead);
        commands.Barrier(inputs.Output, ResourceState.ShaderWrite);
    }

    private static DlssImage GetImage(GpuTexture texture)
    {
        TextureDescription description = texture.Description;
        Format format = description.Format.ToVulkan();
        DlssImage image = new DlssImage();
        image.Image = texture.Handle.Handle;
        image.View = texture.View.Handle;
        image.Format = (uint)format;
        image.Aspect = (uint)texture.Aspect;
        image.Width = (uint)description.Width;
        image.Height = (uint)description.Height;
        return image;
    }

    private static DlssGuides GetGuides(in DenoiseGuides guides)
    {
        DlssGuides dlss = new DlssGuides();
        dlss.DiffuseAlbedo = GetImage(guides.DiffuseAlbedo);
        dlss.SpecularAlbedo = GetImage(guides.SpecularAlbedo);
        dlss.NormalRoughness = GetImage(guides.NormalRoughness);
        dlss.WorldToView = guides.WorldToView;
        dlss.ViewToClip = guides.ViewToClip;
        return dlss;
    }

    private static void WriteExposure(CommandList commands, GpuTexture texture, float exposure)
    {
        commands.Barrier(texture, ResourceState.CopyDestination);
        Vector4 value = new Vector4(exposure, 0, 0, 0);
        commands.ClearImage(texture, value);
        commands.Barrier(texture, ResourceState.ShaderRead);
    }
}
