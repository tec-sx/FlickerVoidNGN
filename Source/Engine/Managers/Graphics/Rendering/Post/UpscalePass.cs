using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;
using Straylight.Engine.Managers.Graphics.Rendering.Probes;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Managers.Graphics.Upscaling;

namespace Straylight.Engine.Managers.Graphics.Rendering.Post;

/// <summary>
/// Fills the output's size from the lit scene with the renderer's upscaler, after the depth fade and before post-processing, and
/// carries the scene's alpha (its paint's coverage and thickness) over, which the upscaler leaves out (Upscale.hlsl); does nothing
/// while the scene is drawn at the output's size. For an upscaler that denoises, it first draws the guides of the frame's surfaces
/// (DenoiseGuides.hlsl), whose textures exist only while one does.
/// </summary>
internal sealed class UpscalePass : IDisposable
{
    private const int GroupSize = 8;

    private readonly GraphicsDevice _device;
    private readonly ShaderLibrary _shaders;
    private readonly GpuPipeline _mask;
    private GpuPipeline? _guide;
    private GpuTexture? _diffuseAlbedo;
    private GpuTexture? _specularAlbedo;
    private GpuTexture? _normalRoughness;

    public UpscalePass(GraphicsDevice device, ShaderLibrary shaders)
    {
        _device = device;
        _shaders = shaders;
        ShaderBytecode mask = shaders.Load("Upscale", "MaskMain");
        ComputePipelineDescription description = new ComputePipelineDescription(mask);
        description.Name = "Upscale mask";
        _mask = device.CreateComputePipeline(description);
    }

    public void Prepare(RenderContext context)
    {
        if (context.Denoises)
        {
            EnsureGuides(context.RenderWidth, context.RenderHeight);
        }
        else
        {
            ReleaseGuides();
        }
    }

    public void Execute(RenderContext context)
    {
        Upscaler? upscaler = context.Upscaler;
        if (upscaler == null)
        {
            return;
        }

        CommandList commands = context.Commands;
        ScreenTargets targets = context.Targets;
        GpuTexture output = targets.Upscaled!;
        GpuTexture motion = targets.GBuffer.Motion;
        commands.Barrier(targets.Hdr, ResourceState.ShaderRead);
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
        commands.Barrier(motion, ResourceState.ShaderRead);
        commands.Barrier(output, ResourceState.ShaderWrite);
        UpscaleInputs inputs = new UpscaleInputs();
        inputs.Color = targets.Hdr;
        inputs.Depth = targets.Depth;
        inputs.Motion = motion;
        inputs.Output = output;
        inputs.Jitter = context.Jitter;
        inputs.Exposure = context.Mood.Exposure;
        inputs.Reset = context.ResetsHistory;
        if (context.Denoises)
        {
            DrawGuides(context);
            inputs.HasGuides = true;
            inputs.Guides.DiffuseAlbedo = _diffuseAlbedo!;
            inputs.Guides.SpecularAlbedo = _specularAlbedo!;
            inputs.Guides.NormalRoughness = _normalRoughness!;
            inputs.Guides.WorldToView = context.View.View;
            inputs.Guides.ViewToClip = context.View.Projection;
        }

        upscaler.Upscale(commands, inputs);

        commands.Barrier(output, ResourceState.ShaderWrite);
        commands.SetPipeline(_mask);
        UpscaleMaskConstants constants = new UpscaleMaskConstants();
        constants.Scene = targets.Hdr.BindlessIndex;
        constants.Output = output.BindlessIndex;
        constants.ClampSampler = context.ClampSampler.BindlessIndex;
        constants.Jitter = context.Jitter;
        constants.RenderSize = new Vector2(targets.Width, targets.Height);
        commands.PushConstants(constants);
        int groupsX = (targets.OutputWidth + GroupSize - 1) / GroupSize;
        int groupsY = (targets.OutputHeight + GroupSize - 1) / GroupSize;
        commands.Dispatch(groupsX, groupsY);
        commands.Barrier(output, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        ReleaseGuides();
        if (_guide != null)
        {
            _guide.Dispose();
        }

        _mask.Dispose();
    }

    private void DrawGuides(RenderContext context)
    {
        CommandList commands = context.Commands;
        GBuffer gBuffer = context.Targets.GBuffer;
        GpuTexture diffuseAlbedo = _diffuseAlbedo!;
        GpuTexture specularAlbedo = _specularAlbedo!;
        GpuTexture normalRoughness = _normalRoughness!;
        commands.Barrier(gBuffer.Albedo, ResourceState.ShaderRead);
        commands.Barrier(gBuffer.Normal, ResourceState.ShaderRead);
        commands.Barrier(gBuffer.Material, ResourceState.ShaderRead);
        commands.Barrier(diffuseAlbedo, ResourceState.ShaderWrite);
        commands.Barrier(specularAlbedo, ResourceState.ShaderWrite);
        commands.Barrier(normalRoughness, ResourceState.ShaderWrite);
        commands.SetPipeline(_guide!);
        DenoiseGuideConstants constants = new DenoiseGuideConstants();
        constants.Frame = context.FrameBuffer;
        constants.DiffuseAlbedo = diffuseAlbedo.BindlessIndex;
        constants.SpecularAlbedo = specularAlbedo.BindlessIndex;
        constants.NormalRoughness = normalRoughness.BindlessIndex;
        commands.PushConstants(constants);
        int groupsX = (context.RenderWidth + GroupSize - 1) / GroupSize;
        int groupsY = (context.RenderHeight + GroupSize - 1) / GroupSize;
        commands.Dispatch(groupsX, groupsY);
        commands.Barrier(diffuseAlbedo, ResourceState.ShaderRead);
        commands.Barrier(specularAlbedo, ResourceState.ShaderRead);
        commands.Barrier(normalRoughness, ResourceState.ShaderRead);
    }

    /// <summary>Creates the guides' pipeline the first time an upscaler denoises, and their textures at the frame's size.</summary>
    private void EnsureGuides(int width, int height)
    {
        if (_guide == null)
        {
            ShaderBytecode guide = _shaders.Load("DenoiseGuides", "ComputeMain");
            ComputePipelineDescription description = new ComputePipelineDescription(guide);
            description.Name = "Denoise guides";
            _guide = _device.CreateComputePipeline(description);
        }

        GpuTexture? existing = _diffuseAlbedo;
        if (existing != null && existing.Description.Width == width && existing.Description.Height == height)
        {
            return;
        }

        ReleaseGuides();
        _diffuseAlbedo = CreateGuide(width, height, "Diffuse albedo guide");
        _specularAlbedo = CreateGuide(width, height, "Specular albedo guide");
        _normalRoughness = CreateGuide(width, height, "Normal and roughness guide");
    }

    /// <summary>A guide, which can also be copied out, as the G-buffer's targets can, to be looked at.</summary>
    private GpuTexture CreateGuide(int width, int height, string name)
    {
        TextureUsage usage = TextureUsage.ShaderRead | TextureUsage.ShaderWrite | TextureUsage.CopySource;
        TextureDescription description = new TextureDescription(width, height, PixelFormat.Rgba16Float, usage);
        description.Name = name;
        return _device.CreateTexture(description);
    }

    private void ReleaseGuides()
    {
        if (_diffuseAlbedo == null)
        {
            return;
        }

        _diffuseAlbedo.Dispose();
        _diffuseAlbedo = null;
        _specularAlbedo!.Dispose();
        _specularAlbedo = null;
        _normalRoughness!.Dispose();
        _normalRoughness = null;
    }
}
