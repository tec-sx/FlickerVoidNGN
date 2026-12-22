using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Rendering.Sky;

/// <summary>
/// Adds the mood's weather to the lit scene after glass, hidden behind the scene's depth (Weather.hlsl): rain streaks round the focus
/// (else the camera), as many as <see cref="LightingMood.Rain"/> says, falling along the fog's wind and left out indoors, and dust
/// motes as many as <see cref="LightingMood.Dust"/> says, lit only where light reaches them. Its pipeline exists only while there is
/// weather.
/// </summary>
internal sealed class WeatherPass : IDisposable
{
    /// <summary>The most rain streaks, drawn at full rain.</summary>
    public const int MaxRain = 32768;

    /// <summary>The most dust motes, drawn at full dust.</summary>
    public const int MaxDust = 8192;

    private const uint Rain = 0;
    private const uint Dust = 1;
    private const float FallSpeed = 9;
    private const float RainBrightness = 0.3f;
    private const float RainLength = 0.8f;
    private const float RainWidth = 2;
    private const float DustBrightness = 1.6f;
    private const float DustWidth = 5;

    private static readonly Vector3 RainBox = new Vector3(32, 16, 32);
    private static readonly Vector3 DustBox = new Vector3(18, 6, 18);

    private readonly GraphicsDevice _device;
    private readonly ShaderLibrary _shaders;
    private readonly ColorTarget[] _target = new ColorTarget[1];
    private GpuPipeline? _pipeline;

    public WeatherPass(GraphicsDevice device, ShaderLibrary shaders)
    {
        _device = device;
        _shaders = shaders;
    }

    public void Prepare(RenderContext context)
    {
        LightingMood mood = context.Mood;
        if (mood.Rain <= 0 && mood.Dust <= 0)
        {
            Release();
            return;
        }

        if (_pipeline != null)
        {
            return;
        }

        ShaderBytecode vertexShader = _shaders.Load("Weather", "VertexMain");
        ShaderBytecode pixelShader = _shaders.Load("Weather", "PixelMain");
        PixelFormat[] formats = new PixelFormat[] { ScreenTargets.HdrFormat };
        GraphicsPipelineDescription description = new GraphicsPipelineDescription(vertexShader, pixelShader, formats);
        description.Topology = PrimitiveTopology.TriangleStrip;
        description.CullMode = CullMode.None;
        description.DepthFormat = ScreenTargets.DepthFormat;
        description.Depth = new DepthState(true, false);
        description.Blend = BlendMode.Additive;
        description.Name = "Weather";
        _pipeline = _device.CreateGraphicsPipeline(description);
    }

    public void Execute(RenderContext context)
    {
        GpuPipeline? pipeline = _pipeline;
        if (pipeline == null)
        {
            return;
        }

        LightingMood mood = context.Mood;
        float rainShare = Math.Clamp(mood.Rain, 0, 1);
        float dustShare = Math.Clamp(mood.Dust, 0, 1);
        int rain = (int)MathF.Round(rainShare * MaxRain);
        int dust = (int)MathF.Round(dustShare * MaxDust);
        Vector3 center = context.Camera.Position;
        if (context.HasFocus)
        {
            center = context.Focus;
        }

        Vector3 wind = mood.FogWind * (2 + mood.FogWindSpeed);
        Vector3 fall = wind - (Vector3.UnitY * FallSpeed);
        Vector3 drift = mood.FogWind * (0.1f + (mood.FogWindSpeed * 0.1f));

        ScreenTargets targets = context.Targets;
        CommandList commands = context.Commands;
        commands.Barrier(targets.Depth, ResourceState.DepthWrite);
        commands.Barrier(targets.Hdr, ResourceState.RenderTarget);
        _target[0] = new ColorTarget(targets.Hdr, LoadAction.Load);
        DepthTarget depth = new DepthTarget(targets.Depth, LoadAction.Load);
        commands.BeginRendering(_target, depth);
        Viewport viewport = new Viewport(0, 0, context.RenderWidth, context.RenderHeight);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, context.RenderWidth, context.RenderHeight);
        commands.SetPipeline(pipeline);
        WeatherConstants constants = new WeatherConstants();
        constants.Frame = context.FrameBuffer;
        constants.Time = context.Time;
        constants.Center = center;
        if (rain > 0)
        {
            constants.Kind = Rain;
            constants.Count = (uint)rain;
            constants.Brightness = RainBrightness;
            constants.Size = RainBox;
            constants.Length = RainLength;
            constants.Velocity = fall;
            constants.Width = RainWidth;
            commands.PushConstants(constants);
            commands.Draw(4, rain);
        }

        if (dust > 0)
        {
            constants.Kind = Dust;
            constants.Count = (uint)dust;
            constants.Brightness = DustBrightness;
            constants.Size = DustBox;
            constants.Length = 0;
            constants.Velocity = drift;
            constants.Width = DustWidth;
            commands.PushConstants(constants);
            commands.Draw(4, dust);
        }

        commands.EndRendering();
        commands.Barrier(targets.Hdr, ResourceState.ShaderRead);
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        Release();
    }

    private void Release()
    {
        if (_pipeline != null)
        {
            _pipeline.Dispose();
        }

        _pipeline = null;
    }
}
