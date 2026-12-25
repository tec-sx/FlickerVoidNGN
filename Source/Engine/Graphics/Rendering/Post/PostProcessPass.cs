using System;
using System.Numerics;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Rendering.Frame;
using Straylight.Engine.Graphics.Rendering.Lens;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Samplers;
using Straylight.Engine.Graphics.Textures;

namespace Straylight.Engine.Graphics.Rendering.Post;

/// <summary>
/// Blurs the lit scene into bloom, draws the lens's flare from its first level, and grades it into the output it is given over the
/// mood's canvas, as the mood says; leaves the output in the RenderTarget state.
/// </summary>
internal sealed class PostProcessPass : IDisposable
{
    private const int GroupSize = 8;

    private readonly GpuPipeline _down;
    private readonly GpuPipeline _up;
    private readonly GpuPipeline _composite;
    private readonly ColorTarget[] _output = new ColorTarget[1];
    private readonly LensFlarePass _flares;
    private PostConstants _constants;

    public PostProcessPass(GraphicsDevice device, ShaderLibrary shaders, PixelFormat outputFormat, int framesInFlight)
    {
        _flares = new LensFlarePass(device, shaders, framesInFlight);
        ShaderBytecode downShader = shaders.Load("Bloom", "DownMain");
        ComputePipelineDescription down = new ComputePipelineDescription(downShader);
        down.Name = "Bloom down";
        _down = device.CreateComputePipeline(down);
        ShaderBytecode upShader = shaders.Load("Bloom", "UpMain");
        ComputePipelineDescription up = new ComputePipelineDescription(upShader);
        up.Name = "Bloom up";
        _up = device.CreateComputePipeline(up);
        ShaderBytecode vertexShader = shaders.Load("Post", "VertexMain");
        string pixel = "PixelMain";
        if (outputFormat.IsSrgb())
        {
            pixel = "PixelSrgb";
        }

        ShaderBytecode pixelShader = shaders.Load("Post", pixel);
        PixelFormat[] formats = new PixelFormat[] { outputFormat };
        GraphicsPipelineDescription composite = new GraphicsPipelineDescription(vertexShader, pixelShader, formats);
        composite.CullMode = CullMode.None;
        composite.Name = "Post";
        _composite = device.CreateGraphicsPipeline(composite);
    }

    public void Execute(RenderContext context, GpuTexture output)
    {
        CommandList commands = context.Commands;
        ScreenTargets targets = context.Targets;
        LightingMood mood = context.Mood;
        GpuSampler clamp = context.ClampSampler;
        GpuTexture lit = targets.Lit;
        commands.Barrier(lit, ResourceState.ShaderRead);
        uint dirt = LightGatherPass.GetIndexOrNone(context.Textures, mood.Dirt);
        float dirtAmount = mood.DirtAmount;
        if (dirtAmount <= 0)
        {
            dirt = GpuLight.None;
        }

        if (dirt == GpuLight.None)
        {
            dirtAmount = 0;
        }

        uint bloom = GpuLight.None;
        uint flareIndex = GpuLight.None;
        bool blooms = mood.Bloom > 0 || dirt != GpuLight.None;
        LensFlare? flare = mood.Flare;
        if (mood.FlareIntensity <= 0)
        {
            flare = null;
        }

        if (blooms || flare != null)
        {
            DrawDown(commands, targets, lit, clamp);
        }

        if (flare != null)
        {
            GpuTexture flared = _flares.Run(commands, targets.Bloom[0], flare, mood, clamp, targets.OutputWidth, targets.OutputHeight);
            flareIndex = flared.BindlessIndex;
        }
        else
        {
            _flares.Release();
        }

        if (blooms)
        {
            DrawUp(commands, targets, clamp, mood.BloomRadius);
            bloom = targets.Bloom[0].BindlessIndex;
        }

        uint canvas = LightGatherPass.GetIndexOrNone(context.Textures, context.Canvas);
        CanvasView canvasView = CanvasView.From(context.View, context.Camera.Projection, context.Height, mood.CanvasTiling);
        PostConstants constants = new PostConstants();
        constants.Grade = Grading.From(mood);
        constants.Bloom = mood.Bloom;
        constants.CanvasIntensity = mood.CanvasIntensity;
        constants.Scene = lit.BindlessIndex;
        constants.BloomTexture = bloom;
        constants.Canvas = canvas;
        constants.ClampSampler = clamp.BindlessIndex;
        constants.WrapSampler = context.Sampler.BindlessIndex;
        constants.CanvasImageHeight = canvasView.ImageHeight;
        constants.CanvasTint = mood.CanvasTint;
        constants.CanvasPanRight = canvasView.PanRight;
        constants.CanvasPanUp = canvasView.PanUp;
        constants.VignetteIntensity = mood.VignetteIntensity;
        constants.VignetteRadius = mood.VignetteRadius;
        constants.VignetteSoftness = mood.VignetteSoftness;
        constants.VignetteRoundness = mood.VignetteRoundness;
        constants.DirtAmount = dirtAmount;
        constants.Dirt = dirt;
        constants.Flare = flareIndex;
        constants.VignetteColor = mood.VignetteColor;
        _constants = constants;
        DrawAgain(commands, output);
    }

    /// <summary>Grades the last scene drawn into a texture of its size and of the format the pass was made for; leaves it in the RenderTarget state.</summary>
    public void DrawAgain(CommandList commands, GpuTexture output)
    {
        commands.Barrier(output, ResourceState.RenderTarget);
        _output[0] = new ColorTarget(output, LoadAction.DontCare);
        commands.BeginRendering(_output);
        int width = output.Description.Width;
        int height = output.Description.Height;
        Viewport viewport = new Viewport(0, 0, width, height);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, width, height);
        commands.SetPipeline(_composite);
        commands.PushConstants(_constants);
        commands.Draw(3);
        commands.EndRendering();
    }

    public void Dispose()
    {
        _flares.Dispose();
        _composite.Dispose();
        _up.Dispose();
        _down.Dispose();
    }

    private void DrawDown(CommandList commands, ScreenTargets targets, GpuTexture lit, GpuSampler clamp)
    {
        ReadOnlySpan<GpuTexture> levels = targets.Bloom;
        commands.SetPipeline(_down);
        GpuTexture source = lit;
        for (int index = 0; index < levels.Length; index++)
        {
            GpuTexture level = levels[index];
            commands.Barrier(level, ResourceState.ShaderWrite);
            Dispatch(commands, source, level, clamp, 1);
            commands.Barrier(level, ResourceState.ShaderRead);
            source = level;
        }
    }

    private void DrawUp(CommandList commands, ScreenTargets targets, GpuSampler clamp, float radius)
    {
        ReadOnlySpan<GpuTexture> levels = targets.Bloom;
        commands.SetPipeline(_up);
        for (int index = levels.Length - 2; index >= 0; index--)
        {
            GpuTexture destination = levels[index];
            commands.Barrier(destination, ResourceState.ShaderWrite);
            Dispatch(commands, levels[index + 1], destination, clamp, radius);
            commands.Barrier(destination, ResourceState.ShaderRead);
        }
    }

    private static void Dispatch(CommandList commands, GpuTexture source, GpuTexture destination, GpuSampler clamp, float radius)
    {
        TextureDescription from = source.Description;
        TextureDescription to = destination.Description;
        BloomConstants constants = new BloomConstants();
        constants.SourceTexel = new Vector2(1f / from.Width, 1f / from.Height);
        constants.DestinationSize = new Vector2(to.Width, to.Height);
        constants.Source = source.BindlessIndex;
        constants.Destination = destination.BindlessIndex;
        constants.Sampler = clamp.BindlessIndex;
        constants.Radius = radius;
        commands.PushConstants(constants);
        int groupsX = (to.Width + GroupSize - 1) / GroupSize;
        int groupsY = (to.Height + GroupSize - 1) / GroupSize;
        commands.Dispatch(groupsX, groupsY);
    }
}
